using UnityEngine;
using UnityEngine.Rendering;

// 풀밭 그리기 (12-09, 젠레스 캠퍼스) — 카메라 주변 칸(패치)에만 풀잎 메시를 인스턴싱으로 그린다
//  맵 전체(약 900 × 600 m)에 풀잎 오브젝트를 깔면 수천만 장이 되므로, 오브젝트는 하나도 만들지 않고
//  카메라가 그리기 직전(beginCameraRendering)마다 '반경 안 · 화면 안 · 잔디가 있는 칸'의 행렬만 모아 GPU에 한 번에 보낸다.
//   - 칸에 잔디가 있는지(_patchHasLawn)는 에디터가 잔디 마스크에서 미리 구워 둠 → 런타임은 배열 하나만 본다
//   - 가까운 칸 = 서브메시 0 + 1(전부), 먼 칸 = 서브메시 0(절반 밀도). 칸마다 90° 단위로 돌려 반복 무늬를 숨김
//   - 잔디 밖 · 길 옆 · 멀어질 때 줄어드는 것은 셰이더(Kivotos/Grass)가 마스크와 거리로 처리
//  오브젝트 생성 · 회수가 없으므로 풀 · 리소스 매니저를 거치지 않는다(그리기 명령만 보냄).
// 쉽게 말하면: 풀밭 전체를 깔지 않고, 카메라가 보는 동그라미 안에만 풀 도장을 그때그때 찍는 것.
[ExecuteAlways]
public class GrassField : MonoBehaviour
{
    const int MaxPerBatch = 1023;

    [SerializeField] Mesh _patchMesh;                 // 서브메시 0 = 절반, 1 = 나머지 절반
    [SerializeField] Material _material;
    [SerializeField] float _patchSize = 4f;           // 칸 한 변(월드)
    [SerializeField] float _radius = 30f;             // 그리는 반경(월드)
    [SerializeField] float _nearRadius = 12f;         // 전부 그리는 반경(월드)
    [SerializeField] float _bladeHeight = 0.4f;       // 칸 경계 상자 높이(화면 밖 판정용)
    [SerializeField] Vector2 _origin;                 // 칸 격자 시작(xz)
    [SerializeField] int _cols, _rows;
    [SerializeField] byte[] _patchHasLawn;            // _cols × _rows, 1 = 잔디 있음

    readonly Matrix4x4[] _near = new Matrix4x4[MaxPerBatch];
    readonly Matrix4x4[] _far = new Matrix4x4[MaxPerBatch];
    readonly Plane[] _planes = new Plane[6];

    public void Setup(Mesh patchMesh, Material material, float patchSize, Vector2 origin, int cols, int rows, byte[] patchHasLawn)
    {
        _patchMesh = patchMesh;
        _material = material;
        _patchSize = patchSize;
        _origin = origin;
        _cols = cols;
        _rows = rows;
        _patchHasLawn = patchHasLawn;
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
    }

    void OnBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if(_patchMesh == null || _material == null || _patchHasLawn == null || _patchHasLawn.Length != _cols * _rows)
        {
            return;
        }

        if(cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView)
        {
            return;                                                                  // 반사 프로브 · 미리보기 카메라는 뺌
        }

        GeometryUtility.CalculateFrustumPlanes(cam, _planes);
        Vector3 camPos = cam.transform.position;
        int c0 = Mathf.Max(0, Mathf.FloorToInt((camPos.x - _radius - _origin.x) / _patchSize));
        int c1 = Mathf.Min(_cols - 1, Mathf.FloorToInt((camPos.x + _radius - _origin.x) / _patchSize));
        int r0 = Mathf.Max(0, Mathf.FloorToInt((camPos.z - _radius - _origin.y) / _patchSize));
        int r1 = Mathf.Min(_rows - 1, Mathf.FloorToInt((camPos.z + _radius - _origin.y) / _patchSize));
        float radiusSq = (_radius + _patchSize) * (_radius + _patchSize);
        float nearSq = _nearRadius * _nearRadius;
        int nearCount = 0, farCount = 0;
        RenderParams rp = new RenderParams(_material)
        {
            camera = cam,
            layer = gameObject.layer,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = true,
            worldBounds = new Bounds(camPos, Vector3.one * (_radius * 2f + _patchSize * 2f)),
        };

        for(int r = r0; r <= r1; r++)
        {
            for(int c = c0; c <= c1; c++)
            {
                if(_patchHasLawn[r * _cols + c] == 0)
                {
                    continue;
                }

                Vector3 center = new Vector3(_origin.x + (c + 0.5f) * _patchSize, transform.position.y, _origin.y + (r + 0.5f) * _patchSize);
                float dx = center.x - camPos.x, dz = center.z - camPos.z;
                float distSq = dx * dx + dz * dz;
                if(distSq > radiusSq)
                {
                    continue;
                }

                Bounds b = new Bounds(center + Vector3.up * _bladeHeight * 0.5f, new Vector3(_patchSize * 1.2f, _bladeHeight * 2f, _patchSize * 1.2f));
                if(GeometryUtility.TestPlanesAABB(_planes, b) == false)
                {
                    continue;
                }

                int turn = (c * 73856093 ^ r * 19349663) & 3;                         // 칸마다 0 · 90 · 180 · 270°
                Matrix4x4 m = Matrix4x4.TRS(center, Quaternion.Euler(0f, turn * 90f, 0f), Vector3.one);
                if(distSq < nearSq)
                {
                    _near[nearCount++] = m;
                    if(nearCount == MaxPerBatch)
                    {
                        Flush(rp, _near, ref nearCount, true);
                    }
                }
                else
                {
                    _far[farCount++] = m;
                    if(farCount == MaxPerBatch)
                    {
                        Flush(rp, _far, ref farCount, false);
                    }
                }
            }
        }

        Flush(rp, _near, ref nearCount, true);
        Flush(rp, _far, ref farCount, false);
    }

    void Flush(RenderParams rp, Matrix4x4[] matrices, ref int count, bool full)
    {
        if(count == 0)
        {
            return;
        }

        Graphics.RenderMeshInstanced(rp, _patchMesh, 0, matrices, count);
        if(full)
        {
            Graphics.RenderMeshInstanced(rp, _patchMesh, 1, matrices, count);
        }

        count = 0;
    }
}
