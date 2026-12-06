using UnityEngine;

// 칸 하나에 칠하는 바닥 종류. 숫자가 클수록 경계 띠를 자기 쪽에 갖는다(인도 > 차도 > 땅).
public enum WorldSurface : byte
{
    Ground = 0,     // 칠 안 함 = 지역 기본 바닥
    Road = 1,       // 차도
    Sidewalk = 2,   // 인도
}

// 바닥 그림 한 종류 — 아틀라스 안의 사각형 + 그 사각형이 몇 칸에 걸쳐 반복되는가.
[System.Serializable]
public struct RoadTile
{
    [Tooltip("아틀라스 안 사각형 (0~1, 왼쪽 아래 기준)")]
    public Rect Uv;
    [Tooltip("이 그림 한 장이 덮는 칸 수 (가로 = 세로). 2면 2×2칸 = 4×4유닛에 한 번 반복")]
    [Min(1)] public int Cells;

    public bool IsSet => Uv.width > 0f && Uv.height > 0f;
}

// 경계 띠 — 종류가 바뀌는 칸 변에 까는 가는 띠(연석).
[System.Serializable]
public struct RoadEdge
{
    [Tooltip("아틀라스 안 사각형. 긴 쪽이 변을 따라 눕는다")]
    public Rect Uv;
    [Tooltip("띠 폭 (유닛)")]
    [Min(0.02f)] public float Width;
    [Tooltip("띠 그림이 변을 따라 몇 칸마다 반복되는가")]
    [Min(1)] public int Cells;
    [Tooltip("바깥(경계) 쪽과 안쪽을 뒤집는다")]
    public bool Flip;

    public bool IsSet => Uv.width > 0f && Uv.height > 0f;
}

// 도로 스타일 — 지역 하나의 바닥 그림 묶음(땅 · 차도 · 인도 · 경계 띠).
//  · 원본 스테이지 바닥 재질(아틀라스)을 그대로 쓰고, 그 안에서 쓸 구역만 사각형으로 고른다 → 새 텍스처 파일 없음
//  · 고르는 창: Kivotos/Map/도로 스타일 (RoadStyleWindow)
//  · 메시는 칸마다 사각형 하나를 만들고 UV를 이 구역에 맞춘다 (WorldSurfaceMesh)
[CreateAssetMenu(menuName = "Kivotos/Map/Road Style", fileName = "RoadStyle")]
public class RoadStyleDef : ScriptableObject
{
    [Tooltip("원본 스테이지 바닥이 쓰는 재질 (예: Backstreet/Materials/backstreet_none_01)")]
    [SerializeField] Material _material;
    [SerializeField] RoadTile _ground = new RoadTile { Cells = 2 };
    [SerializeField] RoadTile _road = new RoadTile { Cells = 2 };
    [SerializeField] RoadTile _sidewalk = new RoadTile { Cells = 1 };
    [SerializeField] RoadEdge _edge = new RoadEdge { Width = 0.3f, Cells = 1 };
    [Tooltip("구역 테두리를 이만큼(텍셀) 안으로 줄인다. 멀리서 밉맵이 옆 그림을 섞어 칸 줄이 보이는 것을 막는다")]
    [SerializeField, Range(0f, 8f)] float _insetTexels = 2f;

    [Header("섞는 바닥 (12-05 2차) — 넣으면 위 아틀라스 칸 방식 대신 이걸 쓴다")]
    [Tooltip("OperationKivotos/MapGround 재질. 땅 · 테두리 · 길 그림과 경계 모양 값이 들어 있다")]
    [SerializeField] Material _groundMaterial;
    [Tooltip("길 모서리를 둥글게 하는 반지름 (유닛). 0 = 칸 모양 그대로(각짐) · 2 이상 = 굽은 길")]
    [SerializeField, Range(0f, 4f)] float _smooth = 1.5f;

    public Material Material => _material;
    public RoadEdge Edge => _edge;
    public float InsetTexels => _insetTexels;
    public Material GroundMaterial => _groundMaterial;
    public float Smooth => _smooth;

    public RoadTile Tile(WorldSurface surface) => surface switch
    {
        WorldSurface.Road => _road,
        WorldSurface.Sidewalk => _sidewalk,
        _ => _ground,
    };
}
