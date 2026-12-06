using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ◀ 값 ▶ 고르기 (C17, 420×56). 드롭다운 대신 — 펼침 목록 · 스크롤이 필요 없어서 부품이 하나 줄어든다
//  끝에 닿으면 그쪽 화살표를 흐리게(Dash색) + 못 누르게. 돌아가며 넘기기(wrap)는 안 한다
public class OptionStepper : MonoBehaviour
{
    [SerializeField] Button _prev;
    [SerializeField] Button _next;
    [SerializeField] TextMeshProUGUI _prevText;   // ◀ 글자 (흐림 색 바꾸려고)
    [SerializeField] TextMeshProUGUI _nextText;
    [SerializeField] TextMeshProUGUI _value;

    IReadOnlyList<string> _options;
    int _index;

    public event Action<int> Changed;   // 새 번호

    // 힌트: _prev → HandlePrev, _next → HandleNext (Add / Remove)
    void OnEnable()
    {
    }

    void OnDisable()
    {
    }

    // 선택지 바꾸기 (해상도 목록처럼 런타임에 정해지는 것)
    //  힌트: _options = options → SetIndex(Mathf.Clamp(_index, 0, options.Count - 1))
    public void SetOptions(IReadOnlyList<string> options)
    {
    }

    // 이벤트 없이 표시만
    //  힌트: _index = index → _value.text = _options[index] → 화살표 상태 (index == 0이면 ◀ 흐림 · interactable 끔)
    public void SetIndex(int index)
    {
    }

    void HandlePrev() => Step(-1);
    void HandleNext() => Step(+1);

    // 힌트: 새 번호가 범위 밖이면 return → SetIndex(새 번호) → Changed?.Invoke(_index)
    void Step(int delta)
    {
    }
}
