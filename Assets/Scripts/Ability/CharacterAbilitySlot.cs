// 캐릭터 스킬 슬롯 키 (평타 · Q · E). BaseCharacter가 슬롯 → SkillSystem 패턴 · 쿨을 고를 때 쓰고, HUD가 쿨을 폴링할 때 쓴다.
public enum CharacterAbilitySlot
{
    BaseAttack = 0,   // 평타
    Q_Skill  = 1,   // Q
    E_Skill  = 2,   // E (역할에서 해석됨)
}
