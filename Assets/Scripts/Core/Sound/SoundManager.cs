using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 소리 종류. 종류마다 AudioSource 하나 + 볼륨 하나
public enum SoundChannel
{
    Bgm,     // 배경음. 한 번에 하나, 반복, 바꿀 때 페이드
    Voice,   // 캐릭터 대사. 한 번에 하나 — 새 대사가 오면 이전 대사를 끊음
    Sfx,     // 효과음. 겹쳐서 여러 개 (PlayOneShot)
}

// 소리 창구 하나. Managers.Sound로 접근한다.
//
//  하는 일: 종류별 재생 · 정지 · 볼륨(PlayerPrefs 저장, 마스터 포함) · BGM 페이드
//  안 하는 일: 클립 로드 — 클립은 부르는 쪽이 Managers.Resource로 로드해서 넘긴다
//   → 클립의 수명 = 로드한 스코프. 그래서 Scene 스코프로 로드한 BGM은 씬을 떠나기 전(BaseScene.Clear)에 멈춰야 한다
//
//  - AudioSource는 Boot 씬의 @Managers 밑에 산다 (Boot는 안 내림 → DontDestroyOnLoad 불필요)
//  - BGM 페이드는 unscaled 시간 → Time.timeScale 0이어도 돈다
//  - 전부 2D. 3D 위치 재생은 필요해지면 따로 추가
//  - 총소리는 Sfx 채널 볼륨을 따르지만 PlayOneShot이 아니라 전용 칸(ShotSlotCount개)을 돌려 쓴다
//    → 방금 낸 한 발을 나중에 "마지막 발" 소리로 바꿔 끼울 수 있게 (PlayOneShot은 하나만 골라 못 바꿈)
public class SoundManager
{
    const string PrefsPrefix = "Sound.Volume.";   // PlayerPrefs 키 = 접두사 + 채널 이름 / Master
    const float DefaultFade = 0.5f;
    const int ShotSlotCount = 8;   // 동시에 울리는 총소리 수. 넘으면 가장 오래된 칸부터 끊고 다시 씀

    // 처음 실행 때 볼륨
    static readonly float[] DefaultVolumes = { 0.2f, 0.7f, 0.2f };   // Bgm · Voice · Sfx 순서

    readonly AudioSource[] _sources = new AudioSource[3];
    readonly float[] _volumes = new float[3];
    float _master = 1f;

    float _bgmFade = 1f;                // BGM 페이드 배율 0~1 (볼륨 = 마스터 × BGM 볼륨 × 이 값)
    CancellationTokenSource _fadeCts;   // 진행 중인 페이드 — 새 페이드가 오면 취소

    readonly AudioSource[] _shotSources = new AudioSource[ShotSlotCount];
    readonly float[] _shotScales = new float[ShotSlotCount];   // 칸마다 이 소리만의 볼륨 배율 (PlaySfx의 volumeScale과 같은 뜻)
    readonly int[] _shotIds = new int[ShotSlotCount];          // 칸에 지금 들어 있는 발의 번호 (번호표가 맞아야 바꿔 끼움)
    int _shotCount;                                            // 지금까지 낸 발 수 = 다음 번호표

    // 부팅 ①단계 (동기). Managers.Awake에서
    //  parent = @Managers. 그 밑에 @Sound/{Bgm, Voice, Sfx} 오브젝트를 만든다
    //  (프리팹 생성이 아니라 빈 오브젝트 + 컴포넌트 — 풀 루트처럼 게임 내내 사는 Boot 인프라)
    public void Init(Transform parent)
    {
        Transform root = new GameObject("@Sound").transform;
        root.SetParent(parent, false);

        foreach (SoundChannel ch in (SoundChannel[])Enum.GetValues(typeof(SoundChannel)))
        {
            GameObject go = new GameObject(ch.ToString());
            go.transform.SetParent(root, false);

            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = ch == SoundChannel.Bgm;
            src.spatialBlend = 0f;   // 2D
            _sources[(int)ch] = src;

            _volumes[(int)ch] = PlayerPrefs.GetFloat(PrefsPrefix + ch, DefaultVolumes[(int)ch]);
        }
        _master = PlayerPrefs.GetFloat(PrefsPrefix + "Master", 1f);

        Transform shotRoot = new GameObject("Shot").transform;
        shotRoot.SetParent(root, false);
        for (int i = 0; i < ShotSlotCount; i++)
        {
            AudioSource src = shotRoot.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            _shotSources[i] = src;
            _shotScales[i] = 1f;
        }

        ApplyVolumes();
    }

    #region BGM

    // 같은 클립이 이미 나오고 있으면 아무것도 안 함 (씬을 오가도 끊기지 않게)
    public void PlayBgm(AudioClip clip, float fadeSeconds = DefaultFade)
    {
        if (clip == null) return;

        AudioSource src = _sources[(int)SoundChannel.Bgm];
        if (src.clip == clip && src.isPlaying) return;

        SwitchBgmAsync(clip, fadeSeconds, NewFadeToken()).Forget();
    }

    // fadeSeconds 0 = 즉시. Scene 스코프 클립은 BaseScene.Clear에서 0으로 멈춘다
    //  (페이드 도중 스코프가 클립을 놓으면 빌드에서 소리가 끊기거나 비어 버림)
    public void StopBgm(float fadeSeconds = DefaultFade)
    {
        SwitchBgmAsync(null, fadeSeconds, NewFadeToken()).Forget();
    }

    // 지금 BGM 줄이기 → 클립 교체 → 새 BGM 키우기. clip이 null이면 줄이고 끝
    async UniTaskVoid SwitchBgmAsync(AudioClip clip, float fadeSeconds, CancellationToken token)
    {
        AudioSource src = _sources[(int)SoundChannel.Bgm];

        if (src.isPlaying)
        {
            if (!await FadeBgmAsync(0f, fadeSeconds, token)) return;
            src.Stop();
        }
        src.clip = clip;
        if (clip == null) return;

        _bgmFade = fadeSeconds > 0f ? 0f : 1f;
        ApplyVolumes();
        src.Play();
        await FadeBgmAsync(1f, fadeSeconds, token);
    }

    // 반환 false = 도중에 취소됨 (새 페이드가 왔음 → 이어서 하던 일을 멈춰야 함)
    async UniTask<bool> FadeBgmAsync(float target, float seconds, CancellationToken token)
    {
        if (seconds <= 0f)
        {
            _bgmFade = target;
            ApplyVolumes();
            return !token.IsCancellationRequested;
        }

        float speed = 1f / seconds;
        while (!Mathf.Approximately(_bgmFade, target))
        {
            _bgmFade = Mathf.MoveTowards(_bgmFade, target, speed * Time.unscaledDeltaTime);
            ApplyVolumes();

            bool canceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();
            if (canceled) return false;
        }
        return true;
    }

    // 진행 중 페이드를 취소하고 새 토큰을 만든다 (페이드는 항상 하나만)
    CancellationToken NewFadeToken()
    {
        _fadeCts?.Cancel();
        _fadeCts?.Dispose();
        _fadeCts = new CancellationTokenSource();
        return _fadeCts.Token;
    }

    #endregion

    #region Voice · Sfx

    // 이전 대사를 끊고 새 대사
    public void PlayVoice(AudioClip clip)
    {
        if (clip == null) return;

        AudioSource src = _sources[(int)SoundChannel.Voice];
        src.Stop();
        src.clip = clip;
        src.Play();
    }

    // 대사 끊기
    public void StopVoice()
    {
        AudioSource src = _sources[(int)SoundChannel.Voice];
        src.Stop();
        src.clip = null;
    }

    // 겹쳐 재생. volumeScale = 이 소리만 따로 줄이고 싶을 때 (채널 볼륨에 곱해짐)
    public void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null) return;
        _sources[(int)SoundChannel.Sfx].PlayOneShot(clip, volumeScale);
    }

    // 전부 즉시 정지
    public void StopAll()
    {
        NewFadeToken();   // 진행 중 페이드 취소
        foreach (AudioSource src in _sources)
        {
            src.Stop();
            src.clip = null;
        }
        foreach (AudioSource src in _shotSources)
        {
            src.Stop();
            src.clip = null;
        }
        _bgmFade = 1f;
        ApplyVolumes();
    }

    #endregion

    #region 총소리

    // 한 발. 반환 = 번호표 (마지막 발로 바꿀 때 씀). 0 = 안 냄
    //  칸은 차례로 돌려 쓴다 → 앞 발의 꼬리는 자기 칸에서 끝까지 울림 (PlayOneShot처럼 겹침)
    public int PlayShot(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null) return 0;

        _shotCount++;
        int slot = _shotCount % ShotSlotCount;
        AudioSource src = _shotSources[slot];
        src.Stop();
        src.clip = clip;
        _shotScales[slot] = volumeScale;
        _shotIds[slot] = _shotCount;
        ApplyVolumes();
        src.Play();
        return _shotCount;
    }

    // 번호표의 발이 아직 울리고 있으면, 같은 재생 위치에서 다른 소리로 바꿔 끼운다
    //  (연사 마지막 발: 짧은 한 발 → 꼬리가 긴 Last. 두 소리는 같은 발사음에서 시작하게 잘라 둠)
    //  이미 끝났거나 칸이 다른 발에 쓰였으면 아무것도 안 함
    public void SwapShot(int shotId, AudioClip clip)
    {
        if (shotId <= 0 || clip == null) return;

        int slot = shotId % ShotSlotCount;
        AudioSource src = _shotSources[slot];
        if (_shotIds[slot] != shotId || !src.isPlaying) return;

        float time = src.time;
        src.clip = clip;
        src.Play();
        src.time = Mathf.Min(time, clip.length - 0.01f);   // Play 뒤에 넣어야 위치가 먹힘
    }

    #endregion

    #region 볼륨

    // 마스터 볼륨. 넣으면 바로 적용 + 저장
    public float MasterVolume
    {
        get => _master;
        set
        {
            _master = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefsPrefix + "Master", _master);
            ApplyVolumes();
        }
    }

    public float GetVolume(SoundChannel ch) => _volumes[(int)ch];

    // 설정 창 슬라이더가 부른다. 바로 적용 + 저장
    public void SetVolume(SoundChannel ch, float volume)
    {
        _volumes[(int)ch] = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefsPrefix + ch, _volumes[(int)ch]);
        ApplyVolumes();
    }

    // 볼륨 계산은 여기 한 곳. AudioSource.volume을 다른 곳에서 직접 바꾸지 않는다
    //  (PlayOneShot의 volumeScale은 이 값에 곱해짐 → Sfx 채널 볼륨도 그대로 먹힘)
    void ApplyVolumes()
    {
        _sources[(int)SoundChannel.Bgm].volume = _master * _volumes[(int)SoundChannel.Bgm] * _bgmFade;
        _sources[(int)SoundChannel.Voice].volume = _master * _volumes[(int)SoundChannel.Voice];
        _sources[(int)SoundChannel.Sfx].volume = _master * _volumes[(int)SoundChannel.Sfx];
        for (int i = 0; i < ShotSlotCount; i++)
            _shotSources[i].volume = _master * _volumes[(int)SoundChannel.Sfx] * _shotScales[i];   // 총소리 = Sfx 채널
    }

    #endregion
}
