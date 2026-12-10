using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어를 따라가는 카메라 (docs/08_Field F1 결정: Cinemachine).
//  - Cinemachine에 "누구를 따라갈지"만 넘긴다. 구도 · 거리 · 감쇠는 CinemachineCamera 인스펙터에서
//  - 씬마다 하나 (필드 · 던전 · 보스 구도가 다를 수 있다). Main Camera에는 CinemachineBrain
//  - 나중에 컷씬은 Timeline의 Cinemachine Track이 이 카메라 → 컷씬 카메라로 블렌드한다 (이 스크립트는 안 바뀜)
//
//  원신식 회전 (12-07, 유저 결정: 커서 잠금 · 거리 고정 · 건물에 가리면 앞으로 당김)
//  - 카메라 컴포넌트 셋: OrbitalFollow(캐릭터 둘레 구 위를 돎) · RotationComposer(피벗 = 발 위 1.4, 키 1.07인 캐릭터 머리 조금 위를 봄) · Deoccluder(건물에 가리면 당김)
//  - 여기서 하는 일 = 마우스 이동량(Player/Look)을 OrbitalFollow의 가로 · 세로 축 값에 더하기 + 커서 잠금
//  - 이동은 PlayerController가 "카메라가 보는 방향 = W"로 이미 계산한다 → 카메라만 돌면 이동도 따라 돈다
//  - 커서 잠금 = "카메라가 마우스를 쓰는 동안만"
//      잠금 조건 = 게임 입력 켜짐(UI 창이 막지 않음) && Alt 안 누름(Player/FreeCursor) && 창에 포커스
//      그 밖엔 커서를 풀고 회전도 멈춘다. 이 오브젝트가 꺼지거나 사라질 때도 푼다
//  쉽게 말하면: 캐릭터를 가운데 둔 공 표면 위에 카메라를 올려 두고, 마우스로 공을 굴린다
//
//  앵커 (12-09, 대시 때 카메라 떨림 수정 — 원신식 "짐벌")
//  - 카메라는 캐릭터가 아니라 앵커(씬의 빈 오브젝트)를 따라간다. 앵커는 매 LateUpdate 캐릭터 발 위치로 옮겨지되
//      회전은 늘 0 (캐릭터가 숙이거나 돌아도 카메라 중심이 안 흔들림 — OrbitalFollow의 TargetOffset(발 위 1.4)은 대상 로컬 기준이라
//      대상이 숙이면 중심이 같이 앞으로 쏠렸다)
//      세로만 SmoothDamp로 천천히 (턱 · NavMesh 높이 오르내림을 흡수). 가로는 그대로 붙이고 감쇠는 OrbitalFollow 몫
//  - 순서: 캐릭터 이동(Update) → 앵커 이동(여기 LateUpdate) → CinemachineBrain(LateUpdate, 실행 순서 100이라 항상 뒤)
//  쉽게 말하면: 카메라 삼각대를 캐릭터 머리에 붙이지 않고, 캐릭터 옆을 따라 미끄러지는 수평 받침에 올린 것
//
//  조준 카메라 (12-10, 배그식 견착 · docs/09_Combat 6-1 · 구도 값은 AimCamera 인스펙터)
//  - 가상 카메라를 하나 더(AimCamera) 두고, 우클릭 동안만 Priority를 평시보다 높인다 → 전환(블렌드)은 CinemachineBrain 몫
//  - AimCamera = CinemachineThirdPersonFollow(어깨 뒤 고정 리그). 따라가는 대상은 앵커가 아니라 조준 받침(_aimTarget)
//      조준 받침 = 앵커 위 _aimHeight 높이, 회전 = (pitch, yaw). 리그가 이 회전을 그대로 따라 돈다
//      → 마우스 좌우 = 리그 전체가 캐릭터 축으로 돎(몸도 같이 돎, PlayerController) · 위아래 = 어깨 뒤 한 점에서 고개만 듦
//      → 카메라 정면 = (pitch, yaw) 그대로라 크로스헤어 방향 = 마우스 방향 (OrbitalFollow식 Pan 보정 필요 없음)
//  - 회전값의 원본은 여기 _yaw · _pitch 하나. 평시 카메라 축(H · V)과 조준 받침 회전 둘 다 매 프레임 이 값에서 만든다
//      이유: 두 카메라가 같은 방향을 들고 있어야 전환 순간 화면이 튀지 않는다 (같은 나침반, 서 있는 자리만 다름)
//      세로 범위만 다르다 — 평시 = OrbitalFollow 범위(−10 ~ 70), 조준 = _aimPitchRange(위로 더 볼 수 있게).
//      조준을 풀면 _pitch를 평시 범위로 다시 자른다
//  쉽게 말하면: 촬영 기사 둘이 나침반 하나를 같이 보고, 감독이 우클릭 동안 어깨에 카메라를 얹은 기사 화면을 내보낸다
public class PlayerCamera : MonoBehaviour
{
    [SerializeField] CinemachineCamera _camera;
    [SerializeField] CinemachineOrbitalFollow _orbit;
    [SerializeField] Transform _anchor;                                  // 씬 최상위 빈 오브젝트 (카메라 · 캐릭터 자식이면 안 됨)
    [SerializeField] Vector2 _sensitivity = new Vector2(0.12f, 0.08f);   // 마우스 1픽셀당 회전(도) — 가로 · 세로
    [SerializeField] float _verticalSmoothTime = 0.15f;                  // 앵커 세로 따라가기 (초)

    [Header("Aim")]
    [SerializeField] CinemachineCamera _aimCamera;                       // 씬의 AimCamera (ThirdPersonFollow — 어깨 · 거리 값은 그 인스펙터에)
    [SerializeField] Transform _aimTarget;                               // 조준 받침 — 씬 최상위 빈 오브젝트. AimCamera가 따라가는 대상
    [SerializeField] float _aimHeight = 0.6f;                            // 조준 받침 높이 (발 위, 키 1.07 캐릭터의 어깨 근처)
    [SerializeField] Vector2 _aimPitchRange = new Vector2(-35f, 60f);    // 조준 중 세로 범위 (음수 = 올려다봄)
    [SerializeField] float _aimSensitivityScale = 0.75f;                 // 조준 중 감도 배율 (FOV 60 → 45로 좁아진 만큼)
    [SerializeField] int _aimPriority = 10;                              // 조준 중 Priority (평시 _camera = 0보다 높게)
    [SerializeField] int _idlePriority = -1;                             // 평소 Priority (평시보다 낮게 → Brain이 고르지 않음)

    Party _party;
    Transform _target;               // 지금 따라가는 캐릭터
    float _anchorVelocityY;          // SmoothDamp 상태
    InputAction _lookAction;         // Player/Look (마우스 이동량, 픽셀)
    InputAction _freeCursorAction;   // Player/FreeCursor (왼쪽 Alt — 누르는 동안 커서 보임)
    bool _rotating;                  // 지금 커서를 잠그고 회전 중인가
    bool _aiming;                    // 지금 조준 카메라가 켜져 있나
    float _yaw;                      // 가로 회전(도) — 0 = 월드 +Z를 봄. 두 카메라 공통 원본
    float _pitch;                    // 세로 회전(도) — 양수 = 내려다봄. 두 카메라 공통 원본

    public bool IsAiming => _aiming;
    public float Pitch => _pitch;    // 양수 = 내려다봄 — 조준 중 상체를 숙이고 드는 값

    // 조준 중 몸이 볼 방향 (땅 위, 길이 1) = 크로스헤어가 있는 가로 방향
    public Vector3 AimForward => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;

    // 조준 켜기 · 끄기 — PlayerController가 매 프레임 우클릭 상태를 넘긴다 (바뀔 때만 일한다)
    //  조준을 풀 때 세로를 평시 범위로 자른다 — 조준 중 −35°까지 올려다봤어도 평시 카메라는 −10°가 한계
    public void SetAiming(bool aiming)
    {
        if (_aiming == aiming) return;
        _aiming = aiming;

        if (!aiming)
        {
            _pitch = ClampPitch(_pitch);
            ApplyAngles();
        }

        _aimCamera.Priority.Value = aiming ? _aimPriority : _idlePriority;
    }

    // _yaw · _pitch → 평시 카메라 축 (조준 받침 회전은 LateUpdate에서 위치와 같이)
    void ApplyAngles()
    {
        _orbit.HorizontalAxis.Value = _yaw;
        Vector2 range = _orbit.VerticalAxis.Range;
        _orbit.VerticalAxis.Value = Mathf.Clamp(_pitch, range.x, range.y);
    }

    float ClampPitch(float pitch)
    {
        Vector2 range = _aiming ? _aimPitchRange : _orbit.VerticalAxis.Range;
        return Mathf.Clamp(pitch, range.x, range.y);
    }

    void Awake()
    {
        InputSystem_Actions.PlayerActions player = Managers.Input.Player;
        _lookAction = player.Look;
        _freeCursorAction = player.FreeCursor;

        // 씬에 저장된 평시 카메라 축 값에서 시작
        _yaw = _orbit.HorizontalAxis.Value;
        _pitch = _orbit.VerticalAxis.Value;
    }

    void Update()
    {
        bool rotate = Managers.Input.GameInputEnabled && !_freeCursorAction.IsPressed() && Application.isFocused;
        if(rotate != _rotating)
        {
            SetCursorLocked(rotate);

            // 잠금이 바뀐 프레임의 이동량은 버린다 — 커서가 화면 가운데로 옮겨지며 큰 값이 한 번 튄다
            return;
        }

        if(!rotate)
        {
            return;
        }

        Vector2 delta = _lookAction.ReadValue<Vector2>();
        Vector2 sensitivity = _aiming ? _sensitivity * _aimSensitivityScale : _sensitivity;
        _yaw = WrapAngle(_yaw + delta.x * sensitivity.x);

        // 마우스를 위로 = 위를 봄 → 세로 값에서 뺀다 (평시: 카메라가 아래로 내려가 올려다봄 · 조준: 고개를 듦)
        _pitch = ClampPitch(_pitch - delta.y * sensitivity.y);

        ApplyAngles();
    }

    void LateUpdate()
    {
        if (_target == null) return;

        Vector3 p = _target.position;
        float y = Mathf.SmoothDamp(_anchor.position.y, p.y, ref _anchorVelocityY, _verticalSmoothTime);
        _anchor.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.identity);
        PlaceAimTarget();
    }

    // 조준 받침 = 앵커 위 _aimHeight, 회전 (pitch, yaw). 조준 중이 아니어도 매 프레임 — 전환 순간 블렌드 출발점이 최신이게
    void PlaceAimTarget()
    {
        _aimTarget.SetPositionAndRotation(
            _anchor.position + Vector3.up * _aimHeight,
            Quaternion.Euler(_pitch, _yaw, 0f));
    }

    void SetCursorLocked(bool locked)
    {
        _rotating = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    static float WrapAngle(float degrees)
    {
        return Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }

    public void Bind(Party party)
    {
        Unbind();

        _party = party;
        _party.ActiveChanged += OnActiveChanged;
        Follow(_party.Active, true);
    }

    // 조준도 끈다 — 씬을 떠날 때 조준 카메라가 켜진 채 남지 않게
    public void Unbind()
    {
        if(_party != null) _party.ActiveChanged -= OnActiveChanged;
        _party = null;
        _target = null;
        SetAiming(false);
    }

    // snap = 감쇠 없이 바로 그 자리로. 스폰 직후에 안 하면 카메라가 맵 원점에서 날아온다
    //  교체는 snap 안 함 — 새 캐릭터가 같은 자리에 서므로 거의 안 움직이고, 움직여도 감쇠로 부드럽게
    //  snap 때는 카메라를 캐릭터 등 뒤로 돌려 둔다 — 가로 축 0 = 월드 +Z를 보는 자리 → 값 = 캐릭터가 보는 방향(도)
    //  앵커를 쓰므로 Cinemachine에는 앵커를 넘기고, 캐릭터는 _target으로만 기억한다
    //  snap 때 앵커도 캐릭터 자리로 바로 옮긴다 (세로 감쇠가 워프 높이차를 천천히 따라가지 않게)
    //  조준 카메라는 조준 받침을 따라간다. snap이면 받침도 바로 옮기고 감쇠를 끊는다
    void Follow(Character target, bool snap)
    {
        _target = target != null ? target.transform : null;
        _camera.Follow = _target != null ? _anchor : null;
        _aimCamera.Follow = _target != null ? _aimTarget : null;

        if (snap)
        {
            if(_target != null)
            {
                _yaw = WrapAngle(_target.eulerAngles.y);
                ApplyAngles();
                _anchor.SetPositionAndRotation(_target.position, Quaternion.identity);
                _anchorVelocityY = 0f;
                PlaceAimTarget();
            }

            _camera.PreviousStateIsValid = false;
            _aimCamera.PreviousStateIsValid = false;
        }
    }

    void OnActiveChanged(Character prev, Character next)
    {
        Follow(next, false);
    }

    // 씬이 내려가거나 꺼질 때 커서를 돌려준다 — 잠긴 채 Start 화면으로 가면 버튼을 못 누른다
    //  조준도 같이 푼다 (이 오브젝트가 꺼지면 PlayerController가 우클릭을 넘겨도 받을 곳이 없다)
    void OnDisable()
    {
        SetCursorLocked(false);
        SetAiming(false);
    }

    void OnDestroy()
    {
        Unbind();
    }
}
