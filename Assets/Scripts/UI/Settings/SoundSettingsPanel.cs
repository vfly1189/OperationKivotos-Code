using UnityEngine;

// 사운드 탭 — SoundManager에 바로 연결 (값 · 저장 모두 SoundManager가 이미 함)
public class SoundSettingsPanel : SettingsPanel
{
    [SerializeField] ValueSlider _master;
    [SerializeField] ValueSlider _bgm;
    [SerializeField] ValueSlider _voice;
    [SerializeField] ValueSlider _sfx;

    // 힌트: _master.Changed += HandleMaster ... (람다 대신 메서드 — Unbind에서 뺄 수 있게)
    public override void Bind()
    {
    }

    public override void Unbind()
    {
    }

    // 힌트: _master.SetValue(Managers.Sound.MasterVolume) · _bgm.SetValue(Managers.Sound.GetVolume(SoundChannel.Bgm)) ...
    public override void Refresh()
    {
    }

    // 힌트: SoundManager에 기본값 되돌리기가 없으면 하나 만든다 (DefaultVolumes 배열이 이미 거기 있음) → Refresh()
    public override void ResetToDefault()
    {
    }

    // 힌트: Managers.Sound.MasterVolume = v  /  Managers.Sound.SetVolume(SoundChannel.Bgm, v) ...
    void HandleMaster(float v) { }
    void HandleBgm(float v) { }
    void HandleVoice(float v) { }
    void HandleSfx(float v) { }
}
