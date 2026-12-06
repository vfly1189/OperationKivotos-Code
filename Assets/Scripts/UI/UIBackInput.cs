using UnityEngine;
using UnityEngine.InputSystem;

// ESC 이음새 (입력 매니저가 생기면 그리로 옮긴다). Boot 씬 @Managers에 붙인다
//  ESC 한 번의 뜻 = "맨 위 창 하나 닫기, 닫을 창이 없으면 씬에게 물어보기"
//   Managers.UI.Back() true  → 창 하나 닫음, 끝
//   Managers.UI.Back() false → 지금 씬의 OnBack() (게임 = 일시정지 열기 / Start = 한 칸 뒤로 · 타이틀이면 종료 확인)
//  확인 창도 CloseOnBack = true(ESC = 취소)라서, false는 "정말 창이 없음"일 때만 나온다
public class UIBackInput : MonoBehaviour
{
    // 힌트 순서
    //   1. Keyboard.current가 null이면 return (키보드 없음)
    //   2. Keyboard.current.escapeKey.wasPressedThisFrame이 아니면 return
    //   3. 전환 중이면 무시 — Managers.Transition.IsChanging
    //   4. if (Managers.UI.Back()) return;
    //   5. Managers.Transition.CurrentScene?.OnBack()  (UnityEngine.Object라 ?. 대신 != null 비교)
    void Update()
    {
    }
}
