using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

// @World 인스펙터 — 편집할 지역 고르기 · 다시 생성 · 배치 도구 · 팔레트 · 빈 조각 파일 정리.
[CustomEditor(typeof(WorldRoot))]
public class WorldRootEditor : Editor
{
    public override void OnInspectorGUI()
    {
        WorldRoot root = (WorldRoot)target;
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("_world"));
        serializedObject.ApplyModifiedProperties();

        WorldDef world = root.World;
        if (world == null)
        {
            EditorGUILayout.HelpBox("WorldDef 에셋을 넣을 것 (Create > Kivotos > Map > World Def)", MessageType.Info);
            return;
        }

        var chunks = WorldChunkStore.All(world);
        int total = chunks.Values.Sum(c => c.Placements.Count);
        EditorGUILayout.LabelField($"월드 {world.SizeChunks.x}×{world.SizeChunks.y}조각 ({world.Size.x:0}×{world.Size.y:0}유닛) · 조각 파일 {chunks.Count}개 · 배치 {total}개",
                                   EditorStyles.miniLabel);

        // ── 편집할 지역 (체크한 지역 + 테두리 한 줄만 씬에 생성) ──
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("편집할 지역", EditorStyles.boldLabel);
        bool changed = false;
        for (int i = 0; i < world.Regions.Count; i++)
        {
            WorldRegion region = world.Regions[i];
            int count = chunks.Values.Where(c => region.Chunks.Contains(c.Coord)).Sum(c => c.Placements.Count);
            using (new EditorGUILayout.HorizontalScope())
            {
                bool on = root.EditRegions.Contains(i);
                bool next = EditorGUILayout.ToggleLeft($"{region.Name}", on, GUILayout.Width(110));
                EditorGUILayout.LabelField($"조각 {region.Chunks.x},{region.Chunks.y} · {region.Chunks.width}×{region.Chunks.height} · 배치 {count} · {(region.Catalogs.Count(c => c != null) > 0 ? string.Join("+", region.Catalogs.Where(c => c != null).Select(c => c.Theme)) : "카탈로그 없음")}",
                                           EditorStyles.miniLabel);
                if (next != on)
                {
                    Undo.RecordObject(root, "편집 지역");
                    if (next) root.EditRegions.Add(i); else root.EditRegions.Remove(i);
                    EditorUtility.SetDirty(root);
                    changed = true;
                }
            }
        }
        if (changed) WorldSceneSync.RegenerateEdit(root);

        EditorGUILayout.Space(6);
        if (GUILayout.Button("편집 범위 다시 생성", GUILayout.Height(26))) WorldSceneSync.RegenerateEdit(root);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("배치 도구 켜기")) ToolManager.SetActiveTool<WorldPlaceTool>();
            if (GUILayout.Button("팔레트 열기")) WorldPaletteWindow.Open();
        }
        if (GUILayout.Button("빈 조각 파일 정리", EditorStyles.miniButton))
        {
            int removed = WorldChunkStore.DeleteEmpty(world);
            EditorUtility.DisplayDialog("빈 조각 파일 정리", $"배치도 칠한 칸도 없는 조각 파일 {removed}개를 지웠다.", "확인");
        }
        EditorGUILayout.HelpBox("지우기는 배치 도구(Del)로. 하이어라키에서 오브젝트를 지우면 데이터는 그대로라 다시 생성할 때 돌아온다.", MessageType.None);
    }
}
