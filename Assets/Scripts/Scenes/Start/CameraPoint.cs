using UnityEngine;

// 슬롯 배경 안 "카메라 자리" 표식. 배경이 바뀌면 SlotBackdrop이 Main Camera를 이 위치 · 회전으로 옮긴다.
//  - 맵은 원본 위치 그대로, 이 표식만 옮겨서 구도를 잡는다
//  - 잡는 법: 이 오브젝트를 선택 → Scene 뷰에서 원하는 시점 잡기 → Ctrl+Shift+F (GameObject > Align With View)
//  - 렌즈 값(Lens Shift 등)은 Main Camera 쪽 하나를 모든 배경이 같이 쓴다 — 여기는 위치 · 회전만
//  - 구도 두 가지: Leader = 리더 한 명(슬롯 · 리더 선택 화면) / Party = 리더 + 부원 2명(부원 선택 화면)
//    Party 표식이 없는 배경은 Leader 구도에서 뒤로 물러난 자리를 대신 쓴다 (MemberSelectStage)
public enum CameraShot
{
    Leader,
    Party,
}

public class CameraPoint : MonoBehaviour
{
    [SerializeField] CameraShot _shot = CameraShot.Leader;

    public CameraShot Shot => _shot;

    // Scene 뷰 표시 길이(m) — 게임에는 영향 없음
    [SerializeField] float _gizmoDistance = 40f;

#if UNITY_EDITOR
    static readonly float[] Rings = { 5f, 10f, 20f };   // 거리 가늠용 중간 사각형
    readonly Vector3[] _corners = new Vector3[4];

    // Scene 뷰 표시 — Main Camera의 실제 화각 · Lens Shift로 보이는 범위를 _gizmoDistance까지 그린다
    //  (Main Camera가 없으면 세로 30° · 16:9로 대신)
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 1f);
        Gizmos.matrix = transform.localToWorldMatrix;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Gizmos.DrawFrustum(Vector3.zero, 30f, _gizmoDistance, 0.1f, 16f / 9f);
            Gizmos.matrix = Matrix4x4.identity;
            return;
        }

        // 카메라 로컬 기준 모서리 (투영 행렬 기준이라 Lens Shift가 반영된다)
        cam.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), _gizmoDistance, Camera.MonoOrStereoscopicEye.Mono, _corners);
        for (int i = 0; i < 4; i++)
            Gizmos.DrawLine(Vector3.zero, _corners[i]);
        DrawRect(1f);

        foreach (float d in Rings)
            if (d < _gizmoDistance) DrawRect(d / _gizmoDistance);

        Gizmos.matrix = Matrix4x4.identity;
    }

    // 먼 면 사각형을 비율 t만큼 당겨 그린다 (원뿔이라 모서리를 비례로 줄이면 그 거리의 단면)
    void DrawRect(float t)
    {
        for (int i = 0; i < 4; i++)
            Gizmos.DrawLine(_corners[i] * t, _corners[(i + 1) % 4] * t);
    }
#endif
}
