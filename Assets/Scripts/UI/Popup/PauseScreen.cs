using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 일시정지 메뉴 (Menu 층 · UITable: Pause / KeepHidden / CloseOnBack = true)
//  Menu 층이라 열려 있는 동안 UIManager가 시간 멈춤 + HUD 숨김을 이미 한다 → 여기선 버튼만
//  ESC = 계속하기 (UIManager.Back이 이 창을 닫음)
public class PauseScreen : UIScreen
{
    [SerializeField] Button _resume;
    [SerializeField] Button _settings;
    [SerializeField] Button _title;
    [SerializeField] Button _quit;
    [SerializeField] Image _resumeLine;          // 계속하기 아래 5px 학교색 줄
    [SerializeField] TextMeshProUGUI _place;     // 왼쪽 아래 "아비도스 · 1구역" (지금은 비워 둬도 됨)
    [SerializeField] SchoolThemeTable _themes;
    [SerializeField] CharacterCatalog _catalog;   // 리더 학교를 찾을 목록 → UiAccent.Current(_catalog, _themes)

    bool _busy;   // 확인 창을 기다리는 중 — 버튼 연타로 창이 두 개 뜨지 않게

    // 힌트: 버튼 4개 AddListener · _resumeLine.color = UiAccent.Current(_catalog, _themes)
    protected override void OnOpen()
    {
    }

    // 힌트: 리스너 4개 Remove
    protected override void OnClose()
    {
    }

    // 힌트: Managers.UI.Close(this)
    void HandleResume()
    {
    }

    // 힌트: Managers.UI.OpenAsync(ScreenId.Settings).Forget() — 같은 Menu 층 위에 쌓임, 닫으면 다시 이 창
    void HandleSettings()
    {
    }

    void HandleTitle() => BackToTitleAsync().Forget();

    void HandleQuit() => QuitAsync().Forget();

    // 힌트 순서
    //   1. if (_busy) return; _busy = true; try { ... } finally { _busy = false; }
    //   2. if (!await Popup.ConfirmAsync(Popup.BackToTitle)) return;
    //   3. GameSession.End()  (저장할지는 세이브 규칙을 따름 — 지금은 자동 저장 없음)
    //   4. await Managers.Transition.ChangeSceneAsync(SceneId.Start, destroyCancellationToken)
    //      전환이 ClearScene으로 이 창을 닫는다 → 직접 Close 안 해도 됨
    async UniTaskVoid BackToTitleAsync()
    {
        await UniTask.CompletedTask;   // 임시 — 본문 쓰면 지움
    }

    // 힌트: _busy 같은 모양 → if (await Popup.ConfirmAsync(Popup.QuitGame)) GameExit.Quit();
    async UniTaskVoid QuitAsync()
    {
        await UniTask.CompletedTask;   // 임시
    }
}
