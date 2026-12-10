using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 빈 슬롯 → 리더 고르기 (HUD). 시안 = docs/04_PartySelect/LeaderSelect_Scroll_Mockup.png
//  - 열 하나 = 위 사선 3D 칸 + 아래 추천 부원 카드 (LeaderColumnView 템플릿을 후보 수만큼 Resource.Instantiate)
//  - 열들은 가로 ScrollRect 안에 있다. 3명이 넘으면 끌어서 · 휠로 넘긴다
//  - 열이 화면에 들어오고 나갈 때 ColumnVisibilityChanged를 올린다 → 씬이 그 열의 3D 카메라만 켜고 끈다
//  - 칸 클릭 = 고르기만 (CandidateSelected) → 다음 버튼 = 그 리더로 부원 고르기 (LeaderChosen)
//  - 학교 그림 · 색 · 이름 · 초상화는 표(SchoolThemeTable · CharacterCatalog)에서
public class StartLeaderScreen : UIScreen
{
    // 열 배치 (시안 px). 열 프리팹 = 테두리 포함 666 폭, 칸은 그 안 x 8
    const float FirstX = 100f;        // 첫 칸 왼쪽
    const float Pitch = 557f;         // 칸 간격 (사선이 겹쳐서 폭보다 좁음)
    const float PanelWidth = 650f;
    const float RingMargin = 8f;      // 선택 테두리가 칸 밖으로 나오는 만큼
    const float RightPadding = 64f;
    const float DimCardAlpha = 0.6f;

    [SerializeField] LeaderColumnView _columnPrefab;
    [SerializeField] ScrollRect _scroll;
    [SerializeField] SchoolThemeTable _themes;
    [SerializeField] CharacterCatalog _catalog;     // 12명 목록 — 이름 · 초상화 · 학교 (docs/10_Character)
    [SerializeField] Button _start;        // 고르기 전엔 못 누름
    [SerializeField] Graphic _startLine;   // 버튼 아래 줄 — 고른 학교색
    [SerializeField] TMP_Text _picked;     // 왼쪽 아래 "선택 중 …"
    [SerializeField] Button _back;

    readonly List<LeaderColumnView> _columns = new List<LeaderColumnView>();
    readonly List<bool> _visible = new List<bool>();
    IReadOnlyList<string> _keys = Array.Empty<string>();
    IReadOnlyList<IReadOnlyList<string>> _recommended;
    IReadOnlyList<Texture> _textures;
    int _initialSelected = -1;
    int _selected = -1;

    public event Action<int> CandidateSelected;               // 칸을 골랐다 (후보 순번)
    public event Action<int> LeaderChosen;                    // 다음 버튼 — 고른 후보로 부원 고르기
    public event Action BackRequested;                        // 슬롯 목록으로
    public event Action<int, bool> ColumnVisibilityChanged;   // 열이 화면에 들어옴(true) / 나감(false)

    // 열기 전에 부른다 (StartScene.GoTo). 칸 순서 = 후보 순서
    //  recommended[i] = i번 후보의 추천 부원, textures[i] = i번 열의 3D 텍스처, selected = 처음 고른 상태(-1 = 없음)
    public void Bind(IReadOnlyList<string> leaderKeys, IReadOnlyList<IReadOnlyList<string>> recommended,
                     IReadOnlyList<Texture> textures, int selected)
    {
        _keys = leaderKeys ?? Array.Empty<string>();
        _recommended = recommended;
        _textures = textures;
        _initialSelected = selected;
    }

    // 열 만들기 · 그리기 → 버튼 연결 → 보이는 열 알리기
    protected override void OnOpen()
    {
        EnsureColumns(_keys.Count);
        for (int i = 0; i < _columns.Count; i++)
        {
            LeaderColumnView column = _columns[i];
            bool used = i < _keys.Count;
            column.gameObject.SetActive(used);
            if (!used) continue;

            Draw(column, i);
            column.Rect.anchoredPosition = new Vector2(FirstX - RingMargin + Pitch * i, 0f);

            int index = i;   // 람다가 i를 잡으면 모든 버튼이 마지막 값을 씀 → 지역 복사
            column.Button.onClick.AddListener(() => HandleSelect(index));
        }

        // 내용 폭 = 마지막 칸 오른쪽 끝 + 여백. 3명이면 화면 폭과 거의 같아서 스크롤이 거의 없다
        RectTransform content = _scroll.content;
        float width = _keys.Count == 0 ? 0f : FirstX + Pitch * (_keys.Count - 1) + PanelWidth + RingMargin + RightPadding;
        content.sizeDelta = new Vector2(width, content.sizeDelta.y);

        // 처음 들어올 땐 맨 앞에서. 부원 화면에서 돌아왔으면(고른 리더 있음) 보던 자리 그대로
        _scroll.StopMovement();
        if (_initialSelected < 0) content.anchoredPosition = new Vector2(0f, content.anchoredPosition.y);

        _scroll.onValueChanged.AddListener(HandleScrolled);
        _start.onClick.AddListener(HandleStart);
        _back.onClick.AddListener(HandleBack);

        _visible.Clear();
        UpdateVisibility();
        SetSelected(_initialSelected);
    }

    protected override void OnClose()
    {
        // 람다라 RemoveListener로 못 뗌 — 코드로만 붙이는 버튼이라 전부 지워도 됨
        foreach (LeaderColumnView column in _columns) column.Button.onClick.RemoveAllListeners();
        _scroll.onValueChanged.RemoveListener(HandleScrolled);
        _start.onClick.RemoveListener(HandleStart);
        _back.onClick.RemoveListener(HandleBack);
        // 열 카메라 끄기는 씬이 무대 Hide로 한 번에 한다 (여기서 이벤트를 다시 올리지 않음)
    }

    // 후보 수만큼 열을 맞춘다. 모자란 것만 새로 (남는 건 OnOpen에서 끔)
    void EnsureColumns(int count)
    {
        while (_columns.Count < count)
        {
            // 열 프리팹엔 Poolable이 없다 → 1회성, Scene 스코프 장부에 기록 (씬을 떠날 때 정리)
            GameObject go = Managers.Resource.Instantiate(_columnPrefab.gameObject, ResourceScopeType.Scene, _scroll.content);
            if (go == null) return;
            go.name = $"Column{_columns.Count + 1}";
            _columns.Add(go.GetComponent<LeaderColumnView>());
        }
    }

    // i번 후보의 학교 그림 · 이름 · 추천 부원 · 3D 텍스처
    void Draw(LeaderColumnView column, int i)
    {
        string key = _keys[i];
        School school = _catalog.SchoolOf(key);
        bool hasTheme = _themes.TryGet(school, out SchoolThemeTable.Entry theme);
        Color accent = hasTheme ? theme.Accent : _themes.DefaultAccent;

        column.Bind(i + 1, _catalog.NameOf(key), accent,
                    hasTheme ? theme.Band : null, hasTheme ? theme.Icon : null, hasTheme ? theme.NameFont : null);

        IReadOnlyList<string> members = _recommended != null && i < _recommended.Count ? _recommended[i] : null;
        for (int m = 0; m < StartingRoster.MemberCount; m++)
        {
            string memberKey = members != null && m < members.Count ? members[m] : null;
            Sprite portrait = memberKey != null && _catalog.TryGet(memberKey, out CharacterData cd) ? cd.Portrait : null;
            column.SetMember(m, memberKey != null ? _catalog.NameOf(memberKey) : "", portrait);
        }

        column.SetTexture(_textures != null && i < _textures.Count ? _textures[i] : null);
    }

    void HandleScrolled(Vector2 _) => UpdateVisibility();

    // 열의 가로 범위가 뷰포트(화면 폭)와 겹치면 보임. 바뀐 열만 알린다
    //  내용 왼쪽 = 뷰포트 왼쪽 + anchoredPosition.x (내용은 뷰포트 왼쪽에 붙어 있음)
    void UpdateVisibility()
    {
        float viewWidth = _scroll.viewport.rect.width;
        float offset = _scroll.content.anchoredPosition.x;

        for (int i = 0; i < _keys.Count; i++)
        {
            float left = offset + FirstX + Pitch * i;
            bool visible = left < viewWidth && left + PanelWidth > 0f;

            if (i < _visible.Count && _visible[i] == visible) continue;
            if (i >= _visible.Count) _visible.Add(visible);
            else _visible[i] = visible;

            ColumnVisibilityChanged?.Invoke(i, visible);
        }
    }

    // 표시만 바꾼다 (이벤트 없음). -1 = 아무것도 안 고름 → 전부 밝게
    void SetSelected(int index)
    {
        _selected = index >= 0 && index < _keys.Count ? index : -1;
        for (int i = 0; i < _keys.Count; i++)
            _columns[i].SetState(i == _selected, _selected >= 0 && i != _selected, DimCardAlpha);

        _start.interactable = _selected >= 0;
        if (_selected < 0)
        {
            if (_startLine != null) _startLine.color = Color.clear;
            if (_picked != null) _picked.text = "리더를 골라 주세요";
            return;
        }

        string key = _keys[_selected];
        School school = _catalog.SchoolOf(key) ;
        bool hasTheme = _themes.TryGet(school, out SchoolThemeTable.Entry theme);
        if (_startLine != null) _startLine.color = hasTheme ? theme.Accent : _themes.DefaultAccent;
        if (_picked != null)
        {
            string caption = hasTheme ? $"{theme.DisplayName} · {_catalog.NameOf(key)}" : _catalog.NameOf(key);
            _picked.text = $"선택 중  <b>{caption}</b>";
        }
    }

    void HandleSelect(int index)
    {
        if (index == _selected) return;   // 같은 칸 다시 누름 → 바뀌는 것 없음
        SetSelected(index);
        CandidateSelected?.Invoke(index);
    }

    void HandleStart()
    {
        if (_selected < 0) return;
        LeaderChosen?.Invoke(_selected);
    }

    void HandleBack()
    {
        BackRequested?.Invoke();
    }
}
