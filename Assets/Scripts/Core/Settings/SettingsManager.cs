using System;
using UnityEngine;

// 몬스터 체력바를 언제 보일지 (게임 탭)
public enum HpBarMode
{
    Off,       // 안 보임
    Hit,       // 맞은 몬스터만 (기본)
    Always,    // 항상
}

// 화면 · 게임 설정 값 창구 (사운드는 SoundManager가 따로 들고 있음). Managers.Settings로 접근한다.
//  저장 = PlayerPrefs (기기 설정이라 세이브 슬롯과 무관 · SoundManager와 같은 방식)
//  흐름: 부팅 때 Init(읽기 + 바로 적용) → 설정 창이 Set○○ → 값 바꾸고 바로 적용 + Changed → 창을 닫을 때 Save
//  "적용"과 "저장"을 나눈 이유: 슬라이더를 끄는 동안 매 프레임 디스크에 쓰지 않으려고
//
//  화면 값을 실제로 쓰는 곳 = 유니티 API (Screen · QualitySettings · Application)
//  게임 값(흔들림 · 숫자 · 체력바 · 범위)을 쓰는 곳 = 아직 없음. 그 기능을 만들 때 Managers.Settings.CameraShake처럼 읽는다
public class SettingsManager
{
    const string Prefix = "Settings.";   // PlayerPrefs 키 = 접두사 + 이름 (예: "Settings.FrameLimit")

    // 프레임 제한 선택지. 0 = 제한 없음 (Application.targetFrameRate = -1)
    public static readonly int[] FrameLimits = { 30, 60, 120, 0 };

    // 고를 수 있는 해상도 — 부팅 때 Screen.resolutions에서 만든다 (모니터마다 다름)
    Resolution[] _resolutions;

    // ── 화면 ──
    public int ResolutionIndex { get; private set; }    // _resolutions 안 번호
    public FullScreenMode ScreenMode { get; private set; } = FullScreenMode.FullScreenWindow;
    public int Quality { get; private set; }            // QualitySettings 단계 번호 (지금 Mobile=0 · PC=1)
    public int FrameLimitIndex { get; private set; } = 1;   // FrameLimits 안 번호 (기본 60)
    public bool VSync { get; private set; }

    // ── 게임 ──
    public bool CameraShake { get; private set; } = true;
    public bool DamageNumbers { get; private set; } = true;
    public HpBarMode HpBar { get; private set; } = HpBarMode.Hit;
    public bool SkillPreview { get; private set; } = true;

    public Resolution[] Resolutions => _resolutions;

    public event Action Changed;   // 값이 바뀜 (설정 창이 다른 칸을 다시 그릴 때 · 나중에 게임 쪽이 구독)

    // 부팅 ①단계 (Managers.Awake)
    //  힌트 순서
    //   1. _resolutions = 고를 해상도 목록 — Screen.resolutions에서 (가로·세로)가 같은 것은 하나만 (주사율만 다른 중복 제거)
    //   2. Load() — 저장된 값 읽기 (없으면 위 기본값 그대로)
    //      해상도 기본 = 지금 화면(Screen.currentResolution)과 같은 번호, 못 찾으면 마지막(가장 큰 것)
    //      Quality 기본 = QualitySettings.GetQualityLevel()
    //   3. ApplyDisplay() — 읽은 값을 화면에 적용
    public void Init()
    {
    }

    #region 바꾸기 (설정 창이 부른다) — 값 저장 → 적용 → Changed

    // 힌트(모두 같은 모양): 범위 확인(Mathf.Clamp 등) → 같으면 return → 값 바꾸기 → ApplyDisplay() → Changed?.Invoke()
    public void SetResolution(int index) { }
    public void SetScreenMode(FullScreenMode mode) { }
    public void SetQuality(int level) { }
    public void SetFrameLimit(int index) { }
    public void SetVSync(bool on) { }

    // 게임 값은 적용할 게 없다 (쓰는 쪽이 읽음) → 값 바꾸기 → Changed?.Invoke()
    public void SetCameraShake(bool on) { }
    public void SetDamageNumbers(bool on) { }
    public void SetHpBar(HpBarMode mode) { }
    public void SetSkillPreview(bool on) { }

    #endregion

    #region 기본값 (설정 창 "기본값으로" = 지금 탭만)

    // 힌트: 위 프로퍼티 기본값과 같은 값으로 되돌림 → ApplyDisplay() → Changed?.Invoke()
    //  해상도 기본 = 모니터 원래 해상도(Screen.currentResolution에 가장 가까운 번호)
    public void ResetDisplay() { }

    public void ResetGame() { }

    #endregion

    #region 저장 · 적용

    // 힌트: PlayerPrefs.SetInt(Prefix + "이름", 값) 를 값마다 · bool은 1/0 · enum은 (int) → 끝에 PlayerPrefs.Save()
    //  해상도는 번호 대신 가로·세로를 저장하는 편이 안전 — 모니터가 바뀌면 번호가 다른 해상도를 가리킨다
    public void Save()
    {
    }

    // 힌트: PlayerPrefs.GetInt(Prefix + "이름", 기본값) · HasKey로 "저장된 적 있나" 확인
    void Load()
    {
    }

    // 유니티에 적용
    //  힌트
    //   - Resolution r = _resolutions[ResolutionIndex]; Screen.SetResolution(r.width, r.height, ScreenMode)
    //   - QualitySettings.SetQualityLevel(Quality, true)
    //   - QualitySettings.vSyncCount = VSync ? 1 : 0
    //   - Application.targetFrameRate = FrameLimits[i] == 0 ? -1 : FrameLimits[i]   (vSync가 켜지면 유니티가 이 값을 무시함)
    //  에디터 Game 뷰에선 SetResolution이 안 먹는다 — 확인은 빌드에서
    void ApplyDisplay()
    {
    }

    #endregion
}
