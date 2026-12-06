using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

// 길 하나 = Spline 하나 위에 까는 납작한 띠 메시 (docs/08_Field/World_Import.md)
//  곡선 계산 · 점 편집은 Splines 패키지가 하고, 이 컴포넌트는 그 곡선을 따라 폭만큼 바닥을 깐다.
//  Spline 점을 끌면 그 자리에서 다시 만든다. 메시는 씬에 저장하지 않고 켜질 때 만든다(씬 파일이 가벼움).
//  쉽게 말하면: Spline = 길 가운데 선, RoadRibbon = 그 선 양옆으로 폭만큼 아스팔트를 펴 바르는 롤러.
[ExecuteAlways]
[RequireComponent(typeof(SplineContainer), typeof(MeshFilter), typeof(MeshRenderer))]
public class RoadRibbon : MonoBehaviour
{
    [SerializeField] float _width = 4f;   // 길 폭 (유닛)
    [SerializeField] float _lift = 0.02f; // 바닥에서 띄우는 높이 — 길 종류마다 달라서 겹친 곳에서 큰길이 위로 보인다
    [SerializeField] float _step = 1f;    // 몇 유닛마다 단면(왼쪽 · 오른쪽 점 한 쌍)을 찍을지

    SplineContainer _container;
    Mesh _mesh;

    public float Width => _width;

    // 가져오기 도구가 처음 깔 때 부른다
    public void Setup(float width, float lift)
    {
        _width = width;
        _lift = lift;
        Rebuild();
    }

    void OnEnable()
    {
        _container = GetComponent<SplineContainer>();
        Spline.Changed += OnSplineChanged;   // 어느 Spline이든 바뀌면 불림 → 내 것인지 확인
        Rebuild();
    }

    void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
    }

    // 메시는 GameObject가 아니라 이 컴포넌트가 만든 메모리 덩어리라 풀 대상이 아님 → 컴포넌트가 사라질 때 같이 지운다
    void OnDestroy()
    {
        if(_mesh == null)
        {
            return;
        }

        if(Application.isPlaying)
        {
            Destroy(_mesh);
        }
        else
        {
            DestroyImmediate(_mesh);
        }
    }

#if UNITY_EDITOR
    // 인스펙터에서 폭 · 높이를 바꿨을 때. OnValidate 안에서 바로 메시를 바꾸면 경고가 나서 다음 에디터 틱으로 미룬다
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if(this != null && isActiveAndEnabled)
            {
                Rebuild();
            }
        };
    }
#endif

    void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if(_container != null && spline == _container.Spline)
        {
            Rebuild();
        }
    }

    public void Rebuild()
    {
        if(_container == null)
        {
            _container = GetComponent<SplineContainer>();
        }

        if(_mesh == null)
        {
            _mesh = new Mesh { name = "RoadRibbon", hideFlags = HideFlags.DontSave };
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        _mesh.Clear();

        Spline spline = _container.Spline;
        if(spline == null || spline.Count < 2)
        {
            return;
        }

        float length = spline.GetLength();
        int segments = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(0.1f, _step)));
        float half = _width * 0.5f;

        Vector3[] vertices = new Vector3[(segments + 1) * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        Vector3[] normals = new Vector3[vertices.Length];
        int[] triangles = new int[segments * 6];

        Vector3 forward = Vector3.forward;
        for(int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            spline.Evaluate(t, out float3 position, out float3 tangent, out float3 up);

            // 땅이 평평하니 방향은 수평으로만. 접선이 0이면(점이 겹침) 앞 단면 방향을 그대로 쓴다
            Vector3 flatTangent = new Vector3(tangent.x, 0f, tangent.z);
            if(flatTangent.sqrMagnitude > 1e-6f)
            {
                forward = flatTangent.normalized;
            }

            Vector3 right = new Vector3(forward.z, 0f, -forward.x);   // 위(0,1,0) × 앞 = 오른쪽
            Vector3 center = new Vector3(position.x, _lift, position.z);
            float v = t * length / Mathf.Max(0.01f, _width);          // 텍스처가 폭 비율대로 반복되게

            vertices[i * 2] = center - right * half;
            vertices[i * 2 + 1] = center + right * half;
            uvs[i * 2] = new Vector2(0f, v);
            uvs[i * 2 + 1] = new Vector2(1f, v);
            normals[i * 2] = Vector3.up;
            normals[i * 2 + 1] = Vector3.up;
        }

        // 단면 두 개(왼a 오b / 왼c 오d) 사이 사각형 = 삼각형 두 개. 위에서 봐서 시계 방향이 앞면
        for(int i = 0; i < segments; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;
            int k = i * 6;
            triangles[k] = a;
            triangles[k + 1] = c;
            triangles[k + 2] = d;
            triangles[k + 3] = a;
            triangles[k + 4] = d;
            triangles[k + 5] = b;
        }

        _mesh.indexFormat = vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        _mesh.vertices = vertices;
        _mesh.normals = normals;
        _mesh.uv = uvs;
        _mesh.triangles = triangles;
        _mesh.RecalculateBounds();
    }
}
