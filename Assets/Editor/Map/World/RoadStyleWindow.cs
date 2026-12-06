using UnityEditor;
using UnityEngine;

// 도로 스타일 창 — 원본 스테이지 바닥 아틀라스에서 땅 · 차도 · 인도 · 경계 띠로 쓸 구역을 사각형으로 고른다.
// 메뉴: Kivotos/Map/도로 스타일
//
//  1. 스타일 에셋을 고르거나 [새로 만들기]
//  2. 재질 = 원본 스테이지 바닥이 쓰는 재질 (예: Backstreet/Materials/backstreet_none_01 — MapSoft · 아틀라스 2048)
//  3. 위 칸에서 종류(땅 · 차도 · 인도 · 경계 띠)를 고르고 텍스처 위를 끌어 사각형을 잡는다 (텍셀 단위로 맞춤)
//  4. 오른쪽 미리보기가 3×3 반복이라 이음새(끊김)를 바로 볼 수 있다
//  · 고칠 때마다 열린 월드 편집 씬 바닥을 다시 만든다. Undo 된다 (SerializedObject로 고침).
public class RoadStyleWindow : EditorWindow
{
    enum Slot { Ground, Road, Sidewalk, Edge }
    static readonly string[] SlotNames = { "땅", "차도", "인도", "경계 띠" };
    static readonly string[] SlotFields = { "_ground", "_road", "_sidewalk", "_edge" };
    static readonly Color[] SlotColors =
    {
        new Color(0.4f, 0.9f, 0.4f), new Color(0.3f, 0.6f, 1f), new Color(1f, 0.8f, 0.3f), new Color(1f, 0.35f, 0.75f),
    };
    const float PreviewCell = 56f;

    RoadStyleDef _style;
    Slot _slot = Slot.Road;
    float _zoom = 1f;
    Vector2 _scroll;
    bool _dragging;
    Vector2Int _dragStart, _dragNow;   // 텍셀 좌표 (왼쪽 위 기준)

    [MenuItem("Kivotos/Map/도로 스타일")]
    public static void OpenMenu() => Open(null);

    public static void Open(RoadStyleDef style)
    {
        RoadStyleWindow w = GetWindow<RoadStyleWindow>("도로 스타일");
        if (style != null) w._style = style;
        w.Show();
    }

    void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            _style = (RoadStyleDef)EditorGUILayout.ObjectField("스타일", _style, typeof(RoadStyleDef), false);
            if (GUILayout.Button("새로 만들기", GUILayout.Width(80))) Create();
        }
        if (_style == null)
        {
            EditorGUILayout.HelpBox("도로 스타일 에셋을 고르거나 새로 만든다. 만든 스타일은 팔레트 도로 탭에서 지역에 연결한다", MessageType.Info);
            return;
        }

        SerializedObject so = new SerializedObject(_style);
        so.Update();
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(so.FindProperty("_material"), new GUIContent("재질 (원본 바닥)"));
        EditorGUILayout.PropertyField(so.FindProperty("_insetTexels"), new GUIContent("테두리 여백 (텍셀)"));

        Material mat = _style.Material;
        Texture tex = mat != null ? mat.mainTexture : null;
        if (tex == null)
        {
            if (EditorGUI.EndChangeCheck()) Apply(so);
            EditorGUILayout.HelpBox("재질이 없거나 재질에 텍스처가 없다. 원본 스테이지 Terrain 아래 바닥 메시가 쓰는 재질을 넣을 것\n예) Assets/Map/BattleMap/_MX/Scenes/Battle/Backstreet/Materials/backstreet_none_01.mat", MessageType.Info);
            return;
        }

        // ── 종류 고르기 + 그 종류의 값 ──
        EditorGUILayout.Space(4);
        _slot = (Slot)GUILayout.Toolbar((int)_slot, SlotNames);
        SerializedProperty slot = so.FindProperty(SlotFields[(int)_slot]);
        SerializedProperty uv = slot.FindPropertyRelative("Uv");
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUILayout.PropertyField(slot.FindPropertyRelative("Cells"), new GUIContent(_slot == Slot.Edge ? "반복 길이 (칸)" : "그림 한 장 = 칸"));
                if (_slot == Slot.Edge)
                {
                    EditorGUILayout.PropertyField(slot.FindPropertyRelative("Width"), new GUIContent("띠 폭 (유닛)"));
                    EditorGUILayout.PropertyField(slot.FindPropertyRelative("Flip"), new GUIContent("안팎 뒤집기"));
                }
                RectInt px = ToPixels(uv.rectValue, tex);
                EditorGUILayout.LabelField("구역 (픽셀, 왼쪽 위 기준)", uv.rectValue.width > 0f ? $"x {px.x} · y {px.y} · {px.width}×{px.height}" : "없음 — 아래 텍스처에서 끌어서 고른다");
                if (GUILayout.Button("구역 비우기", EditorStyles.miniButton)) uv.rectValue = Rect.zero;
                EditorGUILayout.Space(2);
                _zoom = EditorGUILayout.Slider("확대", _zoom, 0.25f, 4f);
            }
            DrawPreview(tex, uv.rectValue, _slot == Slot.Edge);
        }
        if (EditorGUI.EndChangeCheck()) Apply(so);

        // ── 아틀라스 ──
        float baseWidth = Mathf.Max(64f, position.width - 24f);
        Vector2 size = new Vector2(baseWidth, baseWidth * tex.height / tex.width) * _zoom;
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        Rect texRect = GUILayoutUtility.GetRect(size.x, size.y, GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));
        GUI.DrawTexture(texRect, tex, ScaleMode.StretchToFill, false);
        for (int i = 0; i < SlotFields.Length; i++)
        {
            Rect r = so.FindProperty(SlotFields[i]).FindPropertyRelative("Uv").rectValue;
            if (r.width <= 0f) continue;
            Rect g = ToGui(r, texRect);
            Outline(g, SlotColors[i], i == (int)_slot ? 3f : 1.5f);
            GUI.Label(new Rect(g.x + 2f, g.y + 1f, 80f, 16f), SlotNames[i], EditorStyles.whiteMiniLabel);
        }
        HandleDrag(so, uv, texRect, tex);
        EditorGUILayout.EndScrollView();
    }

    // 텍스처 위를 끌면 지금 종류의 구역이 된다
    void HandleDrag(SerializedObject so, SerializedProperty uv, Rect texRect, Texture tex)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Event e = Event.current;
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown when e.button == 0 && texRect.Contains(e.mousePosition):
                _dragging = true;
                _dragStart = _dragNow = ToTexel(e.mousePosition, texRect, tex);
                GUIUtility.hotControl = id;
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                _dragNow = ToTexel(e.mousePosition, texRect, tex);
                e.Use();
                Repaint();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                _dragging = false;
                RectInt px = DragPixels();
                if (px.width >= 1 && px.height >= 1)
                {
                    uv.rectValue = new Rect(px.x / (float)tex.width, 1f - px.yMax / (float)tex.height,
                                            px.width / (float)tex.width, px.height / (float)tex.height);
                    Apply(so);
                }
                e.Use();
                break;
            case EventType.Repaint when _dragging:
                RectInt d = DragPixels();
                Rect g = new Rect(texRect.x + d.x * texRect.width / tex.width, texRect.y + d.y * texRect.height / tex.height,
                                  d.width * texRect.width / tex.width, d.height * texRect.height / tex.height);
                Outline(g, Color.white, 2f);
                GUI.Label(new Rect(g.x, g.yMax + 1f, 120f, 16f), $"{d.width}×{d.height}", EditorStyles.whiteMiniLabel);
                break;
        }
    }

    RectInt DragPixels()
    {
        Vector2Int min = Vector2Int.Min(_dragStart, _dragNow), max = Vector2Int.Max(_dragStart, _dragNow);
        return new RectInt(min.x, min.y, max.x - min.x, max.y - min.y);
    }

    // 고른 구역을 3×3으로 이어 붙여 보여 준다. 경계 띠는 긴 쪽으로 3번.
    static void DrawPreview(Texture tex, Rect uv, bool edge)
    {
        Rect area = GUILayoutUtility.GetRect(PreviewCell * 3f, PreviewCell * 3f, GUILayout.Width(PreviewCell * 3f));
        EditorGUI.DrawRect(area, new Color(0.15f, 0.15f, 0.15f));
        if (uv.width <= 0f) { GUI.Label(area, "미리보기", EditorStyles.centeredGreyMiniLabel); return; }
        if (!edge)
        {
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                GUI.DrawTextureWithTexCoords(new Rect(area.x + x * PreviewCell, area.y + y * PreviewCell, PreviewCell, PreviewCell), tex, uv, false);
            return;
        }
        bool alongU = uv.width * tex.width >= uv.height * tex.height;
        float ratio = alongU ? uv.height * tex.height / (uv.width * tex.width) : uv.width * tex.width / (uv.height * tex.height);
        float thick = Mathf.Clamp(PreviewCell * ratio, 4f, PreviewCell);
        for (int i = 0; i < 3; i++)
        {
            Rect r = alongU ? new Rect(area.x + i * PreviewCell, area.center.y - thick * 0.5f, PreviewCell, thick)
                            : new Rect(area.center.x - thick * 0.5f, area.y + i * PreviewCell, thick, PreviewCell);
            GUI.DrawTextureWithTexCoords(r, tex, uv, false);
        }
    }

    void Apply(SerializedObject so)
    {
        so.ApplyModifiedProperties();
        WorldSurfaceSync.RebuildOpenScenes();
        SceneView.RepaintAll();
    }

    void Create()
    {
        string path = EditorUtility.SaveFilePanelInProject("도로 스타일 만들기", "RoadStyle_", "asset", "새 도로 스타일 이름", "Assets/Map/World/Kivotos");
        if (string.IsNullOrEmpty(path)) return;
        RoadStyleDef style = CreateInstance<RoadStyleDef>();
        AssetDatabase.CreateAsset(style, path);
        AssetDatabase.SaveAssets();
        _style = style;
    }

    // ── 좌표 변환 ── UV(0~1, 왼쪽 아래) ↔ 픽셀(왼쪽 위) ↔ 창 좌표

    static RectInt ToPixels(Rect uv, Texture tex) =>
        new RectInt(Mathf.RoundToInt(uv.x * tex.width), Mathf.RoundToInt((1f - uv.yMax) * tex.height),
                    Mathf.RoundToInt(uv.width * tex.width), Mathf.RoundToInt(uv.height * tex.height));

    static Rect ToGui(Rect uv, Rect texRect) =>
        new Rect(texRect.x + uv.x * texRect.width, texRect.y + (1f - uv.yMax) * texRect.height, uv.width * texRect.width, uv.height * texRect.height);

    static Vector2Int ToTexel(Vector2 mouse, Rect texRect, Texture tex)
    {
        float u = Mathf.Clamp01((mouse.x - texRect.x) / texRect.width), v = Mathf.Clamp01((mouse.y - texRect.y) / texRect.height);
        return new Vector2Int(Mathf.RoundToInt(u * tex.width), Mathf.RoundToInt(v * tex.height));
    }

    static void Outline(Rect r, Color c, float t)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}
