using System.Collections.Generic;
using UnityEngine;

// 캐릭터 12명 목록 (12-10, docs/10_Character)
//  - 순서 = 화면에 늘어놓는 순서 (학교 순 → 학교 안 순서). 리스트 순서가 곧 표시 순서
//  - 쓰는 쪽은 인스펙터로 연결한다 (Start 화면 · 공용 팝업). static 함수(StartingRoster · UiAccent)는 인자로 받는다
//  - 필드의 캐릭터는 이 목록이 필요 없다 — 프리팹이 자기 CharacterData를 들고 있음
//  쉽게 말하면: 학생 명부를 묶은 바인더. 펼치면 12장이 정해진 순서로 들어 있다
[CreateAssetMenu(menuName = "Data/CharacterCatalog")]
public class CharacterCatalog : ScriptableObject
{
    [SerializeField] List<CharacterData> _characters = new List<CharacterData>();

    public IReadOnlyList<CharacterData> All => _characters;

    // 키로 찾기. 키가 null이거나 없으면 false + data = null (12명이라 Dictionary 없이 순서대로 찾는다)
    public bool TryGet(string key, out CharacterData data)
    {
        foreach(CharacterData cd  in _characters)
        {
            if (cd != null && cd.Key == key)
            {
                data = cd;
                return true;
            }
        }

        data = null;
        return false;
    }

    // 표시 이름. 키가 null이거나 없거나 이름이 비어 있으면 ""
    public string NameOf(string key)
    {
        if(TryGet(key, out CharacterData cd))
        {
            if(!string.IsNullOrEmpty(cd.DisplayName)) return cd.DisplayName;
        }

        return "";
    }

    // 학교. 키가 null이거나 없으면 School.None
    public School SchoolOf(string key)
    {
        if (TryGet(key, out CharacterData cd))
        {
            return cd.School;
        }

        return School.None;
    }
}
