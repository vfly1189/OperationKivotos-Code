using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

// 월드 배치 도구 (Scene 뷰) — 팔레트에서 고른 건물 · 소품 · 블록을 놓고, 놓인 것을 고르고 · 옮기고 · 돌리고 · 지운다.
// 팔레트 도로 탭에서 고르면 칸 칠하기(차도 · 인도)가 된다 → WorldPlaceTool.Paint.cs
// 팔레트 구역 탭에서 켜면 사냥 구역 그리기가 된다 → WorldPlaceTool.Zone.cs
//
//  그리기 모드(팔레트에서 고름): 고스트가 마우스를 따라온다 → 클릭 = 놓기
//  고르기 모드(고른 것 없음)   : 클릭 = 고르기, 끌기 = 옮기기
//  키: [ ] = 90° 돌리기 (Ctrl과 같이 = 15°) · Ctrl = 격자 스냅 끄기 · Del/Backspace = 지우기 · K = 고정 · Esc = 그리기 끄기/고르기 풀기
//      (R · L은 유니티 전역 단축키(Scale 도구 · 고르기 잠금)라서 쓰지 않는다)
//
//  · 위치 = 마우스 광선이 y=0 평면과 만나는 점 (평평한 월드라 지형 충돌이 필요 없다)
//  · 스냅 = 바닥 모서리를 격자 줄에 맞춘다: 바닥 칸 수가 짝수면 가운데가 격자 줄, 홀수면 칸 가운데
//  · 겹치면 바닥 테두리가 빨개지지만 놓을 수는 있다 (경고만)
//  · 놓기 · 지우기 · 고정은 데이터 + 씬을 한 Undo 묶음으로 기록한다. 옮기기 · 돌리기는 오브젝트를 움직이고
//    WorldSceneSync가 데이터에 되쓴다 (기본 W/E 도구로 옮긴 것과 같은 길)
//
// 에디터 전용 도구라 고스트를 Object.Instantiate / DestroyImmediate로 직접 만들고 지운다 (오브젝트 풀 규칙은 게임 실행 중 대상).
[EditorTool("월드 배치")]
public partial class WorldPlaceTool : EditorTool
{
    public static MapPlaceableDef Brush { get; private set; }
    static float _yaw;

    GameObject _ghost;
    MapPlaceableDef _ghostDef;
    string _selectedId;
    bool _dragging;
    Vector2 _dragOffset;
    Rect _panelRect;
    GUIContent _icon;
    readonly Vector2[] _a = new Vector2[4], _b = new Vector2[4];

    public override GUIContent toolbarIcon => _icon ??= new GUIContent("월드", "월드 배치 (Kivotos)");

    // 팔레트가 부른다: 그릴 것을 정하고 도구를 켠다. null = 그리기 끄기(고르기 모드)
    public static void SetBrush(MapPlaceableDef def)
    {
        Brush = def;
        if (def != null)
        {
            Paint = null;
            ZoneMode = false;
            _yaw = Mathf.Round(_yaw / 90f) * 90f;
            ToolManager.SetActiveTool<WorldPlaceTool>();
        }
        SceneView.RepaintAll();
    }

    public override void OnWillBeDeactivated()
    {
        DestroyGhost();
        _dragging = false;
        EndStroke();
    }

    void OnDisable() => DestroyGhost();

    public override void OnToolGUI(EditorWindow window)
    {
        if (window is not SceneView view) return;
        WorldRoot root = FindAnyObjectByType<WorldRoot>();
        if (root == null || root.World == null)
        {
            DestroyGhost();
            DrawPanel(null, "열린 씬에 @World(WorldRoot)가 없다 — World_Edit 씬을 열 것");
            return;
        }

        Event e = Event.current;
        int control = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(control);

        WorldDef world = root.World;
        bool free = e.control;
        bool hasGround = TryGround(e.mousePosition, out Vector2 ground);
        Transform selected = _selectedId != null ? WorldSceneSync.Find(root, _selectedId) : null;
        if (selected == null) _selectedId = null;

        DrawPanel(root, null);   // 패널 버튼이 먼저 이벤트를 가져가게 그린다
        bool overPanel = _panelRect.Contains(e.mousePosition);

        if (ZoneMode)
        {
            DestroyGhost();
            ZoneModeGUI(root, e, control, hasGround && !overPanel, ground);
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
            return;
        }

        if (Paint != null)
        {
            DestroyGhost();
            HandlePaintKeys(e);
            PaintMode(root, e, control, hasGround && !overPanel, ground);
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
            return;
        }

        HandleKeys(root, e, selected, free);

        if (Brush != null) BrushMode(root, e, control, hasGround && !overPanel, ground, free);
        else
        {
            DestroyGhost();
            SelectMode(root, e, control, hasGround && !overPanel, ground, free, selected);
        }

        if (hasGround) DrawCursorGrid(world, ground);
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag) view.Repaint();
    }

    // ───────────────────────── 그리기 ─────────────────────────

    void BrushMode(WorldRoot root, Event e, int control, bool hasGround, Vector2 ground, bool free)
    {
        WorldDef world = root.World;
        if (!hasGround) { DestroyGhost(); return; }

        Vector2 pos = free ? ground : Snap(ground, Brush.Footprint, _yaw, world.CellSize);
        EnsureGhost(Brush);
        if (_ghost != null) _ghost.transform.SetPositionAndRotation(new Vector3(pos.x, 0f, pos.y), Quaternion.Euler(0f, _yaw, 0f));

        bool inWorld = world.Contains(world.ChunkOf(pos));
        bool overlap = OverlapsAny(root, pos, _yaw, Brush.Footprint, null);
        DrawFootprint(pos, _yaw, Brush.Footprint, !inWorld || overlap ? Color.red : new Color(0.3f, 0.6f, 1f));

        if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && GUIUtility.hotControl == 0 && HandleUtility.nearestControl == control)
        {
            if (inWorld) PlaceNew(root, pos);
            e.Use();
        }
    }

    void PlaceNew(WorldRoot root, Vector2 pos)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        WorldPlacement p = new WorldPlacement { Def = Brush, Position = pos, Yaw = Mathf.Repeat(_yaw, 360f), Source = WorldPlacementSource.Hand };
        if (!WorldChunkStore.Add(root.World, p, recordUndo: true)) return;
        WorldSceneSync.Place(root, root.World.ChunkOf(pos), p);
        if (p.Def is MapBlockDef) WorldSurfaceSync.RebuildAround(root, p.Covered);   // 블록 바닥 아래 땅 비우기
        Undo.SetCurrentGroupName($"배치: {Brush.name}");
        Undo.CollapseUndoOperations(group);
    }

    // ───────────────────────── 고르기 · 옮기기 ─────────────────────────

    void SelectMode(WorldRoot root, Event e, int control, bool hasGround, Vector2 ground, bool free, Transform selected)
    {
        WorldDef world = root.World;
        if (selected != null)
        {
            WorldPlacement p = WorldChunkStore.Find(world, _selectedId, out _);
            if (p != null)
            {
                bool overlap = OverlapsAny(root, p.Position, p.Yaw, p.Def.Footprint, p.Id);
                DrawFootprint(p.Position, p.Yaw, p.Def.Footprint, overlap ? Color.red : new Color(1f, 0.8f, 0.2f));
            }
        }

        switch (e.type)
        {
            case EventType.MouseDown when e.button == 0 && !e.alt && HandleUtility.nearestControl == control && hasGround:
            {
                GameObject picked = HandleUtility.PickGameObject(e.mousePosition, false);
                if (picked != null && WorldSceneSync.TryGetPlacement(picked.transform, out WorldRoot pickedRoot, out Transform placed, out string id) && pickedRoot == root)
                {
                    _selectedId = id;
                    _dragging = true;
                    _dragOffset = new Vector2(placed.position.x, placed.position.z) - ground;
                    Undo.RecordObject(placed, "배치 옮기기");
                    GUIUtility.hotControl = control;
                }
                else
                {
                    _selectedId = null;
                }
                e.Use();
                break;
            }
            case EventType.MouseDrag when _dragging && GUIUtility.hotControl == control && selected != null && hasGround:
            {
                WorldPlacement p = WorldChunkStore.Find(world, _selectedId, out _);
                if (p == null) break;
                Vector2 target = ground + _dragOffset;
                if (!free) target = Snap(target, p.Def.Footprint, selected.eulerAngles.y, world.CellSize);
                selected.position = new Vector3(target.x, 0f, target.y);
                e.Use();
                break;
            }
            case EventType.MouseUp when _dragging && GUIUtility.hotControl == control:
            {
                _dragging = false;
                GUIUtility.hotControl = 0;
                if (selected != null) WorldSceneSync.WriteBack(selected);   // 데이터에 되쓰기 (조각을 넘었으면 파일도 옮김)
                e.Use();
                break;
            }
        }
    }

    // ───────────────────────── 키 · 패널 버튼 ─────────────────────────

    void HandleKeys(WorldRoot root, Event e, Transform selected, bool free)
    {
        // 유니티 Delete 메뉴(Edit/Delete)는 명령 이벤트로 온다 → 고른 배치가 있으면 가로챈다
        if ((e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)
            && (e.commandName == "SoftDelete" || e.commandName == "Delete") && selected != null)
        {
            if (e.type == EventType.ExecuteCommand) DeleteSelected(root);
            e.Use();
            return;
        }
        if (e.type != EventType.KeyDown) return;

        switch (e.keyCode)
        {
            case KeyCode.LeftBracket: Rotate(root, selected, free ? -15f : -90f, free); e.Use(); break;
            case KeyCode.RightBracket: Rotate(root, selected, free ? 15f : 90f, free); e.Use(); break;
            case KeyCode.Backspace when selected != null: DeleteSelected(root); e.Use(); break;
            case KeyCode.K when selected != null: ToggleLock(root); e.Use(); break;
            case KeyCode.Escape:
                if (Brush != null) SetBrush(null);
                else _selectedId = null;
                e.Use();
                break;
        }
    }

    // 그리기 모드면 다음에 놓을 각도, 고르기 모드면 고른 배치를 돌린다. 스냅 중이면 90° 단위로 맞춘 뒤 돌린다.
    void Rotate(WorldRoot root, Transform selected, float delta, bool free)
    {
        if (Brush != null || selected == null)
        {
            _yaw = Mathf.Repeat((free ? _yaw : Mathf.Round(_yaw / 90f) * 90f) + delta, 360f);
            return;
        }
        WorldPlacement p = WorldChunkStore.Find(root.World, _selectedId, out _);
        if (p == null) return;
        float yaw = Mathf.Repeat((free ? p.Yaw : Mathf.Round(p.Yaw / 90f) * 90f) + delta, 360f);
        Vector2 pos = free ? p.Position : Snap(p.Position, p.Def.Footprint, yaw, root.World.CellSize);   // 돌리면 홀짝이 바뀔 수 있다
        Undo.RecordObject(selected, "배치 돌리기");
        selected.SetPositionAndRotation(new Vector3(pos.x, p.Height, pos.y), Quaternion.Euler(p.Tilt.x, yaw, p.Tilt.y));   // 높이 · 기울기는 유지
        WorldSceneSync.WriteBack(selected);
    }

    void DeleteSelected(WorldRoot root)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        WorldPlacement p = WorldChunkStore.Find(root.World, _selectedId, out _);
        WorldChunkStore.Remove(root.World, _selectedId, recordUndo: true);
        WorldSceneSync.Remove(root, _selectedId);
        if (p != null && p.Def is MapBlockDef) WorldSurfaceSync.RebuildAround(root, p.Covered);
        Undo.SetCurrentGroupName("배치 지우기");
        Undo.CollapseUndoOperations(group);
        _selectedId = null;
    }

    void ToggleLock(WorldRoot root)
    {
        WorldPlacement p = WorldChunkStore.Find(root.World, _selectedId, out WorldChunk chunk);
        if (p == null) return;
        Undo.RecordObject(chunk, p.Locked ? "고정 풀기" : "고정");
        p.Locked = !p.Locked;
        EditorUtility.SetDirty(chunk);
    }

    void DrawPanel(WorldRoot root, string message)
    {
        Handles.BeginGUI();
        _panelRect = new Rect(10, 10, 300, message != null ? 46 : ZoneMode ? 128 : Paint != null ? 104 : (_selectedId != null && Brush == null ? 128 : 104));
        GUILayout.BeginArea(_panelRect, EditorStyles.helpBox);
        if (message != null)
        {
            GUILayout.Label(message, EditorStyles.wordWrappedMiniLabel);
        }
        else if (ZoneMode)
        {
            DrawZonePanel(root);
        }
        else if (Paint != null)
        {
            DrawPaintPanel(root);
        }
        else
        {
            string mode = Brush != null ? $"그리기: {Brush.name}" : "고르기 (팔레트에서 고르면 그리기)";
            GUILayout.Label($"월드 배치 — {mode}", EditorStyles.boldLabel);
            GUILayout.Label($"각도 {_yaw:0}° · Ctrl = 스냅 끄기 · [ ] 돌리기 · Esc", EditorStyles.miniLabel);
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("↺ 90", EditorStyles.miniButton)) Rotate(root, WorldSceneSync.Find(root, _selectedId ?? ""), -90f, false);
                if (GUILayout.Button("↻ 90", EditorStyles.miniButton)) Rotate(root, WorldSceneSync.Find(root, _selectedId ?? ""), 90f, false);
                if (GUILayout.Button("팔레트", EditorStyles.miniButton)) WorldPaletteWindow.Open();
                GUI.enabled = Brush != null;
                if (GUILayout.Button("그리기 끄기", EditorStyles.miniButton)) SetBrush(null);
                GUI.enabled = true;
            }
            if (_selectedId != null && Brush == null)
            {
                WorldPlacement p = WorldChunkStore.Find(root.World, _selectedId, out WorldChunk chunk);
                if (p != null)
                {
                    GUILayout.Label($"{p.Def.name} · 조각 {chunk.Coord} · 걸침 {p.Covered.Count} · {(p.Locked ? "고정됨" : "고정 안 됨")}", EditorStyles.miniLabel);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(p.Locked ? "고정 풀기 (K)" : "고정 (K)", EditorStyles.miniButton)) ToggleLock(root);
                        if (GUILayout.Button("지우기 (Del)", EditorStyles.miniButton)) DeleteSelected(root);
                    }
                }
            }
        }
        GUILayout.EndArea();
        Handles.EndGUI();
    }

    // ───────────────────────── 계산 · 그리기 도우미 ─────────────────────────

    static bool TryGround(Vector2 mouse, out Vector2 ground)
    {
        Ray ray = HandleUtility.GUIPointToWorldRay(mouse);
        ground = default;
        if (ray.direction.y > -1e-4f) return false;   // 수평선 위를 보고 있음
        Vector3 hit = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
        ground = new Vector2(hit.x, hit.z);
        return true;
    }

    // 바닥 모서리를 격자 줄에 맞추는 스냅. 각도가 90° 단위가 아니면 감싸는 상자 기준으로 맞춘다.
    public static Vector2 Snap(Vector2 p, Vector2 footprint, float yaw, float cell)
    {
        Vector2 size = WorldPlacement.RotatedHalfExtents(yaw, footprint) * 2f;
        float Axis(float v, float length)
        {
            int cells = Mathf.Max(1, Mathf.CeilToInt(length / cell - 0.01f));
            return cells % 2 == 0 ? Mathf.Round(v / cell) * cell : (Mathf.Floor(v / cell) + 0.5f) * cell;
        }
        return new Vector2(Axis(p.x, size.x), Axis(p.y, size.y));
    }

    bool OverlapsAny(WorldRoot root, Vector2 pos, float yaw, Vector2 footprint, string ignoreId)
    {
        WorldPlacement.Corners(pos, yaw, footprint, _a);
        foreach ((WorldChunk _, WorldPlacement other) in WorldChunkStore.Visible(root.World, root.EditChunks()))
        {
            if (other.Id == ignoreId || other.Def == null) continue;
            WorldPlacement.Corners(other.Position, other.Yaw, other.Def.Footprint, _b);
            if (WorldPlacement.Overlaps(_a, _b)) return true;
        }
        return false;
    }

    void DrawFootprint(Vector2 pos, float yaw, Vector2 footprint, Color color)
    {
        if (Event.current.type != EventType.Repaint) return;
        WorldPlacement.Corners(pos, yaw, footprint, _a);
        Vector3[] verts = _a.Select(c => new Vector3(c.x, 0.05f, c.y)).ToArray();
        Handles.DrawSolidRectangleWithOutline(verts, new Color(color.r, color.g, color.b, 0.12f), color);
    }

    // 마우스 둘레 격자 (칸 2유닛, 조각 경계는 진하게)
    static void DrawCursorGrid(WorldDef world, Vector2 at)
    {
        if (Event.current.type != EventType.Repaint) return;
        const int half = 12;
        float cell = world.CellSize;
        Vector2Int c = new Vector2Int(Mathf.FloorToInt(at.x / cell), Mathf.FloorToInt(at.y / cell));
        int chunkCells = Mathf.RoundToInt(world.ChunkSize / cell);
        for (int i = -half; i <= half + 1; i++)
        {
            int gx = c.x + i, gz = c.y + i;
            Handles.color = new Color(1f, 1f, 1f, gx % chunkCells == 0 ? 0.6f : 0.15f);
            Handles.DrawLine(new Vector3(gx * cell, 0.02f, (c.y - half) * cell), new Vector3(gx * cell, 0.02f, (c.y + half + 1) * cell));
            Handles.color = new Color(1f, 1f, 1f, gz % chunkCells == 0 ? 0.6f : 0.15f);
            Handles.DrawLine(new Vector3((c.x - half) * cell, 0.02f, gz * cell), new Vector3((c.x + half + 1) * cell, 0.02f, gz * cell));
        }
    }

    void EnsureGhost(MapPlaceableDef def)
    {
        if (_ghost != null && _ghostDef == def) return;
        DestroyGhost();
        if (def.Prefab == null) return;
        _ghost = Instantiate(def.Prefab);
        _ghost.name = "(고스트)";
        foreach (Transform t in _ghost.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        foreach (Collider c in _ghost.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        _ghostDef = def;
    }

    void DestroyGhost()
    {
        if (_ghost != null) DestroyImmediate(_ghost);
        _ghost = null;
        _ghostDef = null;
    }
}
