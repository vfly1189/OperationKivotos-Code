using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;

// Start 씬의 대표. 단계(타이틀 → 슬롯 → 리더 → 부원)를 들고, 화면 사이를 잇는 일만 한다 (MVP의 Presenter 자리).
//  - 찬 슬롯 = 바로 필드로 / 빈 슬롯 = 리더 1명 → 부원 2명 고르고 새 세이브로 필드로
//  - 화면은 서로 모른다. 화면은 이벤트만 올리고(TapToStart · SlotSelected · LeaderChosen · StartRequested …) 다음 화면은 여기서 연다
//  - 열기 · 닫기는 Managers.UI를 거친다 (화면을 직접 SetActive 하지 않음)
//  - 네 화면 모두 이 씬 HUD = _sceneScreens에 등록 (인스펙터)
//  - 로딩 중에는 커버가 가리므로 버튼 잠금이 따로 없다. 씬 이동 = Managers.Transition.ChangeSceneAsync
public class StartScene : BaseScene
{
    enum Step { None, Title, Slots, Leader, Members }

    // 화면 참조 — 이벤트 구독 · 데이터 넘기기용. 열기 · 닫기는 Managers.UI로
    [SerializeField] StartTitleScreen _title;
    [SerializeField] StartSlotScreen _slots;
    [SerializeField] StartLeaderScreen _leader;
    [SerializeField] StartMemberScreen _members;
    [SerializeField] CharacterCatalog _catalog;   // StartingRoster에 넘길 12명 목록

    // 슬롯 화면 뒤 배경 — 고른 슬롯 리더의 학교 맵. 없으면 배경 교체 없이 동작
    [SerializeField] SlotBackdrop _backdrop;
    // 고른 슬롯의 리더 모델 — 배경의 LeaderPoint에 선다. 없으면 모델 없이 동작
    [SerializeField] SlotLeaderStage _leaders;
    // 리더 선택 화면의 3D 칸 (열마다 카메라 → RenderTexture). 없으면 리더 화면에 3D 없이 동작
    [SerializeField] LeaderSelectStage _leaderStage;
    // 부원 선택 화면의 3D (리더 배경 + 리더 · 부원). 없으면 3D 없이 동작
    [SerializeField] MemberSelectStage _memberStage;

    // 소리 — 둘 다 Scene 스코프로 로드 → 씬을 떠날 때 Clear에서 멈춘다
    [SerializeField] AssetReferenceT<AudioClip> _titleBgm;
    [SerializeField] AssetReferenceT<AudioClip>[] _titleVoices;   // 이 중 하나를 랜덤으로
    [SerializeField] float _voiceDelay = 0.5f;                     // 화면이 보인 뒤 → 보이스까지

    AudioClip _bgmClip;

    readonly SaveSlots _saveSlots = new SaveSlots();   // 세이브 슬롯 (파일은 Managers.Save)
    IReadOnlyList<SlotSummary> _summaries;

    Step _step;
    int _selectedSlot = -1;   // 슬롯 화면에서 고른 슬롯. 시작 버튼 · 리더 선택이 이 값을 쓴다
    int _chosenLeader = -1;   // 리더 화면에서 다음을 누른 후보 순번. 부원 화면 · 부원 → 리더로 돌아올 때 쓴다
    bool _starting;           // 세이브 읽기/만들기 ~ 씬 전환 요청까지. 두 번 누르기 막기
    bool _deleting;           // 삭제 확인 창 ~ 요약 다시 읽기까지. 두 번 누르기 막기

    // 슬롯 요약 읽기 → BGM 로드 → 학교 배경 · 리더 모델 미리 로드 → 화면 이벤트 구독
    //  타이틀 화면은 씬에 켜진 채 저장돼 있어 RegisterScene이 열어 준다 (여기서 GoTo 안 함 — 아직 화면 등록 전)
    public override async UniTask PrepareAsync(IProgress<float> progress, CancellationToken token)
    {
        // Start엔 파티가 없다 — 어느 길로 돌아왔든(타이틀로 · 나중의 전멸 후 등) 여기서 비운다
        //  커버 뒤라 캐릭터가 사라지는 게 안 보이고, 필드는 이미 Clear(HideAll)로 손을 뗀 뒤. 비어 있으면 아무 일 없음
        GameSession.Party.Clear();

        _summaries = await _saveSlots.LoadSummariesAsync(token);
        progress?.Report(0.3f);

        _bgmClip = await LoadClipAsync(_titleBgm, token);   // 로드만. 재생은 OnSceneShown
        progress?.Report(0.5f);

        if (_backdrop != null) await _backdrop.PreloadAsync(token);   // 학교 배경 3개 — 고를 때 기다림 없게
        progress?.Report(0.7f);

        // 리더 후보 전부 — 슬롯 리더도 이 중 하나라 슬롯 화면 · 리더 화면이 모두 이것으로 해결된다 (부원은 고를 때 받음)
        if (_leaders != null) await _leaders.PreloadAsync(StartingRoster.LeaderCandidates, token);
        progress?.Report(0.9f);

        Subscribe();
        _step = Step.Title;   // 타이틀은 켜진 채 저장 → RegisterScene이 연다

        progress?.Report(1f);
    }

    // 커버가 다 걷힌 뒤 — 소리는 여기서부터
    public override void OnSceneShown()
    {
        Managers.Sound.PlayBgm(_bgmClip);

        // 보이스는 기다리지 않는다 (로드 · 대기가 있어도 다른 일을 막지 않게). 씬이 파괴되면 토큰으로 취소
        PlayTitleVoiceAsync(destroyCancellationToken).Forget();
    }

    // 조금 기다렸다가 타이틀 보이스 하나를 랜덤으로
    async UniTaskVoid PlayTitleVoiceAsync(CancellationToken token)
    {
        if (_titleVoices == null || _titleVoices.Length == 0) return;

        bool canceled = await UniTask.Delay(TimeSpan.FromSeconds(_voiceDelay), ignoreTimeScale: true, cancellationToken: token)
                                     .SuppressCancellationThrow();
        if (canceled) return;

        AssetReferenceT<AudioClip> pick = _titleVoices[UnityEngine.Random.Range(0, _titleVoices.Length)];
        AudioClip voice = await LoadClipAsync(pick, token);
        if (voice != null && !token.IsCancellationRequested) Managers.Sound.PlayVoice(voice);
    }

    // 비었거나 로드 실패면 null (소리 없다고 씬이 멈추지 않게)
    static async UniTask<AudioClip> LoadClipAsync(AssetReferenceT<AudioClip> clipRef, CancellationToken token)
    {
        if (clipRef == null || !clipRef.RuntimeKeyIsValid()) return null;
        return await Managers.Resource.LoadAsync<AudioClip>(clipRef.RuntimeKey.ToString(), ResourceScopeType.Scene, token);
    }

    // 화면 이벤트 구독. 화면이 씬에 없을 수 있다 → null이면 건너뜀
    void Subscribe()
    {
        if (_title != null) _title.TapToStart += OnTapToStart;
        if (_slots != null)
        {
            _slots.SlotSelected += OnSlotSelected;
            _slots.StartRequested += OnStartRequested;
            _slots.BackRequested += OnSlotsBack;
            _slots.DeleteRequested += OnDeleteRequested;
        }
        if (_leader != null)
        {
            _leader.CandidateSelected += OnCandidateSelected;
            _leader.LeaderChosen += OnLeaderChosen;
            _leader.BackRequested += OnLeaderBack;
            _leader.ColumnVisibilityChanged += OnColumnVisibilityChanged;
        }
        if (_members != null)
        {
            _members.PartyChanged += OnPartyChanged;
            _members.StartRequested += OnMembersConfirmed;
            _members.BackRequested += OnMembersBack;
        }
    }

    void Unsubscribe()
    {
        if (_title != null) _title.TapToStart -= OnTapToStart;
        if (_slots != null)
        {
            _slots.SlotSelected -= OnSlotSelected;
            _slots.StartRequested -= OnStartRequested;
            _slots.BackRequested -= OnSlotsBack;
            _slots.DeleteRequested -= OnDeleteRequested;
        }
        if (_leader != null)
        {
            _leader.CandidateSelected -= OnCandidateSelected;
            _leader.LeaderChosen -= OnLeaderChosen;
            _leader.BackRequested -= OnLeaderBack;
            _leader.ColumnVisibilityChanged -= OnColumnVisibilityChanged;
        }
        if (_members != null)
        {
            _members.PartyChanged -= OnPartyChanged;
            _members.StartRequested -= OnMembersConfirmed;
            _members.BackRequested -= OnMembersBack;
        }
    }

    // 단계 바꾸기 — 지금 화면 닫고, 다음 화면에 데이터를 넘긴 뒤 연다. 단계 전환은 이 함수 하나로만
    //  데이터는 열기 전에 넘긴다 (OnOpen에서 그리도록). HUD라 로드가 없어 바로 열린다
    void GoTo(Step next)
    {
        if (next == _step) return;

        UIScreen current = ScreenFor(_step);
        if (current != null) Managers.UI.Close(current);

        // 떠나는 화면의 3D 정리 — 리더: 열 카메라 끄고 Main Camera 되돌리기 / 부원: 받던 모델 버리기
        //  (배경 · 모델 · 카메라 자리는 다음 화면이 바꿈)
        if (_step == Step.Leader && _leaderStage != null) _leaderStage.Hide();
        if (_step == Step.Members && _memberStage != null) _memberStage.Hide();

        if (next == Step.Slots)
        {
            _slots.Bind(_summaries);   // 열기 전에 → OnOpen에서 그림
            // 슬롯 화면은 열 때마다 선택 없음에서 시작 → 배경도 기본으로
            _selectedSlot = -1;
            _chosenLeader = -1;
            ShowStage(null);
        }
        else if (next == Step.Leader)
        {
            // 후보마다 배경 + 리더를 열에 세우고, 그 텍스처를 화면에 넘긴다 (열기 전에)
            //  부원 화면에서 돌아왔으면 고른 리더를 그대로 고른 상태로
            IReadOnlyList<string> keys = StartingRoster.LeaderCandidates;
            if (_leaderStage != null) _leaderStage.Show(keys);
            _leader.Bind(keys, RecommendedLists(keys), _leaderStage != null ? _leaderStage.Textures : null, _chosenLeader);
        }
        else if (next == Step.Members)
        {
            // 리더 배경 + 리더 먼저. 부원은 화면이 열리면서 올리는 PartyChanged로 세운다
            string leaderKey = LeaderKeyFor(_chosenLeader);
            if (_memberStage != null) _memberStage.Show(leaderKey);
            _members.Bind(leaderKey, StartingRoster.MemberCandidatesFor(_catalog, leaderKey), StartingRoster.RecommendedFor(leaderKey));
        }

        ScreenId id = IdFor(next);
        if (id != ScreenId.None) Managers.UI.OpenAsync(id).Forget();

        _step = next;
    }

    #region 화면 이벤트

    void OnTapToStart()
    {
        GoTo(Step.Slots);
    }

    // 슬롯 클릭 = 고르기만. 배경을 그 리더의 학교로 + 그 리더 모델을 세운다 (빈 슬롯 = 기본 배경 · 모델 없음)
    void OnSlotSelected(int index)
    {
        if (_summaries == null || index < 0 || index >= _summaries.Count) return;

        _selectedSlot = index;
        ShowStage(_summaries[index].LeaderKey);   // 빈 슬롯이면 null
    }

    // 배경 먼저(카메라가 옮겨짐) → 리더를 그 배경 자리에 세우고 카메라 쪽을 보게
    void ShowStage(string leaderKey)
    {
        if (_backdrop != null) _backdrop.Show(leaderKey);
        if (_leaders != null && _backdrop != null)
            _leaders.Show(leaderKey, _backdrop.CurrentLeaderPoint, _backdrop.Camera);
    }

    // 시작 버튼 — 찬 슬롯은 그 세이브로, 빈 슬롯은 리더 고르기로
    void OnStartRequested()
    {
        int index = _selectedSlot;
        if (_summaries == null || index < 0 || index >= _summaries.Count) return;

        if (!_summaries[index].IsEmpty)
        {
            StartGameAsync(index, null, null).Forget();   // 찬 슬롯 → 그 세이브 읽기
            return;
        }

        // 빈 슬롯 → 리더 고르기. 리더 화면이 아직 없으면 기본 리더 · 기본 부원으로 새 세이브
        string leader = StartingRoster.DefaultLeader;
        if (_leader == null) StartGameAsync(index, leader, StartingRoster.DefaultMembersFor(_catalog, leader)).Forget();
        else GoTo(Step.Leader);
    }

    // 휴지통 — 확인 창을 기다려야 해서 비동기로
    void OnDeleteRequested(int index)
    {
        DeleteSlotAsync(index).Forget();
    }

    // 확인 창 → 파일 삭제 → 요약 다시 읽기 → 화면 · 무대 갱신
    //  요약은 파일에서 다시 읽는다 (삭제가 실패해 파일이 남았으면 카드도 찬 채로 남게 — 화면이 파일과 어긋나지 않게)
    //  선택은 그대로 → 지운 슬롯이 빈 슬롯으로 골라진 상태 = 시작 버튼이 바로 "새로 시작"
    async UniTaskVoid DeleteSlotAsync(int index)
    {
        if (_starting || _deleting) return;
        if (_summaries == null || index < 0 || index >= _summaries.Count || _summaries[index].IsEmpty) return;

        _deleting = true;
        CancellationToken token = destroyCancellationToken;   // 확인 창이 떠 있는 동안 씬이 내려가면 여기서 끝

        bool ok = await Popup.ConfirmAsync(Popup.DeleteSlot(index), token);
        // 아니오 · ESC · 창이 떠 있는 사이 슬롯 화면을 떠났으면 아무것도 안 함
        if (!ok || token.IsCancellationRequested || _step != Step.Slots)
        {
            _deleting = false;
            return;
        }

        _saveSlots.Delete(index);
        _summaries = await _saveSlots.LoadSummariesAsync(token);   // 씬이 내려가면 취소 예외 → Forget이 조용히 삼킴

        _slots.Rebind(_summaries);
        if (_selectedSlot == index) ShowStage(_summaries[index].LeaderKey);   // 비었으면 null = 기본 배경 · 모델 없음
        _deleting = false;
    }

    // 칸 고르기 — 그 리더 등장 애니메이션을 다시
    void OnCandidateSelected(int candidateIndex)
    {
        if (_leaderStage != null) _leaderStage.Replay(candidateIndex);
    }

    // 열이 화면에 들어오고 나감 → 그 열 카메라만 켜고 끔
    void OnColumnVisibilityChanged(int column, bool visible)
    {
        if (_leaderStage != null) _leaderStage.SetVisible(column, visible);
    }

    // 리더 확정 → 부원 고르기. 부원 화면이 없으면 기본 부원으로 바로 새 세이브
    void OnLeaderChosen(int candidateIndex)
    {
        _chosenLeader = candidateIndex;
        if (_members != null)
        {
            GoTo(Step.Members);
            return;
        }

        string leader = LeaderKeyFor(candidateIndex);
        StartGameAsync(_selectedSlot, leader, StartingRoster.DefaultMembersFor(_catalog, leader)).Forget();
    }

    // 부원이 바뀜 → 3D에 세우기
    void OnPartyChanged(IReadOnlyList<string> members)
    {
        if (_memberStage != null) _memberStage.SetMembers(members);
    }

    void OnMembersConfirmed(IReadOnlyList<string> members)
    {
        StartGameAsync(_selectedSlot, LeaderKeyFor(_chosenLeader), members).Forget();
    }

    void OnMembersBack()
    {
        GoTo(Step.Leader);   // 고른 리더는 _chosenLeader로 유지
    }

    void OnSlotsBack()
    {
        GoTo(Step.Title);
    }

    void OnLeaderBack()
    {
        GoTo(Step.Slots);   // 선택 · 배경 초기화는 GoTo가
    }

    #endregion

    // newLeaderKey == null → 찬 슬롯: 파일에서 세이브를 읽는다
    // newLeaderKey != null → 빈 슬롯: 그 리더 + 부원으로 새 세이브를 만들어 바로 저장한다
    //  세이브가 준비돼야(GameSession.Begin) 씬을 넘긴다. 실패하면 이 화면에 남는다
    async UniTaskVoid StartGameAsync(int slot, string newLeaderKey, IReadOnlyList<string> members)
    {
        if (_starting) return;
        _starting = true;

        SaveData data;
        if (newLeaderKey == null)
        {
            data = await _saveSlots.LoadAsync(slot);
            if (data == null)
            {
                GameLog.LogError($"[Start] 슬롯 {slot} 세이브를 못 읽음");
                _starting = false;
                return;
            }
        }
        else
        {
            data = SaveSlots.CreateNew(newLeaderKey, members);
            if (!await _saveSlots.SaveAsync(slot, data))
            {
                _starting = false;   // 저장 실패 — 에러 로그는 SaveStore가 남김
                return;
            }
        }

        GameSession.Begin(slot, data);

        // BGM은 여기서 안 멈춘다 — Clear가 멈춤 (전환이 Clear를 반드시 부르므로 한 곳에서)
        // 토큰을 넘기지 않는다 — 이 씬의 destroyCancellationToken을 넘기면,
        //  전환 ②에서 이 씬이 언로드되는 순간 토큰이 취소돼 전환이 도중에 끊긴다 (전환은 씬보다 오래 산다)
        //  성공하면 이 씬은 이미 내려가 있고(Clear가 _starting을 되돌림), 실패하면(예: 표에 Field가 아직 없음) 다시 누를 수 있게
        await Managers.Transition.ChangeSceneAsync(SceneId.Field, CancellationToken.None);
        _starting = false;
    }

    #region 도우미

    // 리더 후보 순번 → 캐릭터 키. 범위 밖이면 기본 리더
    static string LeaderKeyFor(int candidateIndex)
    {
        IReadOnlyList<string> candidates = StartingRoster.LeaderCandidates;
        return candidateIndex >= 0 && candidateIndex < candidates.Count ? candidates[candidateIndex] : StartingRoster.DefaultLeader;
    }

    // 후보마다 추천 부원 목록 (리더 화면 카드용)
    static List<IReadOnlyList<string>> RecommendedLists(IReadOnlyList<string> leaderKeys)
    {
        List<IReadOnlyList<string>> lists = new List<IReadOnlyList<string>>(leaderKeys.Count);
        foreach (string key in leaderKeys) lists.Add(StartingRoster.RecommendedFor(key));
        return lists;
    }

    // 단계 → 화면 Id / 화면 참조
    static ScreenId IdFor(Step step)
    {
        switch (step)
        {
            case Step.Title: return ScreenId.StartTitle;
            case Step.Slots: return ScreenId.StartSlots;
            case Step.Leader: return ScreenId.StartLeader;
            case Step.Members: return ScreenId.StartMembers;
            default: return ScreenId.None;
        }
    }

    UIScreen ScreenFor(Step step)
    {
        switch (step)
        {
            case Step.Title: return _title;
            case Step.Slots: return _slots;
            case Step.Leader: return _leader;
            case Step.Members: return _members;
            default: return null;
        }
    }

    #endregion

    // 씬을 떠나기 직전: 구독 해제 · 상태 초기화 · 소리 정지
    //  화면 닫기는 안 함 — 전환 ②의 UI.ClearScene이 이미 했음
    // ESC인데 닫을 창이 없을 때 (UIBackInput → BaseScene.OnBack)
    //  Start 단계는 HUD(스택 밖)라 UIManager.Back이 못 닫는다 → 여기서 "한 칸 뒤로"를 정한다
    //  힌트: switch (_step)
    //   Title   → 종료 확인 (Popup.ConfirmAsync(Popup.QuitGame) → GameExit.Quit)
    //   Slots   → OnSlotsBack()   (뒤로 탭과 같은 길)
    //   Leader  → OnLeaderBack()
    //   Members → OnMembersBack()
    //  _starting(게임 시작 처리 중)이면 무시
    public override void OnBack()
    {
    }

    public override void Clear()
    {
        Unsubscribe();
        _step = Step.None;
        _selectedSlot = -1;
        _chosenLeader = -1;
        _starting = false;
        _deleting = false;

        // Scene 스코프 클립 — 곧 ResetSceneScope가 놓으므로 페이드 없이 즉시 (커버가 이미 가리고 있음)
        Managers.Sound.StopBgm(0f);
        Managers.Sound.StopVoice();
        _bgmClip = null;
    }
}
