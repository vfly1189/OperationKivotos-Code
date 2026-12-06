using UnityEditor;
using UnityEngine;

// MapPartDef 인스펙터 — "정면이 맞게 잡혔나"를 눈으로 보고 90°씩 고친다.
//  · 왼쪽 그림 = 정면(+Z)에서 본 모습 → 건물 앞면(입구 · 간판)이 보이면 맞다
//  · 오른쪽 그림 = 위에서 본 모습, 위쪽 빨간 선 = 정면
//  · ↺ / ↻ / 180° 버튼 = 부품을 돌려 다시 저장 (정면 = +Z 규칙은 그대로, 어느 면이 +Z에 오는지가 바뀐다)
[CustomEditor(typeof(MapPartDef))]
public class MapPartDefEditor : Editor
{
    PreviewRenderUtility _preview;

    void OnDisable()
    {
        _preview?.Cleanup();   // 미리보기용 카메라 · 라이트를 직접 정리해야 누수 경고가 안 뜬다
        _preview = null;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        MapPartDef def = (MapPartDef)target;
        if (def.Prefab == null) return;

        Transform child = def.Prefab.transform.Find(MapPartBuilder.MeshChildName);
        if (child == null)
        {
            EditorGUILayout.HelpBox($"프리팹에 '{MapPartBuilder.MeshChildName}' 자식이 없다 — 추출기로 다시 만들 것.", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("정면 확인", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            Rect front = GUILayoutUtility.GetRect(160, 160, GUILayout.ExpandWidth(true));
            Rect top = GUILayoutUtility.GetRect(160, 160, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                DrawView(front, child, def, fromTop: false);
                DrawView(top, child, def, fromTop: true);
                // 위에서 본 그림: 화면 위쪽 = +Z = 정면
                EditorGUI.DrawRect(new Rect(top.x + top.width * 0.2f, top.y + 4, top.width * 0.6f, 3), new Color(0.84f, 0.2f, 0.42f));
            }
            GUI.Label(new Rect(front.x + 4, front.y + 2, 120, 18), "정면에서", EditorStyles.whiteMiniLabel);
            GUI.Label(new Rect(top.x + 4, top.y + 8, 120, 18), "위에서 (빨강 = 정면)", EditorStyles.whiteMiniLabel);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("↺ 90°")) Rotate(def, -90f);
            if (GUILayout.Button("180°")) Rotate(def, 180f);
            if (GUILayout.Button("↻ 90°")) Rotate(def, 90f);
        }
    }

    void Rotate(MapPartDef def, float degrees)
    {
        MapPartBuilder.RotateFront(def, degrees);
        Repaint();
    }

    void DrawView(Rect rect, Transform child, MapPartDef def, bool fromTop)
    {
        if (_preview == null)
        {
            _preview = new PreviewRenderUtility();
            _preview.camera.fieldOfView = 30f;
            _preview.camera.nearClipPlane = 0.1f;
            _preview.camera.farClipPlane = 1000f;
            _preview.camera.clearFlags = CameraClearFlags.SolidColor;
            _preview.camera.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
            _preview.lights[0].intensity = 1.2f;
            _preview.lights[0].transform.rotation = Quaternion.Euler(35f, 160f, 0f);   // 정면(+Z) 쪽 위에서 비춤
            _preview.lights[1].intensity = 0.6f;
            _preview.ambientColor = new Color(0.45f, 0.45f, 0.5f);
        }

        Mesh mesh = child.GetComponent<MeshFilter>().sharedMesh;
        Material[] mats = child.GetComponent<MeshRenderer>().sharedMaterials;
        Bounds b = MapPartBuilder.LocalBounds(child);   // 루트 기준 — 프리팹 규칙상 바닥 가운데가 원점

        // 상자가 다 들어오도록 거리 계산: 보이는 면의 큰 변 / tan(시야각/2)
        float span = fromTop ? Mathf.Max(b.size.x, b.size.z) : Mathf.Max(b.size.x, b.size.y);
        float depth = fromTop ? b.size.y : b.size.z;
        float dist = span * 0.6f / Mathf.Tan(_preview.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) + depth * 0.5f;

        Transform cam = _preview.camera.transform;
        if (fromTop)
        {
            cam.position = b.center + Vector3.up * dist;
            cam.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);   // 화면 위쪽 = +Z
        }
        else
        {
            cam.position = b.center + Vector3.forward * dist;                       // +Z 쪽에서
            cam.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);       // -Z를 본다 = 정면을 마주 봄
        }

        Matrix4x4 m = Matrix4x4.TRS(child.localPosition, child.localRotation, child.localScale);
        _preview.BeginPreview(rect, GUIStyle.none);
        for (int i = 0; i < mesh.subMeshCount && i < mats.Length; i++)
        {
            if (mats[i] != null) _preview.DrawMesh(mesh, m, mats[i], i);
        }
        _preview.camera.Render();
        GUI.DrawTexture(rect, _preview.EndPreview(), ScaleMode.StretchToFill, false);
    }
}
