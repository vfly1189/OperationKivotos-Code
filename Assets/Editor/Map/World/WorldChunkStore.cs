using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 조각 파일 창고 — 찾기 · 만들기 · 배치 넣고 빼기 · 조각 사이 옮기기.
// 조각 파일은 WorldDef 에셋 옆 "Chunks" 폴더에 Chunk_x_z.asset으로 둔다.
//
// Undo: 넣기 · 빼기는 조각 파일 변경을 Undo에 기록한다(recordUndo). 파일을 새로 만드는 것은 Undo 대상이 아니다
//       (되돌리면 빈 조각 파일이 남을 수 있다 → 인스펙터 [빈 조각 파일 정리]).
public static class WorldChunkStore
{
    // 월드마다 불러온 조각 캐시. 프로젝트 파일이 바뀌면 비운다(다른 곳에서 지우거나 git으로 바뀐 경우 대비).
    static readonly Dictionary<WorldDef, Dictionary<Vector2Int, WorldChunk>> Cache = new Dictionary<WorldDef, Dictionary<Vector2Int, WorldChunk>>();

    [InitializeOnLoadMethod]
    static void Hook() => EditorApplication.projectChanged += Cache.Clear;

    public static string ChunkFolder(WorldDef world) =>
        Path.GetDirectoryName(AssetDatabase.GetAssetPath(world)).Replace('\\', '/') + "/Chunks";

    public static Dictionary<Vector2Int, WorldChunk> All(WorldDef world)
    {
        if (Cache.TryGetValue(world, out var map) && map.Values.All(c => c != null)) return map;

        map = new Dictionary<Vector2Int, WorldChunk>();
        string folder = ChunkFolder(world);
        if (AssetDatabase.IsValidFolder(folder))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:WorldChunk", new[] { folder }))
            {
                WorldChunk chunk = AssetDatabase.LoadAssetAtPath<WorldChunk>(AssetDatabase.GUIDToAssetPath(guid));
                if (chunk != null && chunk.World == world) map[chunk.Coord] = chunk;
            }
        }
        Cache[world] = map;
        return map;
    }

    public static WorldChunk Get(WorldDef world, Vector2Int coord, bool create)
    {
        Dictionary<Vector2Int, WorldChunk> map = All(world);
        if (map.TryGetValue(coord, out WorldChunk chunk)) return chunk;
        if (!create) return null;

        string folder = ChunkFolder(world);
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), "Chunks");
        }
        chunk = ScriptableObject.CreateInstance<WorldChunk>();
        chunk.EditorInit(world, coord);
        AssetDatabase.CreateAsset(chunk, $"{folder}/{WorldRoot.ChunkName(coord)}.asset");
        map[coord] = chunk;
        return chunk;
    }

    // 편집 범위에 보여야 하는 배치 = 자기 조각이 범위 안이거나, 걸친 조각 중 하나라도 범위 안
    public static IEnumerable<(WorldChunk chunk, WorldPlacement p)> Visible(WorldDef world, HashSet<Vector2Int> chunks)
    {
        foreach (WorldChunk chunk in All(world).Values)
        {
            foreach (WorldPlacement p in chunk.Placements)
            {
                if (chunks.Contains(chunk.Coord) || p.Covered.Any(chunks.Contains)) yield return (chunk, p);
            }
        }
    }

    public static WorldPlacement Find(WorldDef world, string id, out WorldChunk owner)
    {
        foreach (WorldChunk chunk in All(world).Values)
        {
            WorldPlacement p = chunk.Placements.Find(x => x.Id == id);
            if (p != null) { owner = chunk; return p; }
        }
        owner = null;
        return null;
    }

    // 새 배치를 자기 조각에 넣는다. 월드 밖이면 false.
    public static bool Add(WorldDef world, WorldPlacement p, bool recordUndo)
    {
        Vector2Int coord = world.ChunkOf(p.Position);
        if (!world.Contains(coord)) return false;

        if (string.IsNullOrEmpty(p.Id)) p.Id = NewId();
        p.Covered = world.ChunksTouching(p.Position, p.Yaw, p.Footprint);
        WorldChunk chunk = Get(world, coord, true);
        if (recordUndo) Undo.RecordObject(chunk, "배치");
        chunk.Placements.Add(p);
        EditorUtility.SetDirty(chunk);
        return true;
    }

    public static void Remove(WorldDef world, string id, bool recordUndo)
    {
        WorldPlacement p = Find(world, id, out WorldChunk chunk);
        if (p == null) return;
        if (recordUndo) Undo.RecordObject(chunk, "배치 지우기");
        chunk.Placements.Remove(p);
        EditorUtility.SetDirty(chunk);
    }

    // 위치 · 각도를 바꾼다. 자기 조각이 바뀌면 옆 조각 파일로 옮긴다. 월드 밖이면 false (그대로 둠).
    public static bool Move(WorldDef world, string id, Vector2 position, float yaw, bool recordUndo)
    {
        WorldPlacement p = Find(world, id, out WorldChunk from);
        if (p == null) return false;
        Vector2Int coord = world.ChunkOf(position);
        if (!world.Contains(coord)) return false;

        WorldChunk to = coord == from.Coord ? from : Get(world, coord, true);
        if (recordUndo)
        {
            Undo.RecordObject(from, "배치 옮기기");
            if (to != from) Undo.RecordObject(to, "배치 옮기기");
        }
        p.Position = position;
        p.Yaw = Mathf.Repeat(yaw, 360f);
        p.Covered = world.ChunksTouching(position, p.Yaw, p.Footprint);
        if (to != from)
        {
            from.Placements.Remove(p);
            to.Placements.Add(p);
            EditorUtility.SetDirty(to);
        }
        EditorUtility.SetDirty(from);
        return true;
    }

    // 높이 · 기울기 · 크기를 바꾼다 (위치 · 각도는 Move). 크기가 바뀌면 걸친 조각도 다시 계산.
    public static void SetPose(WorldDef world, string id, float height, Vector2 tilt, float scale, bool recordUndo)
    {
        WorldPlacement p = Find(world, id, out WorldChunk chunk);
        if (p == null) return;
        if (recordUndo) Undo.RecordObject(chunk, "배치 자세");
        p.Height = height;
        p.Tilt = tilt;
        p.Scale = Mathf.Approximately(scale, 1f) ? 0f : scale;
        p.Covered = world.ChunksTouching(p.Position, p.Yaw, p.Footprint);
        EditorUtility.SetDirty(chunk);
    }

    // ───────────────────────── 구역 ─────────────────────────

    // 편집 범위에 보여야 하는 구역 = 걸친 조각 중 하나라도 범위 안
    public static IEnumerable<(WorldChunk chunk, WorldZone zone)> VisibleZones(WorldDef world, HashSet<Vector2Int> chunks)
    {
        foreach (WorldChunk chunk in All(world).Values)
        {
            foreach (WorldZone z in chunk.Zones)
            {
                if (chunks.Contains(chunk.Coord) || z.Covered.Any(chunks.Contains)) yield return (chunk, z);
            }
        }
    }

    public static WorldZone FindZone(WorldDef world, string id, out WorldChunk owner)
    {
        foreach (WorldChunk chunk in All(world).Values)
        {
            WorldZone z = chunk.Zones.Find(x => x.Id == id);
            if (z != null) { owner = chunk; return z; }
        }
        owner = null;
        return null;
    }

    public static bool AddZone(WorldDef world, WorldZone zone, bool recordUndo)
    {
        Vector2Int coord = world.ChunkOfCell(zone.CenterCell);
        if (!world.Contains(coord)) return false;
        if (string.IsNullOrEmpty(zone.Id)) zone.Id = NewId();
        zone.Covered = world.ChunksTouchingCells(zone.Cells);
        WorldChunk chunk = Get(world, coord, true);
        if (recordUndo) Undo.RecordObject(chunk, "구역 만들기");
        chunk.Zones.Add(zone);
        EditorUtility.SetDirty(chunk);
        return true;
    }

    public static void RemoveZone(WorldDef world, string id, bool recordUndo)
    {
        WorldZone z = FindZone(world, id, out WorldChunk chunk);
        if (z == null) return;
        if (recordUndo) Undo.RecordObject(chunk, "구역 지우기");
        chunk.Zones.Remove(z);
        EditorUtility.SetDirty(chunk);
    }

    // 크기 · 자리를 바꾼다. 주인 조각이 바뀌면 옆 조각 파일로 옮긴다. 월드 밖이면 false.
    public static bool SetZoneCells(WorldDef world, string id, RectInt cells, bool recordUndo)
    {
        WorldZone z = FindZone(world, id, out WorldChunk from);
        if (z == null || cells.width < 1 || cells.height < 1) return false;
        Vector2Int coord = world.ChunkOfCell(new Vector2Int(cells.x + cells.width / 2, cells.y + cells.height / 2));
        if (!world.Contains(coord)) return false;

        WorldChunk to = coord == from.Coord ? from : Get(world, coord, true);
        if (recordUndo)
        {
            Undo.RecordObject(from, "구역 고치기");
            if (to != from) Undo.RecordObject(to, "구역 고치기");
        }
        z.Cells = cells;
        z.Covered = world.ChunksTouchingCells(cells);
        if (to != from)
        {
            from.Zones.Remove(z);
            to.Zones.Add(z);
            EditorUtility.SetDirty(to);
        }
        EditorUtility.SetDirty(from);
        return true;
    }

    // 배치도 칠한 칸도 없는 조각 파일을 지운다 (Undo 불가 — 파일 삭제)
    public static int DeleteEmpty(WorldDef world)
    {
        List<WorldChunk> empty = All(world).Values.Where(c => c.IsEmpty).ToList();
        foreach (WorldChunk chunk in empty) AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(chunk));
        Cache.Remove(world);
        return empty.Count;
    }

    public static string NewId() => System.Guid.NewGuid().ToString("N").Substring(0, 8);
}
