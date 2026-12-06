using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Entry = MapPartScanner.Entry;

// 부품 추출기 — 블루 아카이브 스테이지 프리팹을 훑어서 "메시 + 머티리얼 한 조합 = 부품 하나"로 묶고,
// 고른 것만 Assets/Map/Field/Parts/<테마>/ 로 복사해 부품 프리팹 + MapPartDef + 카탈로그를 만든다.
//
// 흐름: 스테이지 넣기 → [스캔] → 목록에서 체크 → [추출]
//  · 스캔   = 읽기만 한다 (에셋 변화 없음)
//  · 추출   = 복사 · 프리팹 저장 (Parts 폴더에만 쓴다, 원본은 건드리지 않음)
public class MapPartExtractorWindow : EditorWindow
{
    // 스캔 · 추출 로직은 MapPartScanner (CLI에서도 같이 쓰려고 분리)
    [SerializeField] List<GameObject> _stages = new List<GameObject>();
    [SerializeField] string _theme = "Backstreet";
    [SerializeField] MapPartScanner.CameraLook _cameraLook = MapPartScanner.CameraLook.Auto;
    [SerializeField] int _tab;   // 0 = 부품, 1 = 블록

    List<Entry> _entries = new List<Entry>();
    readonly List<MapBlockBuilder.Report> _blockReports = new List<MapBlockBuilder.Report>();
    readonly List<string> _stageReport = new List<string>();
    readonly bool[] _showCategory = { true, true, true, true, true, true };
    Vector2 _scroll;
    SerializedObject _so;

    [MenuItem("Kivotos/Map/부품 추출기")]
    static void Open() => GetWindow<MapPartExtractorWindow>("부품 추출기");

    void OnEnable() => _so = new SerializedObject(this);

    // ───────────────────────── 화면 ─────────────────────────

    void OnGUI()
    {
        _so.Update();
        EditorGUILayout.PropertyField(_so.FindProperty(nameof(_stages)), new GUIContent("스테이지 프리팹"), true);
        _so.ApplyModifiedProperties();

        _theme = EditorGUILayout.TextField("테마 (폴더 이름)", _theme);

        _tab = GUILayout.Toolbar(_tab, new[] { "부품 (건물 · 소품 낱개)", "블록 (스테이지 통째)" });
        if (_tab == 1)
        {
            DrawBlockTab();
            return;
        }

        _cameraLook = (MapPartScanner.CameraLook)EditorGUILayout.EnumPopup(
            new GUIContent("원작 카메라가 보는 쪽", "Auto = 건물이 몰린 쪽을 보고 있었다고 가정"), _cameraLook);

        if (GUILayout.Button("스캔", GUILayout.Height(26))) Scan();

        foreach (string line in _stageReport) EditorGUILayout.LabelField(line, EditorStyles.miniLabel);
        if (_entries.Count == 0) return;

        DrawFilterBar();
        DrawList();

        int count = _entries.Count(e => e.Selected);
        GUI.enabled = count > 0;
        if (GUILayout.Button($"추출 ({count}개) → {MapPartBuilder.ThemeDir(_theme)}", GUILayout.Height(30))) Extract();
        GUI.enabled = true;
    }

    // ───────────────────────── 블록 탭 ─────────────────────────

    void DrawBlockTab()
    {
        EditorGUILayout.HelpBox(
            "스테이지마다 블록 하나: 바닥 가운데 원점 · 긴 축 Z · 라이트 · 빈 Animator · 깨진 메시/애니 제거 · Collision → 충돌체 · " +
            $"바닥+{MapBlockBuilder.DefaultMargin}유닛 밖 배경 자르기 → {MapPartBuilder.ThemeDir(_theme)}/Blocks/\n" +
            "이미 추출한 블록은 덮어쓴다 (손으로 조절한 자르기 상자 · 옆변 출입구는 유지, Z 양 끝 출입구는 다시 잰다).",
            MessageType.None);

        int count = _stages.Count(s => s != null);
        GUI.enabled = count > 0;
        if (GUILayout.Button($"블록 추출 ({count}개)", GUILayout.Height(30))) ExtractBlocks();
        GUI.enabled = true;

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (MapBlockBuilder.Report r in _blockReports)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (r.Error != null)
                {
                    EditorGUILayout.LabelField($"{r.Name} — 실패: {r.Error}", EditorStyles.boldLabel);
                    continue;
                }
                EditorGUILayout.LabelField($"{r.Name} — {r.Cells.x}×{r.Cells.y}칸", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    $"지운 배경 {r.RemovedObjects} · 라이트 {r.RemovedLights} · 빈 Animator {r.RemovedAnimators} · 깨진 스크립트 {r.RemovedMissingScripts} · " +
                    $"깨진 메시 {r.RemovedBrokenMeshes} · 빈 애니 {r.RemovedBrokenAnimations} · " +
                    $"충돌체 추가 {r.AddedColliders} · 복사 {r.Copied} · 재사용 {r.Reused}");
                EditorGUILayout.LabelField(r.Alignment, EditorStyles.wordWrappedMiniLabel);
                if (r.Leftover.Count > 0)
                {
                    EditorGUILayout.HelpBox($"원본 참조가 {r.Leftover.Count}개 남음:\n" + string.Join("\n", r.Leftover), MessageType.Warning);
                }
                if (r.Def != null && GUILayout.Button("블록 정보 보기", EditorStyles.miniButton)) Selection.activeObject = r.Def;
            }
        }
        EditorGUILayout.EndScrollView();
    }

    void ExtractBlocks()
    {
        _blockReports.Clear();
        List<GameObject> stages = _stages.Where(s => s != null).ToList();
        try
        {
            for (int i = 0; i < stages.Count; i++)
            {
                EditorUtility.DisplayProgressBar("블록 추출", stages[i].name, (float)i / stages.Count);
                _blockReports.Add(MapBlockBuilder.Extract(stages[i], _theme));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        GameLog.Log($"[부품 추출기] 블록 {_blockReports.Count(r => r.Error == null)}개 추출 → {MapPartBuilder.ThemeDir(_theme)}/Blocks");
    }

    void DrawFilterBar()
    {
        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            for (int c = 0; c < _showCategory.Length; c++)
            {
                MapPartCategory cat = (MapPartCategory)c;
                int n = _entries.Count(e => e.Category == cat);
                _showCategory[c] = GUILayout.Toggle(_showCategory[c], $"{cat} {n}", EditorStyles.miniButton);
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("보이는 것 전부 체크", EditorStyles.miniButtonLeft)) SetVisible(true);
            if (GUILayout.Button("보이는 것 전부 해제", EditorStyles.miniButtonRight)) SetVisible(false);
        }
    }

    void SetVisible(bool on)
    {
        foreach (Entry e in _entries.Where(IsVisible)) e.Selected = on;
    }

    bool IsVisible(Entry e) => _showCategory[(int)e.Category];

    void DrawList()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (Entry e in _entries.Where(IsVisible))
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                e.Selected = EditorGUILayout.Toggle(e.Selected, GUILayout.Width(16));

                // 썸네일은 비동기로 만들어진다 → 아직이면 빈칸, 다 되면 Repaint로 채워진다.
                Texture2D thumb = AssetPreview.GetAssetPreview(e.Mesh);
                Rect r = GUILayoutUtility.GetRect(48, 48, GUILayout.Width(48));
                if (thumb != null) GUI.DrawTexture(r, thumb, ScaleMode.ScaleToFit);

                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(e.Name, EditorStyles.boldLabel);
                    e.Category = (MapPartCategory)EditorGUILayout.EnumPopup(e.Category, GUILayout.Width(120));
                }
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(150)))
                {
                    EditorGUILayout.LabelField($"원작 {e.Count}회 · 머티리얼 {e.Materials.Length}");

                    // 다수결이 과반이 안 되면 정면 추정을 믿기 어렵다 → 추출 뒤 인스펙터에서 확인할 것
                    int agree = e.Votes.Max();
                    bool sure = agree * 2 > e.Count;
                    Color prev = GUI.contentColor;
                    if (!sure) GUI.contentColor = new Color(1f, 0.6f, 0.2f);
                    EditorGUILayout.LabelField($"정면 일치 {agree}/{e.Count}" + (sure ? "" : " · 확인 필요"), EditorStyles.miniLabel);
                    GUI.contentColor = prev;
                    EditorGUILayout.LabelField(e.Existing != null ? "등록됨 (체크하면 덮어씀)" : "새 부품",
                        EditorStyles.miniLabel);
                }
            }
        }
        EditorGUILayout.EndScrollView();

        if (AssetPreview.IsLoadingAssetPreviews()) Repaint();
    }

    // ───────────────────────── 스캔 · 추출 (로직은 MapPartScanner) ─────────────────────────

    void Scan()
    {
        _stageReport.Clear();
        _entries = MapPartScanner.Scan(_stages, _theme, _cameraLook, _stageReport);
    }

    void Extract()
    {
        List<Entry> picked = _entries.Where(e => e.Selected).ToList();
        MapPartCatalog catalog = MapPartScanner.Extract(picked, _theme);
        GameLog.Log($"[부품 추출기] {picked.Count}개 추출 → {MapPartBuilder.ThemeDir(_theme)}");
        EditorGUIUtility.PingObject(catalog);
    }
}
