using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 슬롯 3개 화면 (HUD). 시안 = docs/04_PartySelect/Slots_Mockup.png
//  왼쪽 = 사선 카드 3장 · 시작 버튼, 오른쪽 = 3D 무대(배경 · 리더 모델은 StartScene이) + 리더 이름표
//  데이터는 StartScene이 Bind로 넣어 준다 (View는 데이터를 직접 읽으러 가지 않음 — MVP)
//  슬롯 클릭 = 선택만 (SlotSelected) → 시작 버튼 = 넘어가기 (StartRequested)
//  학교색 · 학교 글자 · 초상화는 표(SchoolThemeTable · CharacterCatalog)에서 — 슬롯 내용이 세이브마다 달라서
public class StartSlotScreen : UIScreen
{
    [Serializable]
    struct SlotView
    {
        public Button Button;
        public RectTransform Card;     // 고르면 오른쪽으로 밀려 나옴
        public CanvasGroup Group;      // 고르지 않은 카드는 살짝 흐림
        public Graphic Selected;       // 고른 카드 테두리 (색 = 학교색)
        public GameObject Filled;      // 찬 슬롯 내용
        public GameObject Empty;       // 빈 슬롯 내용 (점선 · + · 새로 시작)
        public Graphic Band;           // 왼쪽 학교색 띠
        public Image Portrait;
        public TMP_Text Name;
        public Image SchoolName;
        public TMP_Text Meta;          // "부원 3명 / 12.04 01:40"
        public GameObject Go;          // "SELECTED ▶"
        public Button Delete;          // 휴지통 (C4) — 찬 슬롯을 골랐을 때만 보임. 없으면 삭제 없이 동작
    }

    const float DimAlpha = 0.85f;

    [SerializeField] SlotView[] _views = new SlotView[ISlotSource.SlotCount];
    [SerializeField] SchoolThemeTable _themes;
    [SerializeField] CharacterCatalog _catalog;     // 12명 목록 — 이름 · 초상화 · 학교 (docs/10_Character)
    [SerializeField] float _selectedShift = 32f;

    [Header("시작 버튼")]
    [SerializeField] Button _start;        // 고르기 전엔 못 누름
    [SerializeField] TMP_Text _startLabel; // 계속하기 / 새로 시작
    [SerializeField] TMP_Text _startSub;   // CONTINUE ▶ / NEW GAME ▶
    [SerializeField] Graphic _startLine;   // 아래 줄 — 학교색

    [Header("리더 이름표 (오른쪽 아래)")]
    [SerializeField] GameObject _plate;
    [SerializeField] TMP_Text _plateName;
    [SerializeField] Image _plateSchool;
    [SerializeField] Image _plateIcon;

    [SerializeField] Button _back;

    IReadOnlyList<SlotSummary> _summaries;
    Vector2[] _basePositions;
    int _selected = -1;

    public event Action<int> SlotSelected;   // 고른 슬롯 Index
    public event Action StartRequested;      // 고른 슬롯으로 시작
    public event Action BackRequested;       // 타이틀로
    public event Action<int> DeleteRequested;   // 고른 슬롯 지우기 (확인 창 · 실제 삭제는 StartScene이)

    // 열기 전에 부른다 (StartScene.GoTo)
    public void Bind(IReadOnlyList<SlotSummary> summaries)
    {
        _summaries = summaries;
    }

    // 열린 채로 슬롯 내용이 바뀌었을 때 (삭제 뒤). 선택은 그대로 두고 카드 · 시작 버튼 · 이름표만 다시 그린다
    //  → 지운 슬롯이 빈 슬롯으로 골라진 상태가 되어 시작 버튼이 바로 "새로 시작"
    public void Rebind(IReadOnlyList<SlotSummary> summaries)
    {
        _summaries = summaries;
        Refresh();
        SetSelected(_selected);
    }

    // 카드 원래 위치 기억(처음 한 번) → 카드 그리기 → 버튼 연결 → 선택 없음으로
    protected override void OnOpen()
    {
        if (_basePositions == null)
        {
            _basePositions = new Vector2[_views.Length];
            for (int i = 0; i < _views.Length; i++) _basePositions[i] = _views[i].Card.anchoredPosition;
        }

        Refresh();
        for (int i = 0; i < _views.Length; i++)
        {
            int index = i;   // 람다가 i를 잡으면 모든 버튼이 마지막 값을 씀 → 지역 복사
            _views[i].Button.onClick.AddListener(() => HandleClick(index));
            // 휴지통은 카드 버튼 안에 있지만, 클릭은 맨 위(휴지통)만 받는다 → 카드 선택이 같이 일어나지 않음
            if (_views[i].Delete != null) _views[i].Delete.onClick.AddListener(() => HandleDelete(index));
        }
        _start.onClick.AddListener(HandleStart);
        if (_back != null) _back.onClick.AddListener(HandleBack);

        // 열 때마다 선택 없음에서 시작 (리더 화면에서 돌아와도 같음)
        SetSelected(-1);
    }

    protected override void OnClose()
    {
        // 람다라 RemoveListener로 못 뗌 — 코드로만 붙이는 버튼이라 전부 지워도 됨
        foreach (SlotView view in _views)
        {
            view.Button.onClick.RemoveAllListeners();
            if (view.Delete != null) view.Delete.onClick.RemoveAllListeners();
        }
        _start.onClick.RemoveListener(HandleStart);
        if (_back != null) _back.onClick.RemoveListener(HandleBack);
    }

    // 카드 내용 (슬롯 데이터가 바뀔 때만)
    void Refresh()
    {
        if (_summaries == null) return;

        for (int i = 0; i < _views.Length && i < _summaries.Count; i++)
        {
            SlotView v = _views[i];
            SlotSummary s = _summaries[i];

            v.Filled.SetActive(!s.IsEmpty);
            v.Empty.SetActive(s.IsEmpty);
            if (s.IsEmpty) continue;

            School school = _catalog.SchoolOf(s.LeaderKey);
            v.Band.color = _themes.AccentOf(school);
            v.Name.text = _catalog.NameOf(s.LeaderKey);
            v.Portrait.sprite = _catalog.TryGet(s.LeaderKey, out CharacterData cd) ? cd.Portrait : null;
            v.Portrait.enabled = v.Portrait.sprite != null;

            bool hasTheme = _themes.TryGet(school, out SchoolThemeTable.Entry theme);
            v.SchoolName.sprite = hasTheme ? theme.NameFont : null;
            v.SchoolName.enabled = hasTheme && theme.NameFont != null;

            v.Meta.text = $"부원 {s.OwnedCount}명\n{s.SavedAtUtc.ToLocalTime():MM.dd HH:mm}";
        }
    }

    // 표시만 바꾼다 (이벤트 없음). -1 = 아무것도 안 고름
    void SetSelected(int index)
    {
        _selected = index;
        SlotSummary? picked = _summaries != null && index >= 0 && index < _summaries.Count ? _summaries[index] : (SlotSummary?)null;
        School school = picked.HasValue && !picked.Value.IsEmpty ? _catalog.SchoolOf(picked.Value.LeaderKey) : School.None;
        Color accent = _themes.AccentOf(school);

        for (int i = 0; i < _views.Length; i++)
        {
            SlotView v = _views[i];
            bool on = i == index;
            v.Card.anchoredPosition = _basePositions[i] + (on ? new Vector2(_selectedShift, 0f) : Vector2.zero);
            v.Group.alpha = index >= 0 && !on ? DimAlpha : 1f;
            v.Selected.gameObject.SetActive(on);
            v.Selected.color = accent;
            if (v.Go != null) v.Go.SetActive(on);
            // 휴지통 — 고른 카드가 찬 슬롯일 때만 (빈 슬롯은 지울 게 없음)
            if (v.Delete != null) v.Delete.gameObject.SetActive(on && picked.HasValue && !picked.Value.IsEmpty);
        }

        // 시작 버튼 — 찬 슬롯 = 계속하기, 빈 슬롯 = 새로 시작
        bool empty = picked.HasValue && picked.Value.IsEmpty;
        _start.interactable = picked.HasValue;
        _startLabel.text = empty ? "새로 시작" : "계속하기";
        _startSub.text = empty ? "NEW GAME ▶" : "CONTINUE ▶";
        _startLine.color = picked.HasValue ? accent : Color.clear;

        // 리더 이름표 — 찬 슬롯을 골랐을 때만
        bool showPlate = picked.HasValue && !picked.Value.IsEmpty;
        _plate.SetActive(showPlate);
        if (showPlate)
        {
            _plateName.text = _catalog.NameOf(picked.Value.LeaderKey);
            bool hasTheme = _themes.TryGet(school, out SchoolThemeTable.Entry theme);
            _plateSchool.sprite = hasTheme ? theme.NameFont : null;
            _plateSchool.enabled = _plateSchool.sprite != null;
            _plateIcon.sprite = hasTheme ? theme.Icon : null;
            _plateIcon.enabled = _plateIcon.sprite != null;
        }
    }

    // 카드 클릭 = 선택만 바꾸고 StartScene에 알림
    void HandleClick(int index)
    {
        if (index == _selected) return;   // 같은 슬롯 다시 누름 → 바뀌는 것 없음
        SetSelected(index);
        SlotSelected?.Invoke(index);
    }

    void HandleStart()
    {
        if (_selected < 0) return;
        StartRequested?.Invoke();
    }

    // 휴지통 — 지우는 건 StartScene (확인 창 → 파일 삭제 → Rebind)
    void HandleDelete(int index)
    {
        if (index != _selected) return;   // 고른 카드에만 보이지만 한 번 더 확인
        DeleteRequested?.Invoke(index);
    }

    void HandleBack()
    {
        BackRequested?.Invoke();
    }
}
