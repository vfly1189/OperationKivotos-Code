using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

// 월드 배치 도구 — 칸 칠하기 (2단계 도로 브러시).
//
//  · 팔레트 도로 탭에서 차도 · 인도 · 지우개(땅) 중 하나를 고르면 이 모드가 된다
//  · 끌기 = 칠하기 · Shift + 끌기 = 지우기(땅으로) · [ ] = 붓 크기 1~5칸 · Esc = 칠하기 끄기
//  · 한 번 끌기 = Undo 한 번. 조각 파일의 칸 배열을 Undo에 기록하고, 바뀐 조각의 바닥 메시만 다시 만든다
//  · 빠르게 끌어서 칸을 건너뛰면 지난 칸에서 지금 칸까지 직선으로 메운다
//  · 편집 범위(고른 지역 + 테두리) 밖 조각은 칠하지 않는다 (씬에 안 보이는 곳을 고치지 않게)
public partial class WorldPlaceTool
{
    public const int MaxPaintSize = 5;

    public static WorldSurface? Paint { get; private set; }
    public static int PaintSize { get; private set; } = 1;

    bool _painting;
    int _paintGroup;
    Vector2Int _lastCell;

    // 팔레트가 부른다: 칠할 종류를 정하고 도구를 켠다. null = 칠하기 끄기
    public static void SetPaint(WorldSurface? surface)
    {
        Paint = surface;
        if (surface != null)
        {
            Brush = null;
            ZoneMode = false;
            ToolManager.SetActiveTool<WorldPlaceTool>();
        }
        SceneView.RepaintAll();
    }

    public static void SetPaintSize(int size)
    {
        PaintSize = Mathf.Clamp(size, 1, MaxPaintSize);
        SceneView.RepaintAll();
    }

    public static string SurfaceLabel(WorldSurface s) => s switch
    {
        WorldSurface.Road => "차도",
        WorldSurface.Sidewalk => "인도",
        _ => "지우개",
    };

    void PaintMode(WorldRoot root, Event e, int control, bool hasGround, Vector2 ground)
    {
        // 놓기는 땅 밖(수평선 위)에서 손을 떼도 받아야 한다
        if (e.type == EventType.MouseUp && _painting && GUIUtility.hotControl == control)
        {
            EndStroke();
            e.Use();
            return;
        }
        if (!hasGround) return;

        WorldDef world = root.World;
        Vector2Int start = BrushStart(world, ground);
        WorldSurface value = e.shift ? WorldSurface.Ground : Paint.Value;
        DrawBrush(world, start, value);
        DrawCursorGrid(world, ground);

        switch (e.type)
        {
            case EventType.MouseDown when e.button == 0 && !e.alt && HandleUtility.nearestControl == control:
                Undo.IncrementCurrentGroup();
                _paintGroup = Undo.GetCurrentGroup();
                _painting = true;
                _lastCell = start;
                GUIUtility.hotControl = control;
                PaintLine(root, start, start, value);
                e.Use();
                break;
            case EventType.MouseDrag when _painting && GUIUtility.hotControl == control:
                if (start != _lastCell)
                {
                    PaintLine(root, _lastCell, start, value);
                    _lastCell = start;
                }
                e.Use();
                break;
        }
    }

    void EndStroke()
    {
        if (!_painting) return;
        _painting = false;
        GUIUtility.hotControl = 0;
        Undo.SetCurrentGroupName("도로 칠하기");
        Undo.CollapseUndoOperations(_paintGroup);
    }

    // 붓 왼쪽 아래 칸 — 붓 가운데가 마우스에 오게
    static Vector2Int BrushStart(WorldDef world, Vector2 ground)
    {
        float half = (PaintSize - 1) * 0.5f;
        return new Vector2Int(Mathf.FloorToInt(ground.x / world.CellSize - half), Mathf.FloorToInt(ground.y / world.CellSize - half));
    }

    // from → to 사이를 한 칸씩 짚으며 붓을 찍는다. 바뀐 조각(+ 경계 근처면 옆 조각)만 메시를 다시 만든다.
    void PaintLine(WorldRoot root, Vector2Int from, Vector2Int to, WorldSurface value)
    {
        WorldDef world = root.World;
        HashSet<Vector2Int> edit = root.EditChunks();
        HashSet<WorldChunk> recorded = new HashSet<WorldChunk>();
        HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();

        int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : i / (float)steps;
            Vector2Int at = new Vector2Int(Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t)), Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t)));
            for (int dz = 0; dz < PaintSize; dz++)
            for (int dx = 0; dx < PaintSize; dx++)
            {
                Stamp(world, edit, new Vector2Int(at.x + dx, at.y + dz), value, recorded, dirty);
            }
        }
        if (dirty.Count > 0) WorldSurfaceSync.RebuildChunks(root, dirty);
    }

    static void Stamp(WorldDef world, HashSet<Vector2Int> edit, Vector2Int cell, WorldSurface value,
                      HashSet<WorldChunk> recorded, HashSet<Vector2Int> dirty)
    {
        Vector2Int c = world.ChunkOfCell(cell);
        if (!edit.Contains(c)) return;
        WorldChunk chunk = WorldChunkStore.Get(world, c, create: value != WorldSurface.Ground);   // 지우기는 파일을 만들지 않는다
        if (chunk == null) return;

        int n = world.ChunkCells;
        int x = cell.x - c.x * n, z = cell.y - c.y * n;
        if (chunk.GetSurface(x, z) == value) return;
        if (recorded.Add(chunk)) Undo.RecordObject(chunk, "도로 칠하기");
        chunk.SetSurface(x, z, value);
        EditorUtility.SetDirty(chunk);

        // 이 칸을 읽는 조각들: 자기 조각 + 경계에서 Margin칸 안이면 그쪽 옆 조각 (경계 띠 · 결 방향이 바뀔 수 있음)
        int m = WorldSurfaceMesh.Margin;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            bool nearX = dx == 0 || (dx < 0 ? x < m : x >= n - m);
            bool nearZ = dz == 0 || (dz < 0 ? z < m : z >= n - m);
            if (nearX && nearZ) dirty.Add(new Vector2Int(c.x + dx, c.y + dz));
        }
    }

    void HandlePaintKeys(Event e)
    {
        if (e.type != EventType.KeyDown) return;
        switch (e.keyCode)
        {
            case KeyCode.LeftBracket: SetPaintSize(PaintSize - 1); e.Use(); break;
            case KeyCode.RightBracket: SetPaintSize(PaintSize + 1); e.Use(); break;
            case KeyCode.Escape: EndStroke(); SetPaint(null); e.Use(); break;
        }
    }

    void DrawPaintPanel(WorldRoot root)
    {
        GUILayout.Label($"월드 배치 — 칠하기: {SurfaceLabel(Paint.Value)} · {PaintSize}칸", EditorStyles.boldLabel);
        GUILayout.Label("끌기 = 칠하기 · Shift = 지우기 · [ ] 붓 크기 · Esc", EditorStyles.miniLabel);
        using (new GUILayout.HorizontalScope())
        {
            foreach (WorldSurface s in new[] { WorldSurface.Road, WorldSurface.Sidewalk, WorldSurface.Ground })
            {
                bool on = Paint == s;
                if (GUILayout.Toggle(on, SurfaceLabel(s), EditorStyles.miniButton) && !on) SetPaint(s);
            }
            if (GUILayout.Button("−", EditorStyles.miniButton, GUILayout.Width(22))) SetPaintSize(PaintSize - 1);
            if (GUILayout.Button("+", EditorStyles.miniButton, GUILayout.Width(22))) SetPaintSize(PaintSize + 1);
        }
        using (new GUILayout.HorizontalScope())
        {
            if (GUILayout.Button("팔레트", EditorStyles.miniButton)) WorldPaletteWindow.Open();
            if (GUILayout.Button("칠하기 끄기", EditorStyles.miniButton)) SetPaint(null);
        }
    }

    static void DrawBrush(WorldDef world, Vector2Int start, WorldSurface value)
    {
        if (Event.current.type != EventType.Repaint) return;
        float cell = world.CellSize, size = PaintSize * cell;
        float x = start.x * cell, z = start.y * cell;
        Color color = value switch
        {
            WorldSurface.Road => new Color(0.3f, 0.6f, 1f),
            WorldSurface.Sidewalk => new Color(1f, 0.8f, 0.3f),
            _ => new Color(1f, 0.3f, 0.3f),
        };
        Vector3[] verts =
        {
            new Vector3(x, 0.06f, z), new Vector3(x + size, 0.06f, z),
            new Vector3(x + size, 0.06f, z + size), new Vector3(x, 0.06f, z + size),
        };
        Handles.DrawSolidRectangleWithOutline(verts, new Color(color.r, color.g, color.b, 0.18f), color);
    }
}
