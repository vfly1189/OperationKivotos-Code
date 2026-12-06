using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 공용 확인 창 (C13 · Modal 층 · UITable: Confirm / Destroy / CloseOnBack = true)
//  결과는 UniTaskCompletionSource로 돌려준다 — 버튼을 누르거나 닫히면 한 번만 정해짐
//  닫히는 길이 여러 개라도(버튼 · ESC(UIManager.Back) · 씬 전환(ClearScene)) 전부 OnClose를 지난다
//   → "결과가 아직 없으면 false"를 OnClose 한 곳에서 처리하면 빠지는 길이 없다
public class ConfirmScreen : UIScreen
{
    [SerializeField] TextMeshProUGUI _title;
    [SerializeField] TextMeshProUGUI _label;
    [SerializeField] TextMeshProUGUI _body;
    [SerializeField] Button _yes;
    [SerializeField] TextMeshProUGUI _yesText;
    [SerializeField] Button _no;              // 알림이면 숨김
    [SerializeField] TextMeshProUGUI _noText;
    [SerializeField] Image _accentBand;       // 왼쪽 5px 학교색 줄
    [SerializeField] Image _yesLine;          // Yes 버튼 아래 4px 학교색 줄
    [SerializeField] SchoolThemeTable _themes;

    UniTaskCompletionSource<bool> _result;    // null = 기다리는 질문 없음

    // 내용 채우고 결과 기다리기 (Popup.ConfirmAsync가 부른다)
    //  힌트 순서
    //   1. 앞 질문이 남아 있으면 _result.TrySetResult(false) — 기다리던 쪽이 영원히 멈추지 않게
    //   2. _result = new UniTaskCompletionSource<bool>()
    //   3. 글 채우기: _title.text = args.Title ...  /  _no.gameObject.SetActive(args.No != null)
    //   4. return _result.Task
    public UniTask<bool> Show(ConfirmArgs args)
    {
        return UniTask.FromResult(false);   // 임시
    }

    // 힌트: _yes.onClick.AddListener(HandleYes) · _no도 · 학교색 = UiAccent.Current(_themes) → _accentBand.color · _yesLine.color
    protected override void OnOpen()
    {
    }

    // 힌트: 리스너 떼기 → _result?.TrySetResult(false) → _result = null
    //  TrySet = 이미 정해졌으면(버튼으로 true) 아무 일도 안 함 → 순서 걱정 없음
    protected override void OnClose()
    {
    }

    // 힌트: 결과를 먼저 정하고(TrySetResult(true)) 그다음 Managers.UI.Close(this)
    //  반대로 하면 OnClose가 먼저 false로 정해 버린다
    void HandleYes()
    {
    }

    // 힌트: Managers.UI.Close(this) 만 — false는 OnClose가 정함 (ESC와 같은 길)
    void HandleNo()
    {
    }
}
