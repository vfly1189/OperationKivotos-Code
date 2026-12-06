using UnityEditor;
using UnityEngine;

// MapLayoutRoot 인스펙터 — 레이아웃 상태를 보여 주고 [다시 생성] 버튼을 둔다.
// 블록을 놓는 건 3-3 SceneView 도구가 맡는다. 그 전까지는 MapLayout 에셋의 목록을 직접 고치고 [다시 생성]을 누른다.
[CustomEditor(typeof(MapLayoutRoot))]
public class MapLayoutRootEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        MapLayoutRoot root = (MapLayoutRoot)target;
        MapLayout layout = root.Layout;
        if (layout == null)
        {
            EditorGUILayout.HelpBox("MapLayout 에셋을 넣을 것 (Create > Kivotos > Map > Layout)", MessageType.Info);
            return;
        }

        int missing = 0, overlaps = 0;
        foreach (MapBlockPlacement p in layout.Blocks)
        {
            if (p.Block == null || p.Block.Prefab == null) { missing++; continue; }
            if (layout.Overlaps(MapLayout.Footprint(p), p)) overlaps++;
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField($"블록 {layout.Blocks.Count}개 · 칸 {layout.CellSize}유닛", EditorStyles.boldLabel);
        if (missing > 0) EditorGUILayout.HelpBox($"블록 정보나 프리팹이 빈 배치 {missing}개 — 생성할 때 건너뜀", MessageType.Warning);
        if (overlaps > 0) EditorGUILayout.HelpBox($"다른 블록과 겹친 배치 {overlaps}개 (Scene 뷰에서 빨간 사각형)", MessageType.Warning);

        if (GUILayout.Button("다시 생성 (Generated 전부 새로)", GUILayout.Height(28)))
        {
            MapLayoutGenerator.RegenerateAll(root);
        }
        if (GUILayout.Button("레이아웃 에셋 선택", EditorStyles.miniButton))
        {
            Selection.activeObject = layout;
        }
    }
}
