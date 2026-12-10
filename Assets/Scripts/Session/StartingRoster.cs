using System.Collections.Generic;

// 새 세이브를 만들 때의 규칙 — 리더 후보 · 리더별 추천 부원 · 부원 후보.
//  흐름: 리더 1명 고르기 → 부원 2명 고르기(추천 2명이 미리 골라져 있음) → 이 3명으로 시작, 나머지는 해금
//  ※ 후보 목록 · 추천은 임시 — 캐릭터 데이터 체계가 생기면 그 데이터로 옮긴다
public static class StartingRoster
{
    public const string DefaultLeader = "Hoshino";
    public const int MemberCount = 2;   // 리더와 같이 시작하는 부원 수 (파티 3인 = 리더 + 2)

    // 리더 선택 화면의 열 순서 그대로. 3명이 넘으면 화면이 가로로 스크롤된다
    //  ※ 뒤 2명(Shiroko · Aru)은 스크롤 확인용 임시 후보 — 확인이 끝나면 뺀다
    public static readonly IReadOnlyList<string> LeaderCandidates = new[] { "Hoshino", "Aris", "Hina", "Shiroko", "Aru" };

    // 리더 → 추천 부원 2명 (부원 선택 화면에 미리 골라져 있는 사람)
    static readonly Dictionary<string, string[]> Recommended = new Dictionary<string, string[]>
    {
        { "Hoshino", new[] { "Shiroko", "Nonomi" } },
        { "Aris",    new[] { "Asuna", "Karin" } },
        { "Hina",    new[] { "Ako", "Iori" } },
        { "Shiroko", new[] { "Hoshino", "Serika" } },   // 임시 후보용
        { "Aru",     new[] { "Hina", "Iori" } },        // 임시 후보용
    };

    static readonly string[] None = new string[0];

    // 표에 없는 리더면 빈 목록
    public static IReadOnlyList<string> RecommendedFor(string leaderKey)
    {
        return leaderKey != null && Recommended.TryGetValue(leaderKey, out string[] list) ? list : None;
    }

    // 부원 후보 = 리더를 뺀 전원. 순서 = 리더 학교 먼저, 그다음 전체 목록 순서
    //  catalog = 12명 목록. static이라 인스펙터 연결이 없어서 쓰는 쪽이 넘겨 준다
    public static List<string> MemberCandidatesFor(CharacterCatalog catalog, string leaderKey)
    {
        School leaderSchool = catalog.SchoolOf(leaderKey);
        List<string> sameSchool = new List<string>();
        List<string> others = new List<string>();

        foreach(CharacterData cd in catalog.All)
        {
            if (cd.Key == leaderKey) continue;
            if (cd.School == leaderSchool) sameSchool.Add(cd.Key);
            else others.Add(cd.Key);
        }

        sameSchool.AddRange(others);
        return sameSchool;
    }

    // 부원 화면 없이 바로 시작할 때 쓰는 기본 부원 = 추천 중 후보에 있는 사람, 모자라면 후보 앞에서 채움
    public static List<string> DefaultMembersFor(CharacterCatalog catalog, string leaderKey)
    {
        List<string> candidates = MemberCandidatesFor(catalog, leaderKey);
        List<string> members = new List<string>(MemberCount);

        foreach (string key in RecommendedFor(leaderKey))
            if (members.Count < MemberCount && candidates.Contains(key) && !members.Contains(key)) members.Add(key);
        foreach (string key in candidates)
            if (members.Count < MemberCount && !members.Contains(key)) members.Add(key);

        return members;
    }
}
