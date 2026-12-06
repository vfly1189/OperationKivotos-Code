using System.Collections.Generic;
using UnityEngine;

// 월드 편집 씬(World_Edit)의 대표 — WorldDef(원본)와 씬(결과)을 잇는다.
//  · 자식 "Chunk_x_z" 아래 = 조각 데이터에서 생성된 결과물. 생성 · 편집은 에디터 코드(WorldSceneSync · WorldPlaceTool)가 한다.
//  · 편집 범위 = 고른 지역 + 테두리 한 줄 조각만 생성한다 (월드 전체를 띄우면 에디터가 무거워짐).
//  · 이 오브젝트는 원점에 회전 · 크기 없이 둔다 (월드 좌표 = 씬 좌표).
//  · 게임 실행 중에는 아무것도 하지 않는다. 실행 중 월드는 4단계에서 구운 조각 씬으로 불러온다.
public class WorldRoot : MonoBehaviour
{
    public const string ChunkPrefix = "Chunk_";

    [SerializeField] WorldDef _world;
    [Tooltip("편집 중인 지역 번호 (WorldDef 지역 목록 순서). 여러 개 고르면 지역 사이 샛길 작업 가능")]
    [SerializeField] List<int> _editRegions = new List<int> { 0 };

    public WorldDef World => _world;
    public List<int> EditRegions => _editRegions;

    public static string ChunkName(Vector2Int c) => $"{ChunkPrefix}{c.x:00}_{c.y:00}";

    // 편집 범위 조각 = 고른 지역 사각형을 사방 한 줄 넓힌 것 (월드 밖은 뺀다)
    public HashSet<Vector2Int> EditChunks()
    {
        HashSet<Vector2Int> result = new HashSet<Vector2Int>();
        if (_world == null) return result;
        foreach (int i in _editRegions)
        {
            if (i < 0 || i >= _world.Regions.Count) continue;
            RectInt r = _world.Regions[i].Chunks;
            for (int x = r.xMin - 1; x <= r.xMax; x++)
            for (int z = r.yMin - 1; z <= r.yMax; z++)
            {
                Vector2Int c = new Vector2Int(x, z);
                if (_world.Contains(c)) result.Add(c);
            }
        }
        return result;
    }

    // 지역 = 바닥에 색 상자, 편집 범위 = 조각 격자 (선택했을 때만)
    void OnDrawGizmos()
    {
        if (_world == null) return;
        Vector2 size = _world.Size;
        Gizmos.color = new Color(0.4f, 0.45f, 0.5f);
        Gizmos.DrawWireCube(new Vector3(size.x * 0.5f, 0f, size.y * 0.5f), new Vector3(size.x, 0f, size.y));

        float chunk = _world.ChunkSize;
        for (int i = 0; i < _world.Regions.Count; i++)
        {
            WorldRegion region = _world.Regions[i];
            Vector3 center = new Vector3(region.Chunks.center.x * chunk, 0.02f, region.Chunks.center.y * chunk);
            Vector3 extent = new Vector3(region.Chunks.width * chunk, 0f, region.Chunks.height * chunk);
            bool editing = _editRegions.Contains(i);
            Gizmos.color = new Color(region.Color.r, region.Color.g, region.Color.b, editing ? 0.06f : 0.22f);
            Gizmos.DrawCube(center, extent);
            Gizmos.color = region.Color;
            Gizmos.DrawWireCube(center, extent);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (_world == null) return;
        Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
        foreach (Vector2Int c in EditChunks())
        {
            Rect r = _world.ChunkRect(c);
            Gizmos.DrawWireCube(new Vector3(r.center.x, 0.03f, r.center.y), new Vector3(r.width, 0f, r.height));
        }
    }
}
