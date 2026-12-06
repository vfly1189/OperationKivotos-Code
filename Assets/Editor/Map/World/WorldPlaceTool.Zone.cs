using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

// 월드 배치 도구 — 구역 모드 (사냥 구역).
//
//  · 빈 땅을 끌기 = 새 구역 (칸 단위, 최소 2×2칸) · 기존 구역 안을 클릭 = 고르기
//  · 고른 구역: 네 모서리 손잡이 = 크기 바꾸기, 가운데 손잡이 = 옮기기 (칸에 맞춤)
//  · Del · Backspace = 지우기 · Esc = 고르기 풀기 → 구역 모드 끄기
//  · 만들거나 고치고 손을 떼면 구역 안 브러시 건물을 비운다 (손 배치 건물 · 도로는 경고만)
//  · 만들기 · 고치기 · 지우기는 Undo 된다 (조각 파일 기록 + 지운 건물까지 한 묶음)
public partial class WorldPlaceTool
{
    public static bool ZoneMode { get; private set; }

    bool _zoneDragging;
    Vector2Int _zoneStart, _zoneNow;
    bool _zoneEdited;   // 손잡이로 고쳤다 → 손을 뗄 때 브러시 건물 비우기

    public static void SetZoneMode(bool on)
    {
        ZoneMode = on;
        if (on)
        {
            Brush = null;
            Paint = null;
            ToolManager.SetActiveTool<WorldPlaceTool>();
        }
        SceneView.RepaintAll();
    }

    void ZoneModeGUI(WorldRoot root, Event e, int control, bool hasGround, Vector2 ground)
    {
        WorldDef world = root.World;
        float cell = world.CellSize;

        // 손잡이로 고친 뒤 손을 떼면 한 번 정리
        if (e.rawType == EventType.MouseUp && _zoneEdited)
        {
            _zoneEdited = false;
            WorldZone edited = WorldChunkStore.FindZone(world, WorldZoneEdit.SelectedId ?? "", out _);
            if (edited != null) WorldZoneEdit.ClearBrushBuildings(root, edited);
        }

        WorldZone selected = WorldZoneEdit.SelectedId != null ? WorldChunkStore.FindZone(world, WorldZoneEdit.SelectedId, out _) : null;
        if (selected == null) WorldZoneEdit.SelectedId = null;
        else ZoneHandles(world, selected);

        HandleZoneKeys(root, e, selected);
        if (!hasGround && !_zoneDragging) return;

        Vector2Int at = world.CellOf(ground);
        switch (e.type)
        {
            case EventType.MouseDown when e.button == 0 && !e.alt && HandleUtility.nearestControl == control:
            {
                WorldZone hit = ZoneAt(root, at);
                if (hit != null)
                {
                    WorldZoneEdit.SelectedId = hit.Id;   // 구역 안 클릭 = 고르기
                }
                else
                {
                    WorldZoneEdit.SelectedId = null;
                    _zoneDragging = true;
                    _zoneStart = _zoneNow = at;
                    GUIUtility.hotControl = control;
                }
                e.Use();
                break;
            }
            case EventType.MouseDrag when _zoneDragging && GUIUtility.hotControl == control:
                _zoneNow = at;
                e.Use();
                break;
            case EventType.MouseUp when _zoneDragging && GUIUtility.hotControl == control:
            {
                _zoneDragging = false;
                GUIUtility.hotControl = 0;
                RectInt cells = DragCells();
                if (cells.width >= 2 && cells.height >= 2) CreateZone(root, cells);
                e.Use();
                break;
            }
        }

        if (_zoneDragging && e.type == EventType.Repaint)
        {
            RectInt cells = DragCells();
            Rect r = new Rect(cells.x * cell, cells.y * cell, cells.width * cell, cells.height * cell);
            Vector3[] verts =
            {
                new Vector3(r.xMin, 0.1f, r.yMin), new Vector3(r.xMax, 0.1f, r.yMin),
                new Vector3(r.xMax, 0.1f, r.yMax), new Vector3(r.xMin, 0.1f, r.yMax),
            };
            Handles.DrawSolidRectangleWithOutline(verts, new Color(1f, 0.55f, 0.1f, 0.15f), Color.white);
            Handles.Label(verts[3], $"{r.width:0}×{r.height:0}", EditorStyles.whiteBoldLabel);
        }
        DrawCursorGrid(world, ground);
    }

    // 끈 두 칸을 둘 다 포함하는 사각형
    RectInt DragCells()
    {
        Vector2Int min = Vector2Int.Min(_zoneStart, _zoneNow), max = Vector2Int.Max(_zoneStart, _zoneNow);
        return new RectInt(min.x, min.y, max.x - min.x + 1, max.y - min.y + 1);
    }

    static WorldZone ZoneAt(WorldRoot root, Vector2Int cell)
    {
        foreach ((WorldChunk _, WorldZone z) in WorldChunkStore.VisibleZones(root.World, root.EditChunks()))
        {
            if (z.Cells.Contains(cell)) return z;
        }
        return null;
    }

    void CreateZone(WorldRoot root, RectInt cells)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        int number = 1;
        foreach (WorldChunk c in WorldChunkStore.All(root.World).Values) number += c.Zones.Count;
        WorldZone zone = new WorldZone { Name = $"사냥 구역 {number}", Cells = cells };
        if (!WorldChunkStore.AddZone(root.World, zone, recordUndo: true)) return;
        int cleared = WorldZoneEdit.ClearBrushBuildings(root, zone);
        WorldZoneEdit.SelectedId = zone.Id;
        Undo.SetCurrentGroupName($"구역 만들기: {zone.Name}");
        Undo.CollapseUndoOperations(group);
        if (cleared > 0) SceneView.lastActiveSceneView?.ShowNotification(new GUIContent($"구역 안 브러시 건물 {cleared}채를 비웠다"), 1.5f);
    }

    // 모서리 4개 = 크기, 가운데 = 옮기기. 칸 격자에 맞춘다.
    void ZoneHandles(WorldDef world, WorldZone zone)
    {
        float cell = world.CellSize;
        RectInt c = zone.Cells;
        Rect r = zone.WorldRect(cell);
        float size = HandleUtility.GetHandleSize(new Vector3(r.center.x, 0f, r.center.y)) * 0.12f;
        Handles.color = new Color(1f, 0.55f, 0.1f);

        Vector3[] corners =
        {
            new Vector3(r.xMin, 0.1f, r.yMin), new Vector3(r.xMax, 0.1f, r.yMin),
            new Vector3(r.xMax, 0.1f, r.yMax), new Vector3(r.xMin, 0.1f, r.yMax),
        };
        for (int i = 0; i < 4; i++)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(corners[i], size, Vector3.zero, Handles.CubeHandleCap);
            if (!EditorGUI.EndChangeCheck()) continue;

            // 모서리를 가장 가까운 격자 줄로
            int gx = Mathf.RoundToInt(moved.x / cell), gz = Mathf.RoundToInt(moved.z / cell);
            int xMin = c.xMin, xMax = c.xMax, zMin = c.yMin, zMax = c.yMax;
            if (i == 0 || i == 3) xMin = Mathf.Min(gx, xMax - 2); else xMax = Mathf.Max(gx, xMin + 2);
            if (i == 0 || i == 1) zMin = Mathf.Min(gz, zMax - 2); else zMax = Mathf.Max(gz, zMin + 2);
            ApplyZone(world, zone, new RectInt(xMin, zMin, xMax - xMin, zMax - zMin));
        }

        EditorGUI.BeginChangeCheck();
        Vector3 center = new Vector3(r.center.x, 0.1f, r.center.y);
        Vector3 to = Handles.FreeMoveHandle(center, size * 1.4f, Vector3.zero, Handles.RectangleHandleCap);
        if (EditorGUI.EndChangeCheck())
        {
            Vector2Int delta = new Vector2Int(Mathf.RoundToInt((to.x - center.x) / cell), Mathf.RoundToInt((to.z - center.z) / cell));
            if (delta != Vector2Int.zero) ApplyZone(world, zone, new RectInt(c.position + delta, c.size));
        }
    }

    void ApplyZone(WorldDef world, WorldZone zone, RectInt cells)
    {
        if (cells == zone.Cells) return;
        if (WorldChunkStore.SetZoneCells(world, zone.Id, cells, recordUndo: true)) _zoneEdited = true;
    }

    void HandleZoneKeys(WorldRoot root, Event e, WorldZone selected)
    {
        bool deleteCommand = (e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)
                             && (e.commandName == "SoftDelete" || e.commandName == "Delete");
        if (deleteCommand && selected != null)
        {
            if (e.type == EventType.ExecuteCommand) DeleteZone(root, selected);
            e.Use();
            return;
        }
        if (e.type != EventType.KeyDown) return;
        switch (e.keyCode)
        {
            case KeyCode.Backspace when selected != null:
                DeleteZone(root, selected);
                e.Use();
                break;
            case KeyCode.Escape:
                if (WorldZoneEdit.SelectedId != null) WorldZoneEdit.SelectedId = null;
                else SetZoneMode(false);
                e.Use();
                break;
        }
    }

    static void DeleteZone(WorldRoot root, WorldZone zone)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        WorldChunkStore.RemoveZone(root.World, zone.Id, recordUndo: true);
        Undo.SetCurrentGroupName($"구역 지우기: {zone.Name}");
        Undo.CollapseUndoOperations(group);
        WorldZoneEdit.SelectedId = null;
    }

    void DrawZonePanel(WorldRoot root)
    {
        GUILayout.Label("월드 배치 — 구역 (사냥 구역)", EditorStyles.boldLabel);
        GUILayout.Label("끌기 = 새 구역 · 안 클릭 = 고르기 · 모서리 = 크기 · 가운데 = 옮기기 · Del · Esc", EditorStyles.miniLabel);
        WorldZone zone = WorldZoneEdit.SelectedId != null ? WorldChunkStore.FindZone(root.World, WorldZoneEdit.SelectedId, out _) : null;
        if (zone != null)
        {
            EditorGUI.BeginChangeCheck();
            string name = EditorGUILayout.TextField(zone.Name);
            if (EditorGUI.EndChangeCheck())
            {
                WorldChunkStore.FindZone(root.World, zone.Id, out WorldChunk chunk);
                Undo.RecordObject(chunk, "구역 이름");
                zone.Name = name;
                EditorUtility.SetDirty(chunk);
            }
            WorldZoneEdit.Problems p = WorldZoneEdit.Check(root.World, zone);
            Rect r = zone.WorldRect(root.World.CellSize);
            GUILayout.Label($"{r.width:0}×{r.height:0}유닛 · 차도·인도 {p.SurfaceCells}칸 · 손 배치 건물 {p.HandPlaced}", EditorStyles.miniLabel);
        }
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("팔레트", EditorStyles.miniButton)) WorldPaletteWindow.Open();
            GUI.enabled = zone != null;
            if (GUILayout.Button("지우기 (Del)", EditorStyles.miniButton)) DeleteZone(root, zone);
            GUI.enabled = true;
            if (GUILayout.Button("구역 모드 끄기", EditorStyles.miniButton)) SetZoneMode(false);
        }
    }
}
