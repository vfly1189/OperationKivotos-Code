using UnityEngine;

// 배경 안 "부원 선택 화면에서 서는 자리" 표식 (발밑). 리더 + 부원 2명, 3개.
//  _order 0 = 리더 (슬롯 화면의 LeaderPoint와 따로 — 셋이 서면 리더도 자리를 옮김)
//         1 = 첫 번째로 고른 부원, 2 = 두 번째. 회전은 쓰지 않는다 — 모두 카메라 쪽을 본다
//  0이 없으면 리더는 LeaderPoint에, 1 · 2가 없으면 MemberSelectStage가 리더 자리 기준으로 대신 계산한다
public class MemberPoint : MonoBehaviour
{
    [SerializeField, Range(0, 2)] int _order = 1;

    public int Order => _order;

#if UNITY_EDITOR
    // Scene 뷰 표시 — 발밑 원 (리더 자리와 색을 다르게)
    void OnDrawGizmos()
    {
        UnityEditor.Handles.color = new Color(0.4f, 0.9f, 0.5f, 1f);
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, 0.35f, 2f);
        UnityEditor.Handles.DrawLine(transform.position, transform.position + Vector3.up * 1.2f, 2f);
        UnityEditor.Handles.Label(transform.position + Vector3.up * 1.3f, _order == 0 ? "L" : _order.ToString());
    }
#endif
}
