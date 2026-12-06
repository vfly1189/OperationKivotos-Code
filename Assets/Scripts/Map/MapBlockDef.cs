using System.Collections.Generic;
using UnityEngine;

// 블록의 어느 변인가 (블록 로컬 기준). 출입구 위치에 쓴다.
public enum MapBlockSide { PlusZ, MinusZ, PlusX, MinusX }

// 블록 출입구 — 도로나 다른 블록이 붙는 자리. 추출할 때 실제로 걸을 수 있는 길을 재서 채운다.
[System.Serializable]
public struct MapBlockEntrance
{
    public MapBlockSide Side;
    public int OffsetCells;   // 그 변의 가운데에서 몇 칸 옆인가 (0 = 가운데 = 격자 줄 위)
    public int WidthCells;    // 출입구 폭 (칸, 올림)

    [Tooltip("실측: 걷는 길 가운데 (블록 로컬 유닛, 변을 따라). 0이면 격자 줄과 딱 맞음")]
    public float MeasuredCenter;
    [Tooltip("실측: 걷는 길 폭 (유닛)")]
    public float MeasuredWidth;
    [Tooltip("이 출입구를 막는 Collision 벽 묶음 (Stage 기준 경로). 블록을 이을 때 이 묶음만 끈다. 비었으면 막힌 벽 없음")]
    public string GatePath;
}

// 블록 = 원작 스테이지 한 판을 통째로 정리한 것 (광장 · 보스 구역 같은 명소용).
// 블록 추출기(MapBlockBuilder)가 만들고, 블록 배치 도구가 읽는다.
//
// 블록 프리팹 규칙 — 부품과 같다.
//  1. 루트 위치: x = 걷는 길(출입구) 가운데 · z = 바닥 길이의 가운데 · y = 걷는 면 높이
//     → 폭 칸 수를 짝수로 맞추므로, 칸 사각형 가운데에 놓으면 출입구 가운데가 격자 줄 위에 온다
//  2. 긴 축 = Z (원작 스테이지는 한쪽으로 긴 띠 모양)
//  3. 원작 스테이지는 자식 "Stage" 하나에 통째로 들어 있다. 위치 · 회전 보정은 그 자식이 떠안는다.
[CreateAssetMenu(menuName = "Kivotos/Map/Block Def", fileName = "MapBlockDef")]
public class MapBlockDef : MapPlaceableDef
{
    // _prefab · _theme 는 부모(MapPlaceableDef)에 있다.

    [Tooltip("걷는 바닥 크기(유닛). x = 폭, y = 길이(Z)")]
    [SerializeField] Vector2 _floorSize;
    [Tooltip("격자에서 차지하는 칸 수. 폭 = 루트에서 바닥 끝까지 먼 쪽 기준 짝수 칸, 길이 = 올림")]
    [SerializeField] Vector2Int _sizeCells;
    [SerializeField] float _cellSize;

    [Tooltip("이 상자 밖에 중심이 있는 오브젝트는 추출할 때 지운다 (블록 로컬, 높이는 안 봄)")]
    [SerializeField] Bounds _crop;
    [SerializeField] List<MapBlockEntrance> _entrances = new List<MapBlockEntrance>();

    [Header("원본 (다시 자르기용 — 원본이 있는 PC에서만)")]
    [SerializeField] string _sourceName;
    [SerializeField] string _sourceGuid;   // 원본 스테이지 프리팹 GUID. 참조로 들면 클론한 PC에서 깨지므로 문자열로만 둔다

    // 월드에서 차지하는 바닥 = 칸 사각형 (루트가 가운데라 폭 짝수 칸 · 길이 칸이 그대로 펼쳐진다)
    public override Vector2 Footprint => (Vector2)_sizeCells * _cellSize;
    public Vector2 FloorSize => _floorSize;
    public Vector2Int SizeCells => _sizeCells;
    public float CellSize => _cellSize;
    public Bounds Crop => _crop;
    public IReadOnlyList<MapBlockEntrance> Entrances => _entrances;
    public string SourceName => _sourceName;
    public string SourceGuid => _sourceGuid;

#if UNITY_EDITOR
    public void EditorSet(GameObject prefab, string theme, string sourceName, string sourceGuid,
                          Vector2 floorSize, Vector2Int sizeCells, float cellSize, Bounds crop, List<MapBlockEntrance> entrances)
    {
        _prefab = prefab;
        _theme = theme;
        _sourceName = sourceName;
        _sourceGuid = sourceGuid;
        _floorSize = floorSize;
        _cellSize = cellSize;
        _sizeCells = sizeCells;
        _crop = crop;
        _entrances = entrances;
    }
#endif
}
