using UnityEngine;

// 지금 화면에 쓸 학교색 하나 (P2: 학교색은 한 화면에 하나 = 지금 고른 학교)
//  공용 팝업은 어느 씬에서든 뜨므로 "지금 세이브의 리더 학교"를 기준으로 한다. 세이브가 없으면(타이틀) 기본색
public static class UiAccent
{
    // 힌트 순서
    //   1. themes == null이면 Color.white (빌더 연결 빠짐 — 눈에 띄게)
    //   2. GameSession.HasSaveData && LastParty가 비지 않았으면 리더 키 = LastParty[0] (없으면 SaveData.LeaderKey)
    //   3. return themes.AccentOf(CharacterSchools.Of(리더 키))   ← StartSlotScreen.Refresh와 같은 길
    //   4. 아니면 themes.DefaultAccent
    public static Color Current(SchoolThemeTable themes)
    {
        return Color.white;   // 임시
    }
}
