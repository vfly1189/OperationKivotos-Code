using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 월드 팔레트 — 지역 테마 카탈로그의 건물 · 소품 · 블록을 썸네일로 보여 준다. 고르면 배치 도구가 그리기 모드로 켜진다.
// 도로 탭: 지역 도로 스타일을 정하고 차도 · 인도 · 지우개를 고르면 칸 칠하기 모드가 된다.
// 메뉴: Kivotos/Map/월드 팔레트 (도킹 가능한 창)
public class WorldPaletteWindow : EditorWindow
{
    enum Tab { Building, Prop, Block, Road, Zone }
    static readonly string[] TabNames = { "건물", "소품", "블록", "도로", "구역" };

    const float Cell = 84f;
    Tab _tab;
    int _region = -1;                 // 보는 지역 (-1 = 편집 중인 첫 지역)
    MapPartCatalog _catalogOverride;  // 지역에 카탈로그가 없을 때 직접 고르기
    string _themeFilter;              // null = 지역 카탈로그 전부
    Vector2 _scroll;

    [MenuItem("Kivotos/Map/월드 팔레트")]
    public static void Open() => GetWindow<WorldPaletteWindow>("월드 팔레트");

    void OnGUI()
    {
        WorldRoot root = FindAnyObjectByType<WorldRoot>();
        WorldDef world = root != null ? root.World : null;
        if (world == null)
        {
            EditorGUILayout.HelpBox("열린 씬에 @World(WorldRoot)가 없다 — World_Edit 씬을 열 것", MessageType.Info);
            return;
        }

        // ── 지역 · 카탈로그 ──
        string[] names = world.Regions.Select((r, i) => $"{i}. {r.Name}").ToArray();
        int current = _region >= 0 ? _region : (root.EditRegions.Count > 0 ? root.EditRegions[0] : 0);
        current = Mathf.Clamp(current, 0, Mathf.Max(0, names.Length - 1));
        int picked = EditorGUILayout.Popup("지역", current, names);
        if (picked != current) _region = picked;

        _tab = (Tab)GUILayout.Toolbar((int)_tab, TabNames);
        if (_tab == Tab.Road)
        {
            if (world.Regions.Count > 0) DrawRoadTab(root, world, world.Regions[current]);
            return;
        }
        if (_tab == Tab.Zone)
        {
            if (world.Regions.Count > 0) DrawZoneTab(root, world, world.Regions[current]);
            return;
        }

        List<MapPartCatalog> catalogs = world.Regions.Count > 0
            ? world.Regions[current].Catalogs.Where(c => c != null).ToList() : new List<MapPartCatalog>();
        _catalogOverride = (MapPartCatalog)EditorGUILayout.ObjectField("다른 카탈로그", _catalogOverride, typeof(MapPartCatalog), false);
        if (_catalogOverride != null) catalogs = new List<MapPartCatalog> { _catalogOverride };
        if (catalogs.Count == 0)
        {
            EditorGUILayout.HelpBox("이 지역에 카탈로그가 없다 (테마 추출 전). 위 '다른 카탈로그'로 고를 수 있다", MessageType.Info);
            return;
        }

        // ── 테마 거르기 (지역에 카탈로그가 여러 개일 때) ──
        if (catalogs.Count > 1)
        {
            string[] themes = new[] { "전부" }.Concat(catalogs.Select(c => c.Theme)).ToArray();
            int index = Mathf.Max(0, System.Array.IndexOf(themes, _themeFilter));
            index = GUILayout.Toolbar(index, themes, EditorStyles.miniButton);
            _themeFilter = index == 0 ? null : themes[index];
            if (_themeFilter != null) catalogs = catalogs.Where(c => c.Theme == _themeFilter).ToList();
        }

        List<MapPlaceableDef> items = catalogs.SelectMany(c => Items(c, _tab)).ToList();

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label($"{string.Join(" + ", catalogs.Select(c => c.Theme))} · {items.Count}개", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            GUI.enabled = WorldPlaceTool.Brush != null;
            if (GUILayout.Button("그리기 끄기", EditorStyles.miniButton)) WorldPlaceTool.SetBrush(null);
            GUI.enabled = true;
        }

        // ── 썸네일 격자 ──
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        int columns = Mathf.Max(1, Mathf.FloorToInt((position.width - 20f) / Cell));
        for (int i = 0; i < items.Count; i += columns)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int j = i; j < Mathf.Min(i + columns, items.Count); j++) DrawItem(items[j]);
                GUILayout.FlexibleSpace();
            }
        }
        EditorGUILayout.EndScrollView();

        if (AssetPreview.IsLoadingAssetPreviews()) Repaint();   // 썸네일은 비동기로 만들어진다
    }

    // ── 도로 탭 ──
    void DrawRoadTab(WorldRoot root, WorldDef world, WorldRegion region)
    {
        EditorGUI.BeginChangeCheck();
        RoadStyleDef style = (RoadStyleDef)EditorGUILayout.ObjectField("도로 스타일", region.Road, typeof(RoadStyleDef), false);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(world, "지역 도로 스타일");
            region.Road = style;
            EditorUtility.SetDirty(world);
            WorldSurfaceSync.RebuildAll(root);
        }
        if (GUILayout.Button("도로 스타일 창 (아틀라스 구역 고르기)", EditorStyles.miniButton)) RoadStyleWindow.Open(region.Road);

        RoadStyleDef shown = region.Road != null ? region.Road : world.DefaultRoad;
        if (region.Road == null)
        {
            EditorGUILayout.HelpBox(shown != null ? $"이 지역 스타일이 없어서 월드 기본({shown.name})을 쓴다" : "이 지역 도로 스타일이 없다. 칠한 칸은 저장되지만 보이지 않는다", MessageType.Info);
        }

        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (WorldSurface s in new[] { WorldSurface.Road, WorldSurface.Sidewalk, WorldSurface.Ground })
            {
                Rect r = GUILayoutUtility.GetRect(Cell - 4f, Cell + 14f, GUILayout.Width(Cell - 4f));
                Rect image = new Rect(r.x, r.y, r.width, r.width);
                bool selected = WorldPlaceTool.Paint == s;
                if (GUI.Button(image, GUIContent.none)) WorldPlaceTool.SetPaint(selected ? null : s);
                DrawSwatch(image, shown, s);
                if (selected) EditorGUI.DrawRect(new Rect(image.x, image.yMax - 3f, image.width, 3f), new Color(0.84f, 0.2f, 0.42f));
                GUI.Label(new Rect(r.x, image.yMax, r.width, 14f), WorldPlaceTool.SurfaceLabel(s), EditorStyles.centeredGreyMiniLabel);
            }
            GUILayout.FlexibleSpace();
        }

        EditorGUILayout.Space(4);
        int size = EditorGUILayout.IntSlider("붓 크기 (칸)", WorldPlaceTool.PaintSize, 1, WorldPlaceTool.MaxPaintSize);
        if (size != WorldPlaceTool.PaintSize) WorldPlaceTool.SetPaintSize(size);
        GUI.enabled = WorldPlaceTool.Paint != null;
        if (GUILayout.Button("칠하기 끄기")) WorldPlaceTool.SetPaint(null);
        GUI.enabled = true;
        EditorGUILayout.HelpBox("끌기 = 칠하기 · Shift + 끌기 = 지우기 · [ ] = 붓 크기 · Esc = 끄기\n칸 = 2유닛. 종류가 바뀌는 변에는 경계 띠가 저절로 깔린다", MessageType.None);
    }

    // ── 구역 탭: 구역 모드 켜기 + 이 지역 구역 목록 (누르면 고르고 화면을 옮긴다) ──
    void DrawZoneTab(WorldRoot root, WorldDef world, WorldRegion region)
    {
        bool on = GUILayout.Toggle(WorldPlaceTool.ZoneMode, "사냥 구역 그리기", "Button", GUILayout.Height(26));
        if (on != WorldPlaceTool.ZoneMode) WorldPlaceTool.SetZoneMode(on);
        EditorGUILayout.HelpBox("빈 땅을 끌어 만든다. 만들면 구역 안 브러시 건물은 비워지고, 차도·인도 · 손 배치 건물은 빨간 테두리로 경고만 한다.\n몬스터 목록 · 마리 수는 6단계에서 정한다", MessageType.None);

        float cell = world.CellSize;
        var zones = WorldChunkStore.All(world).Values
            .SelectMany(c => c.Zones)
            .Where(z => region.Chunks.Contains(world.ChunkOfCell(z.CenterCell)))
            .OrderBy(z => z.Name).ToList();
        EditorGUILayout.LabelField($"{region.Name} 구역 {zones.Count}개", EditorStyles.boldLabel);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (WorldZone z in zones)
        {
            Rect r = z.WorldRect(cell);
            WorldZoneEdit.Problems p = WorldZoneEdit.Check(world, z);
            string warn = p.Any ? $" · ⚠ 도로 {p.SurfaceCells}칸 · 손 배치 {p.HandPlaced}" : "";
            bool selected = WorldZoneEdit.SelectedId == z.Id;
            if (GUILayout.Toggle(selected, $"{z.Name} · {r.width:0}×{r.height:0}{warn}", EditorStyles.miniButton) && !selected)
            {
                WorldZoneEdit.SelectedId = z.Id;
                WorldPlaceTool.SetZoneMode(true);
                SceneView view = SceneView.lastActiveSceneView;
                if (view != null) view.Frame(new Bounds(new Vector3(r.center.x, 0f, r.center.y), new Vector3(r.width, 10f, r.height) * 1.5f), false);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    // 견본: 아틀라스에서 고른 구역을 그대로 보여 준다 (지우개 = 땅 그림)
    static void DrawSwatch(Rect rect, RoadStyleDef style, WorldSurface s)
    {
        Rect inner = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
        Texture tex = style != null && style.Material != null ? style.Material.mainTexture : null;
        RoadTile tile = style != null ? style.Tile(s) : default;
        if (tex != null && tile.IsSet) GUI.DrawTextureWithTexCoords(inner, tex, tile.Uv);
        else GUI.Label(inner, "구역 없음", EditorStyles.centeredGreyMiniLabel);
    }

    static List<MapPlaceableDef> Items(MapPartCatalog catalog, Tab tab)
    {
        if (tab == Tab.Block) return catalog.Blocks.Where(b => b != null).Cast<MapPlaceableDef>().ToList();
        return catalog.Parts
            .Where(p => p != null && (tab == Tab.Building) == (p.Category == MapPartCategory.Building))
            .Cast<MapPlaceableDef>().ToList();
    }

    void DrawItem(MapPlaceableDef def)
    {
        Rect r = GUILayoutUtility.GetRect(Cell - 4f, Cell + 14f, GUILayout.Width(Cell - 4f));
        Rect image = new Rect(r.x, r.y, r.width, r.width);
        bool selected = WorldPlaceTool.Brush == def;

        Texture2D preview = def.Prefab != null ? AssetPreview.GetAssetPreview(def.Prefab) : null;
        GUIContent content = preview != null ? new GUIContent(preview, def.name) : new GUIContent("…", def.name);
        if (GUI.Button(image, content)) WorldPlaceTool.SetBrush(selected ? null : def);
        if (selected) EditorGUI.DrawRect(new Rect(image.x, image.yMax - 3f, image.width, 3f), new Color(0.84f, 0.2f, 0.42f));

        Vector2 fp = def.Footprint;
        GUI.Label(new Rect(r.x, image.yMax, r.width, 14f), $"{Short(def.name)} {fp.x:0}×{fp.y:0}", EditorStyles.centeredGreyMiniLabel);
    }

    // sb_city_05_building_03 → building_03 (뒤 두 토막)
    static string Short(string name)
    {
        string[] parts = name.Split('_');
        return parts.Length > 2 ? $"{parts[^2]}_{parts[^1]}" : name;
    }

    void OnSelectionChange() => Repaint();
    void OnFocus() => Repaint();
}
