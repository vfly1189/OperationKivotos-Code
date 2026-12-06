using UnityEngine;

// 설정 탭 하나의 내용. SettingsScreen이 탭을 바꿀 때 켜고 끈다
//  조작 탭(키 안내)은 보기만 해서 이 기본 클래스를 그대로 붙인다 (할 일 없음)
//  나머지 탭은 상속해서 채운다: 열릴 때 현재 값 그리기 · 위젯 이벤트 → Managers 값 바꾸기 · 기본값
public class SettingsPanel : MonoBehaviour
{
    // 창이 열릴 때 한 번 — 위젯 이벤트 구독 (Changed += ...)
    public virtual void Bind() { }

    // 창이 닫힐 때 — 구독 해제
    public virtual void Unbind() { }

    // 지금 값을 위젯에 그리기 (이벤트 없이 SetValue / SetIndex)
    public virtual void Refresh() { }

    // "기본값으로" — 이 탭 값만 기본으로 (그 뒤 Refresh)
    public virtual void ResetToDefault() { }
}
