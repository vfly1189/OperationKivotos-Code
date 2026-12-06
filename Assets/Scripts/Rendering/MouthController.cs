using UnityEngine;
using UnityEngine.Serialization;

// 입 모양 바꾸기 — 애니메이션 이벤트 SetMouthTile(int)을 받아 CharToon의 _MouthOffset(입 아틀라스 칸)을 바꾼다.
//  재질(EyeMouth) 쪽 준비는 이미 되어 있다: _UseMouthTex = 1, _MouthTex = Character_Mouth_High (8×8 아틀라스)
//  캐릭터 프리팹에 저장된 연결(targetRenderer)이 그대로 붙도록 FormerlySerializedAs로 옛 이름을 받는다
//
//  - renderer.materials(재질 복제 — 캐릭터가 생길 때마다 재질이 새로 생기고 안 지워짐) 대신
//    MaterialPropertyBlock으로 그 재질 칸에만 값을 덮는다 → 공유 재질 그대로, 복제 없음
//  - 재질 찾기는 Awake에서 (첫 이벤트가 0초에 와도 준비돼 있게)
public class MouthController : MonoBehaviour
{
    static readonly int MouthOffsetId = Shader.PropertyToID("_MouthOffset");
    const int AtlasSize = 8;   // 8×8 칸

    [FormerlySerializedAs("targetRenderer")]
    [SerializeField] Renderer _targetRenderer;

    MaterialPropertyBlock _block;
    int _materialIndex = -1;   // EyeMouth 재질 칸. 못 찾으면 -1 → 이벤트 무시

    // EyeMouth 재질이 몇 번째 칸인지 찾아 둔다
    void Awake()
    {
        if (_targetRenderer == null) _targetRenderer = GetComponent<Renderer>();
        if (_targetRenderer == null) return;

        Material[] materials = _targetRenderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null && materials[i].name.Contains("EyeMouth"))
            {
                _materialIndex = i;
                break;
            }
        }

        if (_materialIndex < 0) GameLog.LogError($"[MouthController] {name}: EyeMouth 재질 없음");
        _block = new MaterialPropertyBlock();
    }

    // 애니메이션 이벤트에서 호출 (함수 이름 · 인자 형식은 클립에 저장돼 있어 바꾸면 안 됨)
    //  값 = 가로 칸 × 100 + 세로 칸 (예: 401 = 가로 4 · 세로 1). 세로는 아래에서부터 (UV 원점이 왼쪽 아래)
    //   - 근거: 클립에 든 값이 401 · 502 · 704처럼 두 자리가 각각 0~7 → 아틀라스에서 그림이 차 있는 칸과 대조해 이 해석이 맞았다
    //   - 가로 0 열은 비어 있다 → 0 · 2 같은 값 = 얼굴에 그려진 기본 입 그대로
    //   - 음수(노노미 -704 등)는 뜻을 모른다 → 일단 절댓값으로 같은 칸을 쓴다
    public void SetMouthTile(int index)
    {
        if (_materialIndex < 0) return;

        int value = Mathf.Abs(index);
        int x = value / 100;
        int y = value % 100;
        if (x >= AtlasSize || y >= AtlasSize)
        {
            GameLog.LogError($"[MouthController] {name}: 입 칸 값 {index} 범위 밖");
            return;
        }

        _targetRenderer.GetPropertyBlock(_block, _materialIndex);
        _block.SetVector(MouthOffsetId, new Vector4(x, y, 0f, 0f));
        _targetRenderer.SetPropertyBlock(_block, _materialIndex);
    }
}
