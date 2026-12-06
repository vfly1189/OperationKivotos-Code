using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 부원 선택 화면의 후보 카드 하나. 카드 템플릿 프리팹의 루트에 붙인다.
//  모양 · 배치는 프리팹. 여기는 데이터(초상화 · 이름 · 학교 · 추천)와 상태(순번 · 흐림)만 바꾼다
//  클릭은 화면(StartMemberScreen)이 Button에 직접 붙인다
public class MemberCardView : MonoBehaviour
{
    [SerializeField] Button _button;
    [SerializeField] Image _portrait;
    [SerializeField] TMP_Text _name;
    [SerializeField] TMP_Text _school;
    [SerializeField] Image _ring;          // 고른 카드 — 리더 학교색 테두리 (카드 바깥 4px)
    [SerializeField] GameObject _badge;    // 고른 순번 동그라미
    [SerializeField] TMP_Text _order;
    [SerializeField] GameObject _recommended;   // "추천" 칩
    [SerializeField] CanvasGroup _group;

    public Button Button => _button;

    public void Bind(string displayName, Sprite portrait, string schoolName, bool recommended)
    {
        _name.text = displayName;
        _portrait.sprite = portrait;
        _portrait.enabled = portrait != null;
        _school.text = schoolName ?? "";
        _recommended.SetActive(recommended);
    }

    // order = 고른 순번(0부터), -1 = 안 고름. dimmed = 자리가 다 차서 못 고름
    public void SetState(int order, bool dimmed, Color accent, float dimAlpha)
    {
        bool picked = order >= 0;
        _ring.gameObject.SetActive(picked);
        _ring.color = accent;
        _badge.SetActive(picked);
        if (picked) _order.text = (order + 1).ToString();
        _group.alpha = dimmed ? dimAlpha : 1f;
    }
}
