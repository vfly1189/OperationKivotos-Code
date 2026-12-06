using UnityEngine;

// 월드에 놓을 수 있는 것의 공통 부모 — 부품(MapPartDef)과 블록(MapBlockDef).
// 배치 한 줄(WorldPlacement)이 둘을 같은 칸에 담고, 배치 도구 · 겹침 검사가 같은 코드로 다룬다.
//
// 공통 규칙: 루트 = 바닥의 가운데(y 0), 바닥 크기(Footprint)는 루트를 가운데에 두고 펼친 사각형이다.
public abstract class MapPlaceableDef : ScriptableObject
{
    [SerializeField] protected GameObject _prefab;
    [SerializeField] protected string _theme;

    public GameObject Prefab => _prefab;
    public string Theme => _theme;

    // 바닥 크기(유닛). x = 루트 X 방향 폭, y = 루트 Z 방향 길이
    public abstract Vector2 Footprint { get; }
}
