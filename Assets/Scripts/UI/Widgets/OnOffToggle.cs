using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 켜기 / 끄기 두 칸 (C16, 132×48 · 11°). 고른 칸 = 잉크 면 + 흰 글 / 다른 칸 = Soft 면 + Line 테두리 + Sub 글
//  UGUI Toggle을 안 쓴 이유: 모양이 "두 칸 중 하나"라서 버튼 두 개가 더 그대로 보인다
public class OnOffToggle : MonoBehaviour
{
    [SerializeField] Button _on;
    [SerializeField] Image _onFill;
    [SerializeField] Image _onLine;
    [SerializeField] TextMeshProUGUI _onText;
    [SerializeField] Button _off;
    [SerializeField] Image _offFill;
    [SerializeField] Image _offLine;
    [SerializeField] TextMeshProUGUI _offText;

    bool _value;

    public event Action<bool> Changed;

    // 힌트: _on.onClick.AddListener(() => Pick(true)) 대신 메서드 두 개(HandleOn · HandleOff)로 — Remove할 수 있게
    void OnEnable()
    {
    }

    void OnDisable()
    {
    }

    // 이벤트 없이 표시만 (힌트: _value = v → Draw())
    public void SetValue(bool v)
    {
    }

    void HandleOn() => Pick(true);
    void HandleOff() => Pick(false);

    // 힌트: 같으면 return → _value = v → Draw() → Changed?.Invoke(v)
    void Pick(bool v)
    {
    }

    // 힌트: 고른 쪽 = fill Ink · line 끔 · 글 흰색 / 다른 쪽 = fill Soft(#F4F7FA) · line 켬(Line색) · 글 Sub
    //  색 상수는 SlantTab처럼 맨 위에 static readonly로
    void Draw()
    {
    }
}
