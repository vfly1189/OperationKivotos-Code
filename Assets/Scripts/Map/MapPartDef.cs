using UnityEngine;

// 맵 부품의 종류. 추출할 때 원본 이름(sb_city_01_building_02 …)으로 자동 분류하고, 창에서 바꿀 수 있다.
public enum MapPartCategory
{
    Building,      // 건물 본체 — 도로 채우기의 주재료
    BuildingProp,  // 건물에 붙는 것(간판 · 차양 · 실외기)
    Prop,          // 거리 소품(벤치 · 콘 · 가로등)
    Tree,
    Ground,        // 바닥 · 도로면
    Etc,
}

// 맵 부품 하나의 정보 (부품 = 메시 + 머티리얼 한 조합).
// 부품 추출기(MapPartExtractorWindow)가 만들고, 나중에 채우기 도구가 읽는다.
//
// 부품 프리팹 규칙 — 채우기 도구는 이 규칙만 믿고 놓는다.
//  1. 루트 위치 = 바닥 가운데 (메시 바닥이 y=0, 가로 · 세로 중심이 x=0, z=0)
//  2. 정면 = 루트 +Z 방향
//  3. 메시는 자식 하나("Mesh")에 있다. 회전 · 원점 보정은 전부 그 자식이 떠안는다.
[CreateAssetMenu(menuName = "Kivotos/Map/Part Def", fileName = "MapPartDef")]
public class MapPartDef : MapPlaceableDef
{
    // _prefab · _theme 는 부모(MapPlaceableDef)에 있다. 필드 이름이 같아서 기존 에셋도 그대로 읽힌다.
    [SerializeField] MapPartCategory _category;
    [Tooltip("바닥 크기(m). x = 폭(루트 X), y = 깊이(루트 Z)")]
    [SerializeField] Vector2 _footprint;
    [SerializeField] float _height;

    [Header("원본 (추출 기록)")]
    [SerializeField] string _sourceName;   // 원본 오브젝트 이름
    [SerializeField] string _sourceKey;    // 메시 + 머티리얼 식별값 — 같은 부품을 두 번 뽑지 않게
    [SerializeField] int _sourceCount;     // 원작 스테이지에서 몇 번 쓰였나 (자주 쓰인 것 = 무난한 부품)

    public MapPartCategory Category => _category;
    public override Vector2 Footprint => _footprint;
    public float Height => _height;
    public string SourceName => _sourceName;
    public string SourceKey => _sourceKey;
    public int SourceCount => _sourceCount;

#if UNITY_EDITOR
    // 에디터 도구 전용 — 런타임 코드는 읽기만 한다.
    public void EditorSetSource(GameObject prefab, string theme, MapPartCategory category,
                                string sourceName, string sourceKey, int sourceCount)
    {
        _prefab = prefab;
        _theme = theme;
        _category = category;
        _sourceName = sourceName;
        _sourceKey = sourceKey;
        _sourceCount = sourceCount;
    }

    public void EditorSetSize(Vector2 footprint, float height)
    {
        _footprint = footprint;
        _height = height;
    }
#endif
}
