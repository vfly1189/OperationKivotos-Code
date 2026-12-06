using System;
using System.Collections.Generic;
using UnityEngine;

// 캐릭터 키 → 화면에 보일 이름 · 초상화.
//  ※ 임시 — 캐릭터 데이터 체계(CharacterDataSO 자리)가 생기면 그 데이터의 이름 · 초상화로 바꾼다 (CharacterSchools와 같은 처지)
[CreateAssetMenu(menuName = "Data/CharacterUiTable")]
public class CharacterUiTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string Key;           // "Hoshino"
        public string DisplayName;   // "호시노"
        public Sprite Portrait;      // Student_Portrait_키
    }

    [SerializeField] List<Entry> _entries = new List<Entry>();

    // 키에 해당하는 한 줄. 없으면 false
    public bool TryGet(string key, out Entry entry)
    {
        foreach (Entry e in _entries)
        {
            if (e.Key == key)
            {
                entry = e;
                return true;
            }
        }
        entry = default;
        return false;
    }

    // 표에 없으면 키를 그대로 (이름이 비어 보이지 않게)
    public string NameOf(string key) => TryGet(key, out Entry e) && !string.IsNullOrEmpty(e.DisplayName) ? e.DisplayName : key;
}
