using System.Threading;
using Cysharp.Threading.Tasks;

// 공용 팝업 부르는 입구. 부르는 쪽은 await 한 줄로 결과를 받는다:
//   bool ok = await Popup.ConfirmAsync(new ConfirmArgs("게임 종료", "QUIT GAME", "...", "종료", "취소"));
//  UIManager는 "화면을 열고 닫는" 일반 창구로 두고, "결과를 기다린다"는 이 확인 창 전용 약속은 여기서 감싼다
public static class Popup
{
    // 확인 창을 열고 Yes = true / No · ESC · 씬 전환으로 닫힘 = false
    //  힌트 순서
    //   1. UIScreen s = await Managers.UI.OpenAsync(ScreenId.Confirm, token)
    //   2. s as ConfirmScreen이 null이면(로드 실패 · 표에 없음) false
    //   3. return await screen.Show(args)   ← 창이 닫힐 때 결과가 나온다
    //  이미 확인 창이 떠 있으면 OpenAsync가 같은 창을 돌려준다 → Show가 앞 질문을 false로 끝내고 새 질문으로 바꿈 (ConfirmScreen.Show 참고)
    //  본문을 쓰면 async 키워드를 붙이고 아래 임시 return을 지운다
    public static UniTask<bool> ConfirmAsync(ConfirmArgs args, CancellationToken token = default)
    {
        return UniTask.FromResult(false);   // 임시
    }

    // 버튼 하나짜리 알림 — ConfirmAsync(new ConfirmArgs(title, label, body, "확인"))를 기다리기만
    public static UniTask AlertAsync(string title, string label, string body, CancellationToken token = default)
    {
        return UniTask.CompletedTask;   // 임시
    }

    // 자주 쓰는 질문 — 문구를 한 곳에 모아 둔다 (일시정지 · 타이틀이 같이 씀)
    public static ConfirmArgs QuitGame => new ConfirmArgs("게임 종료", "QUIT GAME", "게임을 종료할까요?\n저장하지 않은 진행은 사라져요.", "종료", "취소");
    // slot = 0부터 (화면에는 1부터)
    public static ConfirmArgs DeleteSlot(int slot) => new ConfirmArgs("슬롯 삭제", "DELETE SLOT", $"슬롯 {slot + 1}의 기록을 지울까요?\n지운 기록은 되돌릴 수 없어요.", "삭제", "취소");
    public static ConfirmArgs BackToTitle => new ConfirmArgs("타이틀로", "BACK TO TITLE", "타이틀로 돌아갈까요?\n저장하지 않은 진행은 사라져요.", "이동", "취소");
}
