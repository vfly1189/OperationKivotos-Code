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
    [SerializeField] CharacterCatalog _catalog;   // 리더 학교를 찾을 목록 → UiAccent.Current(_catalog, _themes)

    UniTaskCompletionSource<bool> _result;    // null = 기다리는 질문 없음

    // 내용 채우고 결과 기다리기 (Popup.ConfirmAsync가 부른다)
    //  앞 질문이 남아 있으면 false로 끝낸다 — 기다리던 쪽이 영원히 멈추지 않게
    public UniTask<bool> Show(ConfirmArgs args)
    {
        _result?.TrySetResult(false);

        _result = new UniTaskCompletionSource<bool>();

        _title.text = args.Title;
        _label.text = args.Label;
        _body.text = args.Body;
        _yesText.text = args.Yes;
        _noText.text = args.No;

        _no.gameObject.SetActive(args.No != null);

        return _result.Task; 
    }

    protected override void OnOpen()
    {
        _yes.onClick.AddListener(HandleYes);
        _no.onClick.AddListener(HandleNo);

        _accentBand.color = UiAccent.Current(_catalog, _themes);
        _yesLine.color = UiAccent.Current(_catalog, _themes);
    }

    // TrySet = 이미 정해졌으면(버튼으로 true) 아무 일도 안 함 → 순서 걱정 없음
    protected override void OnClose()
    {
        _yes.onClick.RemoveAllListeners();
        _no.onClick.RemoveAllListeners();

        _result?.TrySetResult(false);
        _result = null;
    }

    // 결과를 먼저 정하고 닫는다 — 반대로 하면 OnClose가 먼저 false로 정해 버림
    void HandleYes()
    {
        _result.TrySetResult(true);
        Managers.UI.Close(this);
    }

    // false는 OnClose가 정한다 (ESC · 씬 전환과 같은 길)
    void HandleNo()
    {
        Managers.UI.Close(this);
    }
}
