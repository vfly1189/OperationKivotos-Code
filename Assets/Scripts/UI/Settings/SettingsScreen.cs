using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 설정 창 (Menu 층 · UITable: Settings / KeepHidden / CloseOnBack = true)
//  왼쪽 = 탭 4개(고르기), 오른쪽 = 카드(보여 주기). 탭 = 패널 켜고 끄기 (화면 하나 + 패널 4개)
//  탭마다 UIScreen을 따로 만들지 않은 이유: 탭은 "같은 창 안의 페이지"라 스택 · ESC 단위가 아니다
//  저장은 닫을 때 한 번 (Managers.Settings.Save) — 사운드는 SoundManager가 바꿀 때마다 알아서 저장
public class SettingsScreen : UIScreen
{
    [SerializeField] SlantTab[] _tabs;            // 사운드 · 화면 · 조작 · 게임 순서
    [SerializeField] SettingsPanel[] _panels;     // _tabs와 같은 순서
    [SerializeField] TextMeshProUGUI _cardTitle;  // 카드 머리 "사운드"
    [SerializeField] TextMeshProUGUI _cardLabel;  // "SOUND"
    [SerializeField] Image _cardDot;              // 머리 앞 학교색 점
    [SerializeField] Button _close;               // 뒤로 탭 "◀ 닫기"
    [SerializeField] Button _reset;               // "기본값으로" — 지금 탭만
    [SerializeField] SchoolThemeTable _themes;
    [SerializeField] CharacterCatalog _catalog;   // 리더 학교를 찾을 목록 → UiAccent.Current(_catalog, _themes)

    static readonly string[] Titles = { "사운드", "화면", "조작", "게임" };
    static readonly string[] Labels = { "SOUND", "DISPLAY", "CONTROLS", "GAME" };

    int _current = -1;
    Color _accent;

    // 힌트 순서
    //   1. _accent = UiAccent.Current(_catalog, _themes) · _cardDot.color = _accent
    //   2. 탭 버튼마다 클릭 연결 — 번호를 넘겨야 해서 람다가 필요함: int index = i; _tabs[i].Button.onClick.AddListener(() => Select(index));
    //      (뗄 때는 RemoveAllListeners — 이 버튼을 다른 곳이 안 쓰니까 괜찮음)
    //   3. 패널마다 Bind()
    //   4. _close → HandleClose, _reset → HandleReset
    //   5. Select(0) — 열 때마다 첫 탭 (마지막 탭을 기억할지는 취향 — 지금은 항상 사운드)
    protected override void OnOpen()
    {
    }

    // 힌트: 리스너 떼기 → 패널 Unbind() → Managers.Settings.Save() → _current = -1
    protected override void OnClose()
    {
    }

    // 탭 바꾸기
    //  힌트: 같으면 return → 탭마다 SetSelected(i == index, _accent) → 패널마다 SetActive(i == index)
    //        → 고른 패널 Refresh() → 카드 머리 글 (Titles · Labels) → _reset은 조작 탭이면 숨김(되돌릴 값이 없음)
    void Select(int index)
    {
    }

    // 힌트: Managers.UI.Close(this)
    void HandleClose()
    {
    }

    // 힌트: _panels[_current].ResetToDefault()
    void HandleReset()
    {
    }
}
