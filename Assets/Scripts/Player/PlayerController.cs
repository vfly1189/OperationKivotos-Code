using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어의 "조종" — 입력을 읽어 지금 캐릭터(몸)에 명령한다 (docs/08_Field F1). 콘텐츠 씬마다 하나 배치 (필드 · 던전)
//  - 캐릭터는 입력을 모른다. 교체 = 조종 대상만 바꾸기(Possess) → 입력 코드는 여기 한 곳
//  - 입력은 Managers.Input.Player(생성 클래스)에서 빌려 읽는다. 켜고 끄기도 InputManager 몫
//    (씬에 입력 에셋 참조를 두지 않는다 — 번들이 에셋을 복사해 가서 다른 객체가 된다. Field_F1 9절)
//    (창이 열려 게임 맵이 꺼지면 ReadValue = 0, WasPressedThisFrame = false → 여기서 따로 막지 않는다)
//  - 씬 소속이고 파티는 Boot 소속 → 이벤트 구독을 씬이 내려가기 전에 반드시 끊는다 (Unbind · OnDestroy)
public class PlayerController : MonoBehaviour
{
    [SerializeField] Transform _view;   // 이동 기준 = 이 카메라가 보는 방향 (화면 위 = W)
    [SerializeField] PlayerCamera _camera;   // 조준 전환을 알려 줄 카메라 (같은 씬의 PlayerCamera)

    const float ChestHeight = 1.1f;     // 평시 사격 위아래 각도를 잴 가슴 높이 (m, 발 기준)
    const float MaxFirePitch = 60f;     // 평시 사격 위아래 최대 (도)

    InputAction _moveAction;            // Player/Move (Vector2)
    InputAction[] _swapActions;         // Player/Swap1~3 → 파티 0~2번
    InputAction _aimAction;             // Player/Aim (우클릭) — 누르고 있는 동안 조준
    InputAction _attackAction;          // Player/Attack (좌클릭) — 클릭 한 번 = 한 발, 꾹 누르면 연발

    Party _party;
    Character _target;

    public Character Target => _target;

    // 파티 연결 — 씬 Prepare에서. 지금 Active를 조종하고, 교체 이벤트를 구독한다
    public void Bind(Party party)
    {
        Unbind();

        _party = party;
        _party.ActiveChanged += OnActiveChanged;
        Possess(_party.Active);
    }

    public void Unbind()
    {
        if (_party != null) _party.ActiveChanged -= OnActiveChanged;
        _party = null;
        Possess(null);
    }

    // 조종 대상 바꾸기
    public void Possess(Character character)
    {
        _target = character;
    }

    void OnActiveChanged(Character prev, Character next)
    {
        Possess(next);
    }

    // 쓸 액션을 한 번 받아 둔다. Managers(Boot)가 먼저 깨어 있으므로 여기선 이미 Init이 끝난 상태
    //  교체 키는 배열 — Update에서 i번 키 = 파티 i번으로 반복문 한 줄
    //  [조준 추가] → _aimAction = player.Aim
    //  [사격 추가] → _attackAction = player.Attack
    void Awake()
    {
        InputSystem_Actions.PlayerActions player = Managers.Input.Player;
        _moveAction = player.Move;
        _swapActions = new InputAction[] { player.Swap1, player.Swap2, player.Swap3 };
        _aimAction = player.Aim;
        _attackAction = player.Attack;
    }

    void OnDestroy()
    {
        Unbind();
    }

    //  UpdateAim은 _target 검사보다 먼저 — 대상이 없어도 우클릭을 떼면 카메라는 돌아와야 함
    //  교체에 성공한 프레임은 이동하지 않는다 (그 줄 뒤 _target은 이미 새 캐릭터)
    void Update()
    {
        UpdateAim();

        if (_target == null || _moveAction == null) return;

        for (int i = 0; i < _swapActions.Length; i++)
        {
            if (_swapActions[i] != null && _swapActions[i].WasPressedThisFrame() && _party.TrySwap(i))
                return;
        }

        Vector3 direction = ToWorld(_moveAction.ReadValue<Vector2>());

        // 조준 · 사격 중 = 카메라(크로스헤어) 방향을 보며 걷는다 (12-10: 조준 → 같은 날 사격도 이동 가능으로)
        //  평소 좌클릭도 같은 규칙: 카메라 정면으로 돌아 쏘며 걷는다. 속도는 조준 걷기와 같음(Motor._aimMoveScale)
        bool aiming = _camera != null && _camera.IsAiming;
        //  방아쇠는 누르고 있는 동안 계속 넘긴다 → 클릭 = 한 발, 꾹 = 연발 (간격 · 단발 여부는 무기가 안다)
        //  조준점 = 화면 중앙(크로스헤어)이 가리키는 곳 (docs/09_Combat 4-1). 평시 자동 조준(4-2)은 C2에서
        CharacterWeapon weapon = _target.Weapon;
        bool pressed = _attackAction != null && _attackAction.IsPressed();
        bool firing = false;
        Vector3 aimPoint = Vector3.zero;
        if (weapon != null)
        {
            if (pressed || weapon.IsFiring || aiming) aimPoint = AimPoint(weapon.Range);
            weapon.SetTrigger(pressed, aimPoint, aiming);
            firing = weapon.IsFiring;
        }
        Vector3 aimForward = _camera != null ? _camera.AimForward : Vector3.zero;
        CharacterAimRig aimRig = _target.AimRig;
        // 위아래: 조준 중 = 카메라 피치. 평시 사격 = 가슴 → 조준점 각도 (평시 카메라는 멀리서 내려다봐서 카메라 피치를 그대로 쓰면 바닥을 겨눔)
        float pitch = aiming ? _camera.Pitch : firing ? PitchTo(aimPoint) : 0f;
        if (aimRig != null)
            aimRig.SetAim(aiming, pitch, firing, aimForward);
        else if (_target.AimPose != null)
            _target.AimPose.SetAim(aiming, aiming ? _camera.Pitch : 0f, firing);

        // 조준 IK(aimRig 있는 캐릭터) = 조준 · 사격 중에도 걷는다. 옛 조준 자세(AimPose)만 정지
        if ((aiming || firing) && aimRig == null)
            _target.Motor.Hold(aimForward);
        else if (aiming || firing)
            _target.Motor.Strafe(direction, aimForward);
        else
            _target.Motor.Move(direction);
    }

    // 조준점 = 화면 중앙에서 나간 레이가 처음 맞은 곳. 안 맞으면 사거리 끝 (캐릭터 · 레이 무시 레이어는 통과)
    //  카메라가 캐릭터 뒤에 있어서, 사거리는 "카메라 → 캐릭터" 거리만큼 더 본다
    Vector3 AimPoint(float range)
    {
        if (_view == null) return _target.transform.position + _target.transform.forward * range;
        Vector3 origin = _view.position;
        Vector3 direction = _view.forward;
        float reach = range + Vector3.Distance(origin, _target.transform.position);
        if (Physics.Raycast(origin, direction, out RaycastHit hit, reach, CharacterWeapon.HitMask, QueryTriggerInteraction.Ignore))
            return hit.point;
        return origin + direction * reach;
    }

    // 캐릭터 가슴 높이 → 조준점의 위아래 각도 (+ = 내려다봄, 카메라 Pitch와 같은 기준)
    float PitchTo(Vector3 aimPoint)
    {
        Vector3 chest = _target.transform.position + Vector3.up * ChestHeight;
        Vector3 direction = aimPoint - chest;
        float flat = new Vector2(direction.x, direction.z).magnitude;
        return Mathf.Clamp(-Mathf.Atan2(direction.y, Mathf.Max(0.01f, flat)) * Mathf.Rad2Deg, -MaxFirePitch, MaxFirePitch);
    }

    // 조준 = "우클릭을 누르고 있나"라는 조종 쪽 상태 (docs/09_Combat 2절 · 6절)
    //  - 상태를 따로 들고 있지 않는다. 매 프레임 IsPressed()를 그대로 카메라에 넘긴다
    //    → 창이 열려 게임 맵이 꺼지면 IsPressed() = false → 자동으로 조준이 풀린다
    //    → 교체해도 손은 계속 누르고 있으므로 조준이 이어진다 (몸만 바뀜)
    //  - 조준 중 카메라 방향으로 걷기는 Update 끝에서 Motor.Strafe로
    //  바뀔 때만 일하는 판단은 SetAiming 쪽 — 여기서는 매 프레임 넘겨도 됨
    void UpdateAim()
    {
        if (_camera == null || _aimAction == null) return;

        _camera.SetAiming(_aimAction.IsPressed());
    }

    // 화면 입력(x = 오른쪽, y = 위) → 땅 위 방향
    //  ClampMagnitude = 대각선이 빨라지지 않게
    Vector3 ToWorld(Vector2 input)
    {
        Vector3 forward = _view.forward;
        Vector3 right = _view.right;

        forward.y = right.y = 0;
        forward.Normalize();
        right.Normalize();

        Vector3 dir = right * input.x + forward * input.y;
        dir = Vector3.ClampMagnitude(dir, 1f);

        return dir;
    }
}
