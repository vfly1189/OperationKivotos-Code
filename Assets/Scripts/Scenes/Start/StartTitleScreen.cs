using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// 타이틀 화면 (HUD). 슬라이드쇼 · 로고 · 설정 · 종료 아이콘 · TAP TO START.
//  화면 전체를 덮는 투명 버튼 하나로 "아무 데나 누르면 시작".
//  타이틀 보이스는 StartScene이 맡는다
public class StartTitleScreen : UIScreen
{
    [SerializeField] Button _tapArea;         // 화면 전체 버튼
    [FormerlySerializedAs("_soundButton")]

    [SerializeField] Button _settingsButton;  // 톱니 — 설정 창 (예전 사운드 버튼 자리를 그대로 씀)

    [SerializeField] Button _quitButton;      // 전원 — 종료 확인

    public event Action TapToStart;

    // 열 때 리스너를 붙이고 닫을 때 뗀다 — 다시 열어도 두 번 붙지 않게
    protected override void OnOpen()
    {
        _tapArea.onClick.AddListener(HandleTap);
        // 힌트: _settingsButton → HandleSettings, _quitButton → HandleQuit (null 확인은 위와 같은 모양)
    }

    protected override void OnClose()
    {
        _tapArea.onClick.RemoveListener(HandleTap);
        // 힌트: 위에서 붙인 두 개 떼기
    }

    void HandleTap()
    {
        TapToStart?.Invoke();
    }

    // 힌트: Managers.UI.OpenAsync(ScreenId.Settings).Forget()
    //  Settings는 Menu 층 = 열려 있는 동안 HUD(이 타이틀)가 숨고 시간이 멈춘다 → 슬라이드쇼도 같이 멈춤
    void HandleSettings()
    {
    }

    // 힌트: QuitAsync().Forget()
    void HandleQuit()
    {
    }

    // 힌트: if (await Popup.ConfirmAsync(Popup.QuitGame)) GameExit.Quit();
    //  StartScene.OnBack(타이틀에서 ESC)도 같은 일을 한다 → 공용으로 쓰려면 public으로 열거나 StartScene이 직접 Popup을 부른다
    async Cysharp.Threading.Tasks.UniTaskVoid QuitAsync()
    {
        await Cysharp.Threading.Tasks.UniTask.CompletedTask;   // 임시
    }
}
