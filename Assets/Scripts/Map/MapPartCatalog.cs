using System.Collections.Generic;
using UnityEngine;

// 테마 하나(예: City)의 부품 · 블록 목록.
// 채우기 도구는 테마를 고르면 _parts에서 부품을 뽑고, 블록 배치 도구는 _blocks를 팔레트에 띄운다.
[CreateAssetMenu(menuName = "Kivotos/Map/Part Catalog", fileName = "MapPartCatalog")]
public class MapPartCatalog : ScriptableObject
{
    [SerializeField] string _theme;
    [SerializeField] List<MapPartDef> _parts = new List<MapPartDef>();
    [SerializeField] List<MapBlockDef> _blocks = new List<MapBlockDef>();

    public string Theme => _theme;
    public IReadOnlyList<MapPartDef> Parts => _parts;
    public IReadOnlyList<MapBlockDef> Blocks => _blocks;

    // 이미 뽑은 부품인지 — 추출기가 "등록됨" 표시와 덮어쓰기 판단에 쓴다.
    public MapPartDef FindBySourceKey(string sourceKey)
    {
        foreach (MapPartDef part in _parts)
        {
            if (part != null && part.SourceKey == sourceKey) return part;
        }
        return null;
    }

#if UNITY_EDITOR
    public void EditorSetTheme(string theme) => _theme = theme;

    public void EditorAdd(MapPartDef part)
    {
        _parts.RemoveAll(p => p == null);   // 손으로 지운 부품의 빈칸 정리
        if (!_parts.Contains(part)) _parts.Add(part);
    }

    public void EditorAddBlock(MapBlockDef block)
    {
        _blocks.RemoveAll(b => b == null);
        if (!_blocks.Contains(block)) _blocks.Add(block);
    }
#endif
}
