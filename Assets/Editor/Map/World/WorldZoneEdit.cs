using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 구역 편집 도우미 + Scene 뷰 그리기.
//
//  · 구역 안 브러시 건물 비우기: 구역을 만들거나 고치면 출처가 Brush인 건물 중 바닥이 구역과 겹치는 것을 지운다.
//    손으로 놓은 건물(Hand)은 건드리지 않고 경고만 한다.
//  · 경고: 구역 안 차도 · 인도 칸 수, 손으로 놓은 건물 수 → 빨간 테두리 + 숫자
//  · 그리기: 배치 도구가 켜져 있지 않아도 편집 범위 구역을 항상 주황 사각형으로 그린다 (게임에서는 안 보임)
[InitializeOnLoad]
public static class WorldZoneEdit
{
    static readonly Color ZoneColor = new Color(1f, 0.55f, 0.1f);

    // 지금 골라 둔 구역 (배치 도구 구역 모드 · 팔레트가 같이 쓴다)
    public static string SelectedId;

    static WorldZoneEdit()
    {
        SceneView.duringSceneGui += Draw;
    }

    public struct Problems
    {
        public int SurfaceCells;   // 구역 안 차도 · 인도 칸
        public int HandPlaced;     // 구역과 겹치는 손 배치 건물
        public bool Any => SurfaceCells > 0 || HandPlaced > 0;
    }

    public static Problems Check(WorldDef world, WorldZone zone)
    {
        Problems p = default;
        int n = world.ChunkCells;
        for (int z = zone.Cells.yMin; z < zone.Cells.yMax; z++)
        for (int x = zone.Cells.xMin; x < zone.Cells.xMax; x++)
        {
            Vector2Int c = world.ChunkOfCell(new Vector2Int(x, z));
            WorldChunk chunk = WorldChunkStore.Get(world, c, false);
            if (chunk != null && chunk.GetSurface(x - c.x * n, z - c.y * n) != WorldSurface.Ground) p.SurfaceCells++;
        }
        foreach (WorldPlacement placed in Overlapping(world, zone))
        {
            if (placed.Source == WorldPlacementSource.Hand) p.HandPlaced++;
        }
        return p;
    }

    // 구역 사각형과 바닥이 겹치는 배치 (걸친 조각만 훑는다)
    public static List<WorldPlacement> Overlapping(WorldDef world, WorldZone zone)
    {
        Rect r = zone.WorldRect(world.CellSize);
        Vector2[] box = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
        Vector2[] q = new Vector2[4];
        List<WorldPlacement> result = new List<WorldPlacement>();
        foreach ((WorldChunk _, WorldPlacement p) in WorldChunkStore.Visible(world, new HashSet<Vector2Int>(zone.Covered)))
        {
            if (p.Def == null) continue;
            WorldPlacement.Corners(p.Position, p.Yaw, p.Def.Footprint, q);
            if (WorldPlacement.Overlaps(box, q)) result.Add(p);
        }
        return result;
    }

    // 구역 안 브러시 건물 지우기 (데이터 + 씬, Undo 기록). 지운 개수를 돌려준다.
    public static int ClearBrushBuildings(WorldRoot root, WorldZone zone)
    {
        int count = 0;
        foreach (WorldPlacement p in Overlapping(root.World, zone))
        {
            if (p.Source != WorldPlacementSource.Brush || p.Locked) continue;
            WorldChunkStore.Remove(root.World, p.Id, recordUndo: true);
            WorldSceneSync.Remove(root, p.Id);
            count++;
        }
        return count;
    }

    // ───────────────────────── Scene 뷰 그리기 ─────────────────────────

    static void Draw(SceneView view)
    {
        if (Event.current.type != EventType.Repaint) return;
        WorldRoot root = Object.FindAnyObjectByType<WorldRoot>();
        if (root == null || root.World == null) return;
        WorldDef world = root.World;
        float cell = world.CellSize;

        foreach ((WorldChunk _, WorldZone zone) in WorldChunkStore.VisibleZones(world, root.EditChunks()))
        {
            Rect r = zone.WorldRect(cell);
            bool selected = zone.Id == SelectedId;
            Problems problems = selected ? Check(world, zone) : default;   // 경고 계산은 고른 구역만 (매 프레임 부담 줄이기)
            Color line = problems.Any ? Color.red : ZoneColor;
            Vector3[] verts =
            {
                new Vector3(r.xMin, 0.08f, r.yMin), new Vector3(r.xMax, 0.08f, r.yMin),
                new Vector3(r.xMax, 0.08f, r.yMax), new Vector3(r.xMin, 0.08f, r.yMax),
            };
            Handles.DrawSolidRectangleWithOutline(verts, new Color(ZoneColor.r, ZoneColor.g, ZoneColor.b, selected ? 0.22f : 0.12f), line);
            if (selected)
            {
                Handles.color = line;
                Handles.DrawAAPolyLine(4f, verts[0], verts[1], verts[2], verts[3], verts[0]);
            }

            string label = $"{zone.Name} · {r.width:0}×{r.height:0}";
            if (problems.SurfaceCells > 0) label += $"\n차도·인도 {problems.SurfaceCells}칸";
            if (problems.HandPlaced > 0) label += $"\n손 배치 건물 {problems.HandPlaced}";
            Handles.Label(new Vector3(r.xMin + 1f, 0.1f, r.yMax - 1f), label, EditorStyles.whiteBoldLabel);
        }
    }
}
