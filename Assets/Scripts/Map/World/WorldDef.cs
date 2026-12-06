using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// 지역 하나 — 학교 단위 큰 구역(시가지 · 아비도스 · 게헨나 …).
[System.Serializable]
public class WorldRegion
{
    public string Name;
    [Tooltip("이 지역 팔레트에 뜨는 부품 · 블록 목록. 스테이지 테마마다 하나씩 (예: 시가지 = Backstreet · Highway · Mainstreet …)")]
    public List<MapPartCatalog> Catalogs = new List<MapPartCatalog>();
    [HideInInspector, FormerlySerializedAs("Catalog")]
    public MapPartCatalog LegacyCatalog;   // 옛 한 칸짜리 필드 — 불러올 때 Catalogs로 옮기고 비운다
    [Tooltip("지역이 차지하는 조각 범위 (조각 좌표)")]
    public RectInt Chunks;
    [Tooltip("이 지역 바닥(땅 · 차도 · 인도) 그림. 비우면 월드 기본 스타일")]
    public RoadStyleDef Road;
    [Tooltip("이 지역 조명 · 색 분위기 (해 · 환경광 · 그림자 색 · 후처리). 비우면 씬 조명 그대로")]
    public RegionLook Look;
    public Color Color = new Color(0.5f, 0.55f, 0.6f);
}

// 월드 전체의 틀 — 칸 · 조각 크기, 월드 크기, 지역 목록. 배치 내용은 조각 파일(WorldChunk)에 나눠 담는다.
//
// 좌표 규칙
//  · 월드 원점(0,0) = 조각 (0,0)의 왼쪽 아래 모서리. x → 동쪽, z → 북쪽. 높이는 늘 0 (평평한 월드)
//  · 칸 = 2유닛 (배치 스냅 단위), 조각 = 32칸 = 64유닛 (로딩 · 굽기 단위)
[CreateAssetMenu(menuName = "Kivotos/Map/World Def", fileName = "WorldDef")]
public class WorldDef : ScriptableObject
{
    [SerializeField] float _cellSize = 2f;
    [SerializeField] int _chunkCells = 32;
    [SerializeField] Vector2Int _sizeChunks = new Vector2Int(20, 20);
    [SerializeField] List<WorldRegion> _regions = new List<WorldRegion>();
    [Tooltip("지역 밖(지역 사이 샛길 등)이나 지역에 스타일이 없을 때 쓰는 바닥 그림")]
    [SerializeField] RoadStyleDef _defaultRoad;

    public float CellSize => _cellSize;
    public int ChunkCells => _chunkCells;
    public RoadStyleDef DefaultRoad => _defaultRoad;
    public float ChunkSize => _cellSize * _chunkCells;
    public Vector2Int SizeChunks => _sizeChunks;
    public Vector2 Size => (Vector2)_sizeChunks * ChunkSize;
    public IReadOnlyList<WorldRegion> Regions => _regions;

    public Vector2Int ChunkOf(Vector2 position) =>
        new Vector2Int(Mathf.FloorToInt(position.x / ChunkSize), Mathf.FloorToInt(position.y / ChunkSize));

    // 월드 전체 칸 좌표 (칸 = 2유닛)
    public Vector2Int CellOf(Vector2 position) =>
        new Vector2Int(Mathf.FloorToInt(position.x / _cellSize), Mathf.FloorToInt(position.y / _cellSize));

    // 칸 좌표 → (조각, 조각 안 칸)
    public Vector2Int ChunkOfCell(Vector2Int cell) =>
        new Vector2Int(Mathf.FloorToInt((float)cell.x / _chunkCells), Mathf.FloorToInt((float)cell.y / _chunkCells));

    public RoadStyleDef RoadStyleOf(Vector2Int chunk)
    {
        int region = RegionIndexOf(chunk);
        RoadStyleDef style = region >= 0 ? _regions[region].Road : null;
        return style != null ? style : _defaultRoad;
    }

    public bool Contains(Vector2Int chunk) =>
        chunk.x >= 0 && chunk.y >= 0 && chunk.x < _sizeChunks.x && chunk.y < _sizeChunks.y;

    // 조각의 바닥 사각형 (월드 x, z)
    public Rect ChunkRect(Vector2Int chunk) =>
        new Rect(chunk.x * ChunkSize, chunk.y * ChunkSize, ChunkSize, ChunkSize);

#if UNITY_EDITOR
    // 옛 데이터(지역에 카탈로그 한 칸) → 목록으로 옮김
    void OnValidate()
    {
        foreach (WorldRegion r in _regions)
        {
            if (r.LegacyCatalog == null) continue;
            if (!r.Catalogs.Contains(r.LegacyCatalog)) r.Catalogs.Insert(0, r.LegacyCatalog);
            r.LegacyCatalog = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }
    }
#endif

    public int RegionIndexOf(Vector2Int chunk)
    {
        for (int i = 0; i < _regions.Count; i++)
        {
            if (_regions[i].Chunks.Contains(chunk)) return i;
        }
        return -1;
    }

    // 칸 사각형이 닿는 조각들 (월드 밖은 뺀다)
    public List<Vector2Int> ChunksTouchingCells(RectInt cells)
    {
        Vector2Int min = ChunkOfCell(cells.min), max = ChunkOfCell(cells.max - Vector2Int.one);
        List<Vector2Int> result = new List<Vector2Int>();
        for (int x = min.x; x <= max.x; x++)
        for (int z = min.y; z <= max.y; z++)
        {
            Vector2Int c = new Vector2Int(x, z);
            if (Contains(c)) result.Add(c);
        }
        return result;
    }

    // 돌린 바닥 사각형이 닿는 조각들 (월드 밖은 뺀다). 사각형을 감싸는 축 정렬 상자로 넉넉하게 잡는다.
    public List<Vector2Int> ChunksTouching(Vector2 position, float yaw, Vector2 footprint)
    {
        Vector2 half = WorldPlacement.RotatedHalfExtents(yaw, footprint);
        Vector2Int min = ChunkOf(position - half + Vector2.one * 0.01f);
        Vector2Int max = ChunkOf(position + half - Vector2.one * 0.01f);
        List<Vector2Int> result = new List<Vector2Int>();
        for (int x = min.x; x <= max.x; x++)
        for (int z = min.y; z <= max.y; z++)
        {
            Vector2Int c = new Vector2Int(x, z);
            if (Contains(c)) result.Add(c);
        }
        return result;
    }
}
