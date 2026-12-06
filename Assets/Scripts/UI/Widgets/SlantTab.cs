using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 사선 탭 · 메뉴 막대의 "고름 / 안 고름" 모양 (C20 설정 탭). 클릭은 화면이 _button에 붙인다
//  고름   = 잉크 면 + 흰 글 + 영문 #9FB2CC + 아래 5px 학교색 줄, 테두리 숨김
//  안 고름 = 흰 90% 면 + 잉크 글 + 영문 Sub + Line 1px 테두리
//  색은 코드에 상수로 — 컨셉 문서 3장 값과 같아야 한다 (바꾸면 둘 다)
public class SlantTab : MonoBehaviour
{
    [SerializeField] Button _button;
    [SerializeField] Image _fill;
    [SerializeField] Image _outline;
    [SerializeField] Image _accentLine;
    [SerializeField] TextMeshProUGUI _name;
    [SerializeField] TextMeshProUGUI _label;

    static readonly Color Ink = new Color32(0x14, 0x21, 0x3D, 0xFF);
    static readonly Color Sub = new Color32(0x6B, 0x7A, 0x90, 0xFF);
    static readonly Color OnInkSub = new Color32(0x9F, 0xB2, 0xCC, 0xFF);
    static readonly Color White90 = new Color(1f, 1f, 1f, 0.9f);

    public Button Button => _button;

    // 힌트: selected에 따라 _fill.color(Ink / White90) · _name.color(white / Ink) · _label.color(OnInkSub / Sub)
    //       · _outline.enabled = !selected · _accentLine.enabled = selected · _accentLine.color = accent
    //  즉시 바뀐다 (트윈 없음)
    public void SetSelected(bool selected, Color accent)
    {
    }
}
