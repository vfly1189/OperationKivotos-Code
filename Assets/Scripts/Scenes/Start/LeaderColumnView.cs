using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 리더 선택 화면의 열 하나 = 위 3D 사선 칸 + 아래 추천 부원 카드. 열 템플릿 프리팹의 루트에 붙인다.
//  모양 · 배치는 프리팹. 여기는 데이터(학교 그림 · 이름 · 초상화)와 상태(선택 · 흐림)만 바꾼다
//  클릭은 화면(StartLeaderScreen)이 Button에 직접 붙인다
public class LeaderColumnView : MonoBehaviour
{
    [Serializable]
    struct Face
    {
        public Image Portrait;
        public TMP_Text Name;
    }

    [Header("칸")]
    [SerializeField] Button _button;          // 칸 전체 (사선 밖은 안 눌림)
    [SerializeField] RawImage _view;          // 3D 칸 (MaskedPanel 머티리얼)
    [SerializeField] Image _ring;             // 고른 칸 — 학교색 테두리
    [SerializeField] GameObject _dim;         // 다른 칸을 골랐을 때 — 흐린 덮개
    [SerializeField] Image _band;             // 왼쪽 학교 띠
    [SerializeField] Image _icon;             // 흰 학교 아이콘
    [SerializeField] TMP_Text _number;        // 01
    [SerializeField] TMP_Text _name;
    [SerializeField] Image _schoolName;       // 학교 글자 그림

    [Header("카드")]
    [SerializeField] CanvasGroup _card;
    [SerializeField] Image _cardSelected;     // 위쪽 학교색 줄
    [SerializeField] Image _cardDot;
    [SerializeField] Face[] _members = new Face[StartingRoster.MemberCount];

    public Button Button => _button;
    public RectTransform Rect => (RectTransform)transform;

    // 학교 그림 · 색 — 학교가 없으면 그림은 비우고 기본색
    public void Bind(int number, string displayName, Color accent, Sprite band, Sprite icon, Sprite schoolName)
    {
        _number.text = number.ToString("00");
        _name.text = displayName;
        SetSprite(_band, band);
        SetSprite(_icon, icon);
        SetSprite(_schoolName, schoolName);

        _ring.color = accent;
        _cardSelected.color = accent;
        _cardDot.color = accent;
    }

    // 추천 부원 한 칸. portrait == null이면 초상화 칸을 숨김
    public void SetMember(int slot, string displayName, Sprite portrait)
    {
        if (slot < 0 || slot >= _members.Length) return;
        Face face = _members[slot];
        face.Name.text = displayName ?? "";
        SetSprite(face.Portrait, portrait);
    }

    public void SetTexture(Texture texture) => _view.texture = texture;

    // 선택 = 테두리 + 카드 줄 / 흐림 = 덮개 + 카드 투명도
    public void SetState(bool selected, bool dimmed, float dimCardAlpha)
    {
        _ring.gameObject.SetActive(selected);
        _cardSelected.gameObject.SetActive(selected);
        _dim.SetActive(dimmed);
        _card.alpha = dimmed ? dimCardAlpha : 1f;
    }

    static void SetSprite(Image image, Sprite sprite)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.enabled = sprite != null;
    }
}
