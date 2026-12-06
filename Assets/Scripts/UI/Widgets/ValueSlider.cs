using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 슬라이더 한 줄 (C15). 안쪽은 0~1, 보이는 숫자는 0~100 정수
//  UGUI Slider(minValue 0 · maxValue 1 · wholeNumbers 끔)를 그대로 쓰고 숫자 글만 붙인다
//  손잡이 = 11° 사선 24×40, 채운 쪽 = Ink 4px, 빈 쪽 = Line 4px (빌더가 지음)
public class ValueSlider : MonoBehaviour
{
    [SerializeField] Slider _slider;
    [SerializeField] TextMeshProUGUI _value;

    public event Action<float> Changed;   // 사용자가 움직였을 때만 (SetValue로는 안 옴)

    // 힌트: _slider.onValueChanged.AddListener(HandleChanged)  / OnDisable에서 Remove
    void OnEnable()
    {
    }

    void OnDisable()
    {
    }

    // 코드가 값을 넣을 때 — 이벤트 없이 (설정 창이 열릴 때 현재 값 그리기)
    //  힌트: _slider.SetValueWithoutNotify(v) → UpdateLabel(v)
    public void SetValue(float v)
    {
    }

    // 힌트: UpdateLabel(v) → Changed?.Invoke(v)
    void HandleChanged(float v)
    {
    }

    // 힌트: _value.text = Mathf.RoundToInt(v * 100).ToString()
    void UpdateLabel(float v)
    {
    }
}
