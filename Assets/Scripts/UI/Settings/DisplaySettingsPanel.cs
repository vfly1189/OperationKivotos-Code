using UnityEngine;

// 화면 탭 — Managers.Settings의 화면 값
//  화면 모드 선택지 순서 = 전체 화면(FullScreenWindow) · 창(Windowed) · 테두리 없는 창(…은 FullScreenWindow와 같아서 뺌)
//   → 실제로는 "전체 화면 / 창" 두 개 + 필요하면 ExclusiveFullScreen. 몇 개 둘지는 본문 쓸 때 정한다
//  그래픽 품질 = QualitySettings.names (지금 Mobile · PC 두 단계) → 보이는 글은 "낮음 · 높음"으로 바꿔서
public class DisplaySettingsPanel : SettingsPanel
{
    [SerializeField] OptionStepper _resolution;
    [SerializeField] OptionStepper _screenMode;
    [SerializeField] OptionStepper _quality;
    [SerializeField] OptionStepper _frameLimit;
    [SerializeField] OnOffToggle _vSync;

    // 힌트: 선택지 채우기는 여기서 한 번 —
    //   _resolution.SetOptions(Managers.Settings.Resolutions → $"{w} × {h}" 목록)
    //   _frameLimit.SetOptions(SettingsManager.FrameLimits → 0이면 "제한 없음")
    //  그다음 Changed 구독
    public override void Bind()
    {
    }

    public override void Unbind()
    {
    }

    // 힌트: _resolution.SetIndex(Managers.Settings.ResolutionIndex) ...
    //  수직 동기화가 켜지면 프레임 제한은 의미가 없음 → _frameLimit를 흐리게(CanvasGroup.alpha 0.6 · interactable false)
    public override void Refresh()
    {
    }

    // 힌트: Managers.Settings.ResetDisplay() → Refresh()
    public override void ResetToDefault()
    {
    }

    // 힌트: Managers.Settings.SetResolution(i) ... (vSync는 바꾼 뒤 Refresh — 프레임 칸 흐림이 바뀌니까)
    void HandleResolution(int i) { }
    void HandleScreenMode(int i) { }
    void HandleQuality(int i) { }
    void HandleFrameLimit(int i) { }
    void HandleVSync(bool on) { }
}
