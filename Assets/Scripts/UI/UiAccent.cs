using UnityEngine;

// 지금 화면에 쓸 학교색 하나 (P2: 학교색은 한 화면에 하나 = 지금 고른 학교)
//  공용 팝업은 어느 씬에서든 뜨므로 "지금 세이브의 리더 학교"를 기준으로 한다. 세이브가 없으면(타이틀) 기본색
public static class UiAccent
{
    // 리더 = LastParty[0]. LastParty가 비었을 때 SaveData.LeaderKey로 찾는 건 아직 안 함 → 기본색
    public static Color Current(CharacterCatalog catalog, SchoolThemeTable themes)
    {
        if (themes == null || catalog == null) return Color.white;

        if(GameSession.HasSaveData && GameSession.SaveData.LastParty.Count > 0)
        {
            return themes.AccentOf(catalog.SchoolOf(GameSession.SaveData.LastParty[0]));
        }

        return themes.DefaultAccent;
    }
}
