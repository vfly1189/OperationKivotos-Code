using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 토스트 한 줄의 모양 (흰 사선 막대 + 왼쪽 학교색 줄 + 아이콘 + 글). ToastStack이 돌려 쓴다
//  폭은 글 길이에 맞춰 늘어난다 — 루트의 ContentSizeFitter(가로 Preferred) + HorizontalLayoutGroup (빌더가 붙임)
public class ToastItem : MonoBehaviour
{
    [SerializeField] Image _icon;
    [SerializeField] TextMeshProUGUI _text;

    float _remain;   // 남은 시간(초). 0 이하 = 꺼짐

    public bool IsShown => gameObject.activeSelf;

    // 힌트: _text.text = text · _icon.sprite = icon · _remain = seconds · gameObject.SetActive(true)
    public void Set(string text, Sprite icon, float seconds)
    {
    }

    // 다른 줄의 내용 · 남은 시간을 그대로 가져온다 (한 칸 밀기). 상대가 꺼져 있으면 나도 끈다
    //  힌트: if (!other.IsShown) { Hide(); return; } → Set(other._text.text, other._icon.sprite, other._remain)
    public void CopyFrom(ToastItem other)
    {
    }

    // 시간이 다 됐으면 true
    //  힌트: _remain -= dt; return _remain <= 0f;
    public bool Tick(float dt)
    {
        return false;
    }

    // 힌트: _remain = 0 · gameObject.SetActive(false)
    public void Hide()
    {
    }
}
