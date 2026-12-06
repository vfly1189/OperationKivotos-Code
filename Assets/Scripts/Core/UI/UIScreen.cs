using UnityEngine;

// 화면 하나의 베이스. 화면 프리팹(또는 씬의 HUD)의 루트에 붙인다.
//  MVP의 View 겸 Presenter 자리 — 실제 화면은 이걸 상속해서 콜백 4개를 채운다.
//
//  계약:
//   - 콜백 4개는 UIManager만 부른다. 화면이 스스로 SetActive · 다른 화면 열기를 하지 않는다
//     (다른 화면이 필요하면 Managers.UI.OpenAsync, 자기를 닫으려면 Managers.UI.Close(this))
//   - 생명주기: Hidden → OnOpen → OnActivate ⇄ OnDeactivate → OnClose → Hidden (→ Destroy 정책이면 파괴)
public abstract class UIScreen : MonoBehaviour
{
    [SerializeField] ScreenId _id;   // 프리팹 · HUD 자신이 누구인지. UIManager가 표와 맞는지 확인한다

    public ScreenId Id => _id;

    // UIManager가 열 때 정해 주는 값 (표 한 줄 또는 HUD 기본값)
    internal UILayer Layer { get; set; }
    internal InputMode InputMode { get; set; }
    internal CachePolicy Cache { get; set; }
    internal bool CloseOnBack { get; set; }

    internal bool IsOpen { get; private set; }     // OnOpen ~ OnClose 사이
    internal bool IsActive { get; private set; }   // 맨 위라서 입력을 받는 중

    // 화면이 채우는 콜백
    protected virtual void OnOpen() { }         // 보이기 직전. 데이터 받아 그리기 · 구독
    protected virtual void OnActivate() { }     // 맨 위가 됨 (처음 열릴 때 + 위 창이 닫혀서 다시 맨 위)
    protected virtual void OnDeactivate() { }   // 다른 창이 위에 덮음 (보이긴 함)
    protected virtual void OnClose() { }        // 숨기기 직전. 구독 해제

    // UIManager만 부르는 입구
    //  internal = Kivotos.Core 밖(게임 화면 코드)에선 안 보임 → 화면이 자기 생명주기를 직접 못 돌림

    // OnOpen을 켜기 전에 부른다 (풀의 OnSpawn과 같은 이유: 그려지기 전에 값 세팅)
    internal void Open()
    {
        if (IsOpen) return;   // 두 번 열기 방지
        IsOpen = true;
        OnOpen();
        gameObject.SetActive(true);
    }

    internal void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        OnActivate();
    }

    internal void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        OnDeactivate();
    }

    // 맨 위였다면 비활성 콜백부터 (순서 보장: Deactivate → Close) → 끄기
    internal void Close()
    {
        if (!IsOpen) return;

        Deactivate();
        OnClose();
        IsOpen = false;
        gameObject.SetActive(false);
    }
}
