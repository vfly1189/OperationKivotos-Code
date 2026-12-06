using System.Collections.Generic;

// 학교 — 슬롯 배경 · (나중) 리더 후보를 고르는 기준
public enum School
{
    None,         // 모르는 캐릭터 · 빈 슬롯 → 기본 배경
    Abydos,
    Millennium,
    Gehenna,
}

// 캐릭터 키 → 학교.
//  ※ 임시 — 캐릭터 데이터 체계가 생기면 그 데이터의 학교 값으로 바꾼다 (StartingRoster와 같은 처지)
//  목록 = Assets/Resources/Prefabs/Characters/학교/ 폴더 구성 그대로
public static class CharacterSchools
{
    static readonly Dictionary<string, School> Table = new Dictionary<string, School>
    {
        { "Hoshino", School.Abydos }, { "Shiroko", School.Abydos }, { "Nonomi", School.Abydos }, { "Serika", School.Abydos },
        { "Aris", School.Millennium }, { "Asuna", School.Millennium }, { "Karin", School.Millennium }, { "Toki", School.Millennium },
        { "Hina", School.Gehenna }, { "Ako", School.Gehenna }, { "Aru", School.Gehenna }, { "Iori", School.Gehenna },
    };

    // 전체 캐릭터 — 화면에 늘어놓는 순서 (학교 순 → 학교 안 순서). Dictionary는 순서를 보장하지 않아서 따로 둔다
    public static readonly IReadOnlyList<string> All = new[]
    {
        "Hoshino", "Shiroko", "Nonomi", "Serika",
        "Aris", "Asuna", "Karin", "Toki",
        "Hina", "Ako", "Aru", "Iori",
    };

    // 키가 null이거나 표에 없으면 None
    public static School Of(string characterKey)
    {
        if (characterKey == null) return School.None;
        return Table.TryGetValue(characterKey, out School school) ? school : School.None;
    }
}
