using UnityEngine;
using UnityEngine.UI;

// 타이틀 슬라이드 순번 표시 — 지금 장만 길고 흰색, 나머지는 짧고 반투명.
//  점 개수 = 씬에 놓은 Image 수 (슬라이드 수와 맞춰 둔다)
public class SlideDots : MonoBehaviour
{
    [SerializeField] TitleSlideShow _show;
    [SerializeField] Image[] _dots;
    [SerializeField] float _onWidth = 48f;
    [SerializeField] float _offWidth = 26f;
    [SerializeField] Color _onColor = Color.white;
    [SerializeField] Color _offColor = new Color(1f, 1f, 1f, 0.5f);

    // 켜질 때 슬라이드쇼를 구독하고 지금 장으로 맞춘다
    void OnEnable()
    {
        if (_show == null) return;
        _show.SlideChanged += Show;
        Show(_show.Current);
    }

    void OnDisable()
    {
        if (_show != null) _show.SlideChanged -= Show;
    }

    // index 점만 길고 밝게
    void Show(int index)
    {
        for (int i = 0; i < _dots.Length; i++)
        {
            bool on = i == index;
            _dots[i].color = on ? _onColor : _offColor;
            RectTransform rt = _dots[i].rectTransform;
            rt.sizeDelta = new Vector2(on ? _onWidth : _offWidth, rt.sizeDelta.y);
        }
    }
}
