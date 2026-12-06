using System;
using System.Collections.Generic;
using UnityEngine;

// 학교 → UI 테마 (학교색 · 학교 이름 글자 · 흰 아이콘 · 왼쪽 띠). UI 컨셉의 "학교색 하나" 규칙을 한 곳에서.
//  화면들은 학교만 알면 이 표에서 그림과 색을 꺼내 쓴다 → 학교가 늘어도 화면 코드는 그대로
//  그림은 하드 참조 — 표를 들고 있는 씬과 같이 로드된다 (작은 UI 그림 몇 장)
[CreateAssetMenu(menuName = "Data/SchoolThemeTable")]
public class SchoolThemeTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public School School;
        public string DisplayName;   // "아비도스"
        public Color Accent;
        public Sprite NameFont;      // ImageFonts/학교_ImageFont
        public Sprite Icon;          // 흰 아이콘 (워터마크)
        public Sprite Band;          // 사선 칸 왼쪽 띠
    }

    [SerializeField] Color _defaultAccent = new Color(0.098f, 0.765f, 0.933f);   // #19C3EE — 학교 없음(빈 슬롯 등)
    [SerializeField] List<Entry> _entries = new List<Entry>();

    public Color DefaultAccent => _defaultAccent;

    // 학교에 해당하는 한 줄. 없으면 false
    public bool TryGet(School school, out Entry entry)
    {
        foreach (Entry e in _entries)
        {
            if (e.School == school)
            {
                entry = e;
                return true;
            }
        }
        entry = default;
        return false;
    }

    // 학교색. 표에 없으면 기본색
    public Color AccentOf(School school) => TryGet(school, out Entry e) ? e.Accent : _defaultAccent;
}
