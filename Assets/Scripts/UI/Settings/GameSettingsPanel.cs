using UnityEngine;

// 게임 탭 — 값만 저장해 두는 자리. 실제로 쓰는 쪽(카메라 · 데미지 숫자 · 체력바 · 스킬 범위)은 그 기능을 만들 때 연결
public class GameSettingsPanel : SettingsPanel
{
    [SerializeField] OnOffToggle _cameraShake;
    [SerializeField] OnOffToggle _damageNumbers;
    [SerializeField] OptionStepper _hpBar;        // 끄기 · 맞은 몬스터만 · 항상 (HpBarMode 순서)
    [SerializeField] OnOffToggle _skillPreview;

    // 힌트: _hpBar.SetOptions(new[] { "끄기", "맞은 몬스터만", "항상" }) → Changed 구독
    public override void Bind()
    {
    }

    public override void Unbind()
    {
    }

    // 힌트: _cameraShake.SetValue(Managers.Settings.CameraShake) · _hpBar.SetIndex((int)Managers.Settings.HpBar) ...
    public override void Refresh()
    {
    }

    // 힌트: Managers.Settings.ResetGame() → Refresh()
    public override void ResetToDefault()
    {
    }

    void HandleCameraShake(bool on) { }
    void HandleDamageNumbers(bool on) { }
    void HandleHpBar(int i) { }            // (HpBarMode)i
    void HandleSkillPreview(bool on) { }
}
