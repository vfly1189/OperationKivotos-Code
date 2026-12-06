using UnityEngine;

// 시안 표식 (역 · 샬레 · 보스 자리 · 시장 · 지구 이름) — docs/08_Field/World_Import.md
//  지금은 Scene 뷰에서 자리만 보여 준다(게임 화면엔 안 보임). 나중에 학생 자리 · 장치 · 워프도 같은 칸에 붙는다.
public class WorldMark : MonoBehaviour
{
    [SerializeField] string _label;
    [SerializeField] string _kind;       // station | schale | boss | market | label | ...
    [SerializeField] float _radius;      // 원으로 표시할 반경 (0이면 안 그림)
    [SerializeField] Vector2[] _polygon;  // 다각형 자리 (월드 x, z) — 샬레처럼 건물 테두리가 있는 것

    public string Label => _label;
    public string Kind => _kind;

    public void Setup(string label, string kind, float radius, Vector2[] polygon)
    {
        _label = label;
        _kind = kind;
        _radius = radius;
        _polygon = polygon;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Color color = KindColor(_kind);
        Vector3 center = transform.position;
        UnityEditor.Handles.color = color;

        if(_radius > 0f)
        {
            UnityEditor.Handles.DrawWireDisc(center + Vector3.up * 0.2f, Vector3.up, _radius);
        }

        if(_polygon != null && _polygon.Length > 1)
        {
            for(int i = 0; i < _polygon.Length; i++)
            {
                Vector2 a = _polygon[i];
                Vector2 b = _polygon[(i + 1) % _polygon.Length];
                UnityEditor.Handles.DrawLine(new Vector3(a.x, 0.2f, a.y), new Vector3(b.x, 0.2f, b.y), 2f);
            }
        }

        GUIStyle style = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
        style.normal.textColor = color;
        UnityEditor.Handles.Label(center + Vector3.up * 6f, _label, style);
    }

    static Color KindColor(string kind)
    {
        switch(kind)
        {
            case "schale": return new Color(0.2f, 0.6f, 1f);
            case "boss": return new Color(1f, 0.3f, 0.3f);
            case "station": return new Color(0.3f, 0.9f, 0.5f);
            case "market": return new Color(1f, 0.7f, 0.2f);
            default: return Color.white;
        }
    }
#endif
}
