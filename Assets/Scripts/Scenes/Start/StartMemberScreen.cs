using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 리더를 고른 뒤 → 함께 갈 부원 2명 고르기 (HUD). 시안 = docs/04_PartySelect/MemberSelect_Mockup.png
//  - 왼쪽 위 "이번 파티" 줄: 리더(고정) + 부원 칸 2개
//  - 왼쪽 아래 후보 격자: 리더를 뺀 전원 (MemberCardView 템플릿을 후보 수만큼 Resource.Instantiate), 세로 스크롤
//  - 들어오면 추천 2명이 이미 골라져 있다. 카드 클릭 = 넣기 / 다시 누르면 빼기 (뒤 사람이 앞으로 당겨짐)
//    다 차면 나머지 카드는 흐려지고 눌러도 아무 일 없음
//  - 고르기 상태는 이 화면이 갖고, 바뀔 때마다 PartyChanged를 올린다 → 씬이 3D를 바꿈
//  - 오른쪽 3D는 이 화면 밖(MemberSelectStage) — 이 화면은 왼쪽 흰 막까지만 덮는다
public class StartMemberScreen : UIScreen
{
    [Serializable]
    struct PartySlot
    {
        public Image Portrait;
        public TMP_Text Name;
        public GameObject Filled;   // 사람이 있을 때 (초상화 · 이름)
        public GameObject Empty;    // 비었을 때 (점선 · +)
    }

    const float DimAlpha = 0.6f;

    [SerializeField] MemberCardView _cardPrefab;
    [SerializeField] ScrollRect _scroll;          // 후보 격자 (content = GridLayoutGroup)
    [SerializeField] SchoolThemeTable _themes;
    [SerializeField] CharacterCatalog _catalog;     // 12명 목록 — 이름 · 초상화 · 학교 (docs/10_Character)

    [Header("이번 파티")]
    [SerializeField] PartySlot _leaderSlot;
    [SerializeField] Graphic _leaderBand;         // 리더 칸 왼쪽 학교색 줄
    [SerializeField] PartySlot[] _memberSlots = new PartySlot[StartingRoster.MemberCount];
    [SerializeField] TMP_Text _partyCount;        // "2 / 2"
    [SerializeField] TMP_Text _candidateCount;    // "11"
    [SerializeField] Graphic[] _accentDots;       // 라벨 앞 점 · 안내 점 — 리더 학교색

    [Header("아래")]
    [SerializeField] Button _start;
    [SerializeField] Graphic _startLine;
    [SerializeField] TMP_Text _foot;              // "부원 2 / 2 · 다시 누르면 빠짐"
    [SerializeField] Button _back;

    readonly List<MemberCardView> _cards = new List<MemberCardView>();
    readonly List<string> _picks = new List<string>();
    string _leader;
    string _pickedFor;   // _picks를 고른 리더 — 같은 리더로 다시 들어오면 고른 걸 유지
    IReadOnlyList<string> _candidates = Array.Empty<string>();
    IReadOnlyList<string> _recommended = Array.Empty<string>();
    Color _accent;

    public event Action<IReadOnlyList<string>> PartyChanged;     // 고른 부원 (순서 = 자리 순서). 열릴 때도 한 번
    public event Action<IReadOnlyList<string>> StartRequested;   // 게임 시작 — 이 부원으로 새 세이브
    public event Action BackRequested;                           // 리더 고르기로

    // 열기 전에 부른다 (StartScene.GoTo)
    public void Bind(string leaderKey, IReadOnlyList<string> candidates, IReadOnlyList<string> recommended)
    {
        _leader = leaderKey;
        _candidates = candidates ?? Array.Empty<string>();
        _recommended = recommended ?? Array.Empty<string>();
    }

    protected override void OnOpen()
    {
        _accent = _themes.AccentOf(_catalog.SchoolOf(_leader));

        // 다른 리더로 들어왔으면 추천으로 다시 시작. 같은 리더면 고른 걸 유지 (부원 → 리더 → 부원으로 왔을 때)
        if (_pickedFor != _leader)
        {
            _picks.Clear();
            foreach (string key in _recommended)
                if (_picks.Count < StartingRoster.MemberCount && Contains(_candidates, key) && !_picks.Contains(key)) _picks.Add(key);
            _pickedFor = _leader;
        }

        EnsureCards(_candidates.Count);
        for (int i = 0; i < _cards.Count; i++)
        {
            MemberCardView card = _cards[i];
            bool used = i < _candidates.Count;
            card.gameObject.SetActive(used);
            if (!used) continue;

            string key = _candidates[i];
            Sprite portrait = _catalog.TryGet(key, out CharacterData cd) ? cd.Portrait : null;
            string school = _themes.TryGet(_catalog.SchoolOf(key), out SchoolThemeTable.Entry t) ? t.DisplayName : "";
            card.Bind(_catalog.NameOf(key), portrait, school, Contains(_recommended, key));

            int index = i;   // 람다가 i를 잡으면 모든 버튼이 마지막 값을 씀 → 지역 복사
            card.Button.onClick.AddListener(() => HandleToggle(index));
        }

        _scroll.StopMovement();
        _scroll.verticalNormalizedPosition = 1f;   // 맨 위부터

        DrawLeader();
        if (_candidateCount != null) _candidateCount.text = _candidates.Count.ToString();
        foreach (Graphic dot in _accentDots) if (dot != null) dot.color = _accent;
        if (_leaderBand != null) _leaderBand.color = _accent;
        if (_startLine != null) _startLine.color = _accent;

        _start.onClick.AddListener(HandleStart);
        _back.onClick.AddListener(HandleBack);

        Render();
        PartyChanged?.Invoke(_picks);
    }

    protected override void OnClose()
    {
        foreach (MemberCardView card in _cards) card.Button.onClick.RemoveAllListeners();
        _start.onClick.RemoveListener(HandleStart);
        _back.onClick.RemoveListener(HandleBack);
    }

    // 후보 수만큼 카드를 맞춘다. 모자란 것만 새로 (남는 건 OnOpen에서 끔). 배치는 GridLayoutGroup이
    void EnsureCards(int count)
    {
        while (_cards.Count < count)
        {
            // 카드 프리팹엔 Poolable이 없다 → 1회성, Scene 스코프 장부에 기록
            GameObject go = Managers.Resource.Instantiate(_cardPrefab.gameObject, ResourceScopeType.Scene, _scroll.content);
            if (go == null) return;
            go.name = $"Card{_cards.Count + 1}";
            _cards.Add(go.GetComponent<MemberCardView>());
        }
    }

    // 넣기 / 빼기. 다 찼는데 안 고른 카드를 누르면 무시
    void HandleToggle(int index)
    {
        if (index < 0 || index >= _candidates.Count) return;
        string key = _candidates[index];

        if (!_picks.Remove(key))   // 고른 카드였으면 빠짐 (뒤 사람이 앞으로)
        {
            if (_picks.Count >= StartingRoster.MemberCount) return;
            _picks.Add(key);
        }

        Render();
        PartyChanged?.Invoke(_picks);
    }

    // 카드 상태 · 파티 줄 · 개수 · 시작 버튼을 지금 고른 것에 맞춘다
    void Render()
    {
        bool full = _picks.Count >= StartingRoster.MemberCount;
        for (int i = 0; i < _candidates.Count; i++)
        {
            int order = _picks.IndexOf(_candidates[i]);
            _cards[i].SetState(order, full && order < 0, _accent, DimAlpha);
        }

        for (int i = 0; i < _memberSlots.Length; i++)
            DrawSlot(_memberSlots[i], i < _picks.Count ? _picks[i] : null);

        string count = $"{_picks.Count} / {StartingRoster.MemberCount}";
        if (_partyCount != null) _partyCount.text = count;
        if (_foot != null) _foot.text = $"부원 <b>{count}</b>  ·  다시 누르면 빠짐";
        _start.interactable = full;
        if (_startLine != null) _startLine.enabled = full;
    }

    void DrawLeader() => DrawSlot(_leaderSlot, _leader);

    // key == null → 빈 칸
    void DrawSlot(PartySlot slot, string key)
    {
        bool filled = key != null;
        if (slot.Filled != null) slot.Filled.SetActive(filled);
        if (slot.Empty != null) slot.Empty.SetActive(!filled);
        if (!filled) return;

        slot.Name.text = _catalog.NameOf(key);
        Sprite portrait = _catalog.TryGet(key, out CharacterData cd) ? cd.Portrait : null;
        slot.Portrait.sprite = portrait;
        slot.Portrait.enabled = portrait != null;
    }

    void HandleStart()
    {
        if (_picks.Count < StartingRoster.MemberCount) return;
        StartRequested?.Invoke(_picks);
    }

    void HandleBack()
    {
        BackRequested?.Invoke();
    }

    static bool Contains(IReadOnlyList<string> list, string key)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == key) return true;
        return false;
    }
}
