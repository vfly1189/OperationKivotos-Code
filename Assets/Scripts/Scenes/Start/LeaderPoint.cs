using UnityEngine;

// 슬롯 배경 안 "리더가 서는 자리" 표식 (발밑). 회전은 쓰지 않는다 — 리더는 항상 카메라 쪽을 본다 (SlotLeaderStage).
//  놓는 법: Ctrl+Shift 드래그로 바닥 표면에 붙이기만 하면 된다
public class LeaderPoint : MonoBehaviour
{
#if UNITY_EDITOR
    // Scene 뷰 표시 — 발밑 원
    void OnDrawGizmos()
    {
        UnityEditor.Handles.color = new Color(1f, 0.75f, 0.2f, 1f);
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, 0.4f, 2f);
        UnityEditor.Handles.DrawLine(transform.position, transform.position + Vector3.up * 1.5f, 2f);
    }
#endif
}
