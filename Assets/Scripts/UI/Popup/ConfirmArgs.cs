// 확인 창에 넘길 내용 (C13). 값 묶음이라 struct
//  No가 null이면 버튼 하나짜리 알림 창 (Yes만 보임)
public struct ConfirmArgs
{
    public string Title;   // 34 Bold — "게임 종료"
    public string Label;   // 영문 17 — "QUIT GAME"
    public string Body;    // 22 — 두 줄 이내
    public string Yes;     // 하는 쪽(잉크) — "종료"
    public string No;      // 물러나는 쪽(흰) — "취소". null = 알림

    public ConfirmArgs(string title, string label, string body, string yes, string no = null)
    {
        Title = title;
        Label = label;
        Body = body;
        Yes = yes;
        No = no;
    }
}
