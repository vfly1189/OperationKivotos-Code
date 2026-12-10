using UnityEngine;

// 조준 자세 IK판 — 12-10 아리스 시범 → 같은 날 인게임 12명 전부. CharacterAimPose를 대신한다 (같은 캐릭터에 둘 다 켜지 않는다)
//  CharacterAimPose와 다른 점: 총을 애니가 아니라 코드가 들고 있다
//   - 총: 카메라 조준 방향 기준으로 위치 · 각도를 정한다 → 몸이 숨 쉬든 걷든 총구는 크로스헤어를 향해 고정
//   - 손: 총의 손잡이 자리(AimProfile에 구운 값)에 두 뼈 IK로 붙인다 → 팔이 몸과 총 사이를 메운다
//   - 하체: 조준 중에도 걷는다(Motor.Strafe). 몸(루트)은 조준 방향, 몸통도 거의 정면
//     옆걸음 = Move 클립의 발 궤적(보폭)만 이동 방향으로 돌리고 다리 IK (LowerBody). 90°를 넘으면 뒷걸음(Move 거꾸로)
//     골반은 PelvisShare만큼만 같이 돌고, 그 비틀림은 골반 · 허리 Spine(WaistShare만큼)이 나눠 맡는다 — 한 관절에 몰리면 치마가 벌어짐
//     골반에 붙었지만 위로 뻗은 보조 뼈(히나 날개 등)는 비틀기를 되돌려 상체를 따라가게
//   - 머리: HeadAim만큼 조준 방향을 본다 (목 · 머리가 반씩)
//   - 총을 안 쥔 손(토키 가방 손)은 IK 안 함 — 그 팔은 마스크에서 빠져 Idle · Move대로 흔들린다
//   - 캐릭터마다 다른 부분 = AimProfile의 보정 값 (총 위치 · 각도 · 팔꿈치 방향 · 상체 숙임 비율 · 허리 분담 · 머리)
//  그대로인 부분: UpperBody 레이어(Attack_Ing 첫 프레임)를 깔아 둔다 — 손가락 · 쇄골이 사격 자세가 되고 IK는 오차만 메운다
//   - 사격(좌클릭, 12-10): 클립을 틀지 않고 겨누기 자세 그대로 + 한 발마다 코드 반동(Kick)
//     반동 크기 · 돌아오는 시간 = 원작 Attack_Ing에서 잰 값(AimProfile Recoil*). 총구가 조준선에서 안 벗어나고 연발해도 같은 자리로 돌아온다
//     총구가 들리는 각도 중 RecoilSpine만큼은 상체가 같이 들리고, 나머지는 총이 손잡이 쪽을 축으로 들린다(손 IK가 따라감)
//     쏘면서도 조준처럼 걷는다(옆걸음 · 뒷걸음 그대로). 서서 쏠 때 다리는 Idle (12-10 유저: 사격 자세 첫 프레임 정지 → 숨 쉬게)
//   - 숨쉬기: 서 있을 때 Idle이 만든 Spine 회전에서 "느린 평균"을 빼면 숨쉬기 흔들림만 남는다 → SwayAmount만큼 Spine · Spine1에 얹는다
//     총은 그대로 크로스헤어에 고정, 몸통 · 어깨 · 팔(IK)만 숨 쉰다. 걸을 땐 끈다 (Move의 상체 흔들림은 크고, 걸음은 하체가 보여 줌)
//  LateUpdate 순서: 하체(발 자리 → 골반 → 다리 IK) → Spine · Spine1(상체를 조준 방향으로) → 위로 뻗은 보조 뼈 되돌리기 → 머리 → 총 → 양손 IK
//  쉽게 말하면: 총을 허공의 조준선에 못 박아 두고, 팔이 그 총을 쥐러 가는 방식
public class CharacterAimRig : MonoBehaviour
{
    const string UpperLayerName = "UpperBody";
    const float RecoilRise = 0.033f;   // 반동이 최대까지 차는 시간 (초) — 원작은 발사 1~2프레임 뒤가 최대(30fps)
    const string LegsLayerName = "AimLegs";   // 조준 중 세리카 Move 다리를 쓰는 레이어 (AimRigBuilder.LegsDonor, 세리카 · 아리스 · 노노미 · 아코는 없음)
    const float StillBlendTime = 0.4f;   // 멈추거나 걷기 시작할 때 숨쉬기를 켜고 끄는 시간 (초)
    static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");   // Move 재생 속도 (뒷걸음 = −1)
    [SerializeField] Animator _animator;
    [SerializeField] CharacterMotor _motor;
    [SerializeField] AimProfile _profile;
    [Header("Bones (AimRigBuilder)")]
    [SerializeField] Transform _pelvis;
    [SerializeField] Transform _spine;
    [SerializeField] Transform _spine1;
    [SerializeField] Transform _neck;
    [SerializeField] Transform _head;
    [SerializeField] Transform[] _twistKeep = new Transform[0];  // 골반에 붙었지만 상체를 따라갈 보조 뼈 (히나 날개 · 토키 꼬리)
    [SerializeField] Transform _gun;
    [SerializeField] Transform[] _attached = new Transform[0];   // 액세서리 뿌리(bone_AccRoot) — 총을 따라간다
    [SerializeField] Transform _rightUpperArm;
    [SerializeField] Transform _rightForearm;
    [SerializeField] Transform _rightHand;
    [SerializeField] Transform _leftUpperArm;
    [SerializeField] Transform _leftForearm;
    [SerializeField] Transform _leftHand;
    [SerializeField] Transform _rightThigh;
    [SerializeField] Transform _rightCalf;
    [SerializeField] Transform _rightFoot;
    [SerializeField] Transform _leftThigh;
    [SerializeField] Transform _leftCalf;
    [SerializeField] Transform _leftFoot;
    [SerializeField] float _blendTime = 0.1f;   // 조준 · 사격 자세를 풀 때 걸리는 시간 (초). 들어갈 땐 즉시

    int _layer = -1;
    int _legsLayer = -1;
    bool _hasMoveSpeed;      // 컨트롤러에 MoveSpeed 파라미터가 있나 (없으면 뒷걸음도 앞으로 재생)
    bool _aiming;
    float _pitch;            // 양수 = 내려다봄 (카메라와 같은 기준)
    bool _firing;
    Vector3 _aimForward;     // 카메라 수평 방향 (y = 0)
    float _weight;           // 0 = 평소, 1 = 조준 · 사격 자세
    float _recoil;           // 지금 반동 세기 (0 ~ 1, 1 = 원작 한 발 최대)
    float _recoilFrom;       // 마지막 발을 쐈을 때의 반동 세기 (연발 중 겹칠 때 거기서부터 다시 참)
    float _recoilTime = 99f; // 마지막 발 뒤 지난 시간 (초)
    float _legAngle;         // 발 궤적을 돌릴 각도 (도, 위에서 봐서 시계 방향 +). 골반은 이 중 PelvisShare만큼
    bool _backward;          // 지금 뒷걸음으로 걷는 중 (ChooseLegs가 정함)
    Vector3 _pivot;          // 총이 도는 중심 = Spine 위치의 느린 평균 (Animator 루트 기준)
    bool _hasPivot;
    Quaternion _spineAverage = Quaternion.identity;    // 애니가 만든 Spine 회전(루트 기준)의 느린 평균
    bool _hasAverage;
    float _still = 1f;       // 숨쉬기 세기 배율: 1 = 서 있음, 0 = 걷는 중

    void Awake()
    {
        _layer = _animator.GetLayerIndex(UpperLayerName);
        _legsLayer = _animator.GetLayerIndex(LegsLayerName);
        foreach (AnimatorControllerParameter parameter in _animator.parameters)
            if (parameter.nameHash == MoveSpeedHash) _hasMoveSpeed = true;
    }

    // 켜질 때마다 평소 자세부터 (교체로 다시 나올 때 지난 조준이 남지 않게)
    void OnEnable()
    {
        _aiming = false;
        _pitch = 0f;
        _firing = false;
        _weight = 0f;
        _recoil = 0f;
        _recoilFrom = 0f;
        _recoilTime = 99f;
        _legAngle = 0f;
        _backward = false;
        _hasPivot = false;
        _hasAverage = false;
        _still = 1f;
        if (_layer >= 0) _animator.SetLayerWeight(_layer, 0f);
        if (_legsLayer >= 0) _animator.SetLayerWeight(_legsLayer, 0f);
    }

    // 한 발 쐈다 (CharacterWeapon) → 반동 시작. 앞 발 반동이 남아 있으면 거기서부터 다시 최대로
    public void Kick()
    {
        _recoilFrom = _recoil;
        _recoilTime = 0f;
    }

    // 조종하는 쪽이 매 프레임. aimForward = 카메라 수평 방향, firing = 사격 자세 중(CharacterWeapon.IsFiring)
    public void SetAim(bool aiming, float pitch, bool firing, Vector3 aimForward)
    {
        _aiming = aiming;
        _pitch = pitch;
        _firing = firing;
        _aimForward = aimForward;
    }

    // Animator 평가 전 — 레이어 weight · 하체 비틀기 각도 · Move 재생 방향
    void Update()
    {
        float step = Time.deltaTime / Mathf.Max(0.0001f, _blendTime);
        _weight = _aiming || _firing ? 1f : Mathf.MoveTowards(_weight, 0f, step);
        if (_layer >= 0) _animator.SetLayerWeight(_layer, _weight);
        if (_legsLayer >= 0) _animator.SetLayerWeight(_legsLayer, _weight);

        // 발 궤적 방향 고르기. 뒷걸음이면 Move를 거꾸로
        float target = 0f;
        Vector3 velocity = _motor.Velocity;
        velocity.y = 0f;
        if ((_aiming || _firing) && velocity.sqrMagnitude > 0.01f)
            target = ChooseLegs(Vector3.SignedAngle(Flat(transform.forward), velocity, Vector3.up));
        else
            _backward = false;
        // MoveTowardsAngle이 아니라 MoveTowards: 앞↔뒷걸음이 바뀔 때 −90 → +90을 뒤(180°)가 아니라 정면(0°)을 지나 돌게
        _legAngle = Mathf.MoveTowards(_legAngle, target, _profile.TwistSpeed * Time.deltaTime);
        if (_hasMoveSpeed) _animator.SetFloat(MoveSpeedHash, _backward ? -1f : 1f);
    }

    // 조준하며 걸을 때 발 궤적 방향 (언리얼 Orientation Warping과 같은 규칙)
    //  앞걸음(Move 그대로) · 뒷걸음(Move 거꾸로) 중 발 궤적을 덜 돌려도 되는 쪽 = 90°에서 뒤집는다
    //  경계에서 깜빡이지 않게 ±Hysteresis: 앞걸음 중엔 105°를 넘어야 뒷걸음, 뒷걸음 중엔 75° 안으로 와야 앞걸음
    //  moveAngle = 몸 정면 기준 이동 방향 (도, + = 오른쪽). 돌려주는 값 = 발 궤적을 돌릴 각도 (−90~90 근처)
    float ChooseLegs(float moveAngle)
    {
        const float Hysteresis = 15f;
        float limit = _backward ? 90f - Hysteresis : 90f + Hysteresis;
        _backward = Mathf.Abs(moveAngle) > limit;
        return _backward ? moveAngle - 180f * Mathf.Sign(moveAngle) : moveAngle;
    }

    // 발 궤적 돌리기 = 옆걸음 (12-10 유저: 왼쪽으로 갈 땐 몸통은 정면, 다리만 옆으로)
    //  Move 클립의 발은 엉덩이 기준 "앞뒤(보폭) · 좌우(골반 폭) · 높이(발 들기)"로 움직인다
    //  보폭 성분만 이동 방향으로 돌리고(+ 속도에 맞춰 줄이고) 나머지는 그대로 → 발끝은 정면, 발은 옆으로 디딘다
    //  다리는 두 뼈 IK로 그 발 자리에, 무릎 힌트는 정면 → 무릎이 앞을 보며 옆으로 걷는다
    //  언리얼로 치면 Orientation Warping(방향) + Stride Warping(보폭)을 발 IK로 한 것. 옆걸음 클립 없이 걷기 클립 하나로
    //  순서: 발 자리를 "골반 돌리기 전" 자세로 계산 → 골반을 PelvisShare만큼 이동 방향으로 → 다리 IK
    //  legAngle = 발 궤적을 돌릴 각도, pelvisTurn = 골반이 같이 도는 각도, legWeight = 발 궤적 돌리기 세기(걸을 때만 1)
    void LowerBody(float legAngle, float pelvisTurn, float legWeight)
    {
        Vector3 leftTarget = Vector3.zero, rightTarget = Vector3.zero;
        Quaternion leftRotation = Quaternion.identity, rightRotation = Quaternion.identity;
        if (legWeight > 0f)
        {
            Vector3 forward = Flat(transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 strideDirection = Quaternion.AngleAxis(legAngle, Vector3.up) * forward;
            Quaternion turn = Quaternion.AngleAxis(pelvisTurn, Vector3.up);   // 발끝은 골반을 따라 정면 쪽
            float strideScale = _profile.StrideScale * Mathf.Clamp01(_motor.Speed / Mathf.Max(0.01f, _motor.BaseSpeed));
            leftTarget = FootTarget(_leftThigh, _leftFoot, forward, right, strideDirection, strideScale);
            rightTarget = FootTarget(_rightThigh, _rightFoot, forward, right, strideDirection, strideScale);
            leftRotation = turn * _leftFoot.rotation;
            rightRotation = turn * _rightFoot.rotation;
        }

        if (pelvisTurn != 0f) _pelvis.rotation = Quaternion.AngleAxis(pelvisTurn, Vector3.up) * _pelvis.rotation;

        if (legWeight > 0f)
        {
            Vector3 kneeForward = Quaternion.AngleAxis(pelvisTurn, Vector3.up) * Flat(transform.forward);   // 무릎은 정면 쪽으로 굽힌다
            TwoBoneIK.Solve(_leftThigh, _leftCalf, _leftFoot, leftTarget, leftRotation, _leftCalf.position + kneeForward * 0.3f, legWeight);
            TwoBoneIK.Solve(_rightThigh, _rightCalf, _rightFoot, rightTarget, rightRotation, _rightCalf.position + kneeForward * 0.3f, legWeight);
        }
    }

    // 발 자리 = 엉덩이 + 좌우(골반 폭) + 높이(발 들기) 그대로 + 앞뒤(보폭)만 이동 방향으로 돌리고 줄인 것
    static Vector3 FootTarget(Transform thigh, Transform foot, Vector3 forward, Vector3 right, Vector3 strideDirection, float strideScale)
    {
        Vector3 offset = foot.position - thigh.position;
        float stride = Vector3.Dot(offset, forward);
        float side = Vector3.Dot(offset, right);
        return thigh.position + right * side + Vector3.up * offset.y + strideDirection * (stride * strideScale);
    }

    // Animator 평가 후 — 뼈 덮어쓰기
    void LateUpdate()
    {
        Transform root = _animator.transform;
        float hold = _weight;

        // 0. 숨쉬기 = 애니가 만든 Spine(루트 기준) − 느린 평균. 하체 비틀기 "전"에 읽는다 (골반을 돌리면 Spine도 같이 돌아서)
        //    Spine만 읽는 이유: Spine은 상체 레이어 마스크 밖이라 조준을 켜도 Idle 값 그대로. Spine1은 켜는 순간 사격 자세로 튀어서
        //    평균이 따라잡는 동안 상체가 흘러 버린다 → 같은 흔들림을 Spine1에도 쓴다
        //    조준 안 할 때도 평균은 계속 갱신 → 조준을 켜는 순간 튀지 않음
        Quaternion spineNow = Quaternion.Inverse(root.rotation) * _spine.rotation;
        if (!_hasAverage)
        {
            _spineAverage = spineNow;
            _hasAverage = true;
        }
        _spineAverage = Quaternion.Slerp(_spineAverage, spineNow, Time.deltaTime / Mathf.Max(0.0001f, _profile.SwayAverageTime));
        _still = Mathf.MoveTowards(_still, _motor.IsMoving ? 0f : 1f, Time.deltaTime / StillBlendTime);
        Quaternion sway = Quaternion.Slerp(Quaternion.identity, spineNow * Quaternion.Inverse(_spineAverage), _profile.SwayAmount * _still);

        // 1. 하체 (조준 · 사격 자세 중만): 발 궤적을 이동 방향으로 + 골반은 PelvisShare만큼만. 상체는 Hold에서 Spine · Spine1을 다시 정하므로 안 따라간다
        //    총 중심을 재기 "전에" 한다 — Move 클립은 Spine이 골반 축에서 비껴 있어서 골반을 돌리면 상체가 옮겨 간다(12-10 측정, 90°에 ~10cm)
        //    돌리기 전 자리를 총 중심으로 쓰면 몸만 옮겨 가고 총은 남아서 팔이 135%까지 늘어났다
        float legAngle = _legAngle * hold;
        float twist = legAngle * _profile.PelvisShare;
        Vector3 pelvisPosition = _pelvis.position;
        if (hold > 0f) LowerBody(legAngle, twist, _motor.IsMoving ? hold : 0f);

        // 총 중심 = Spine 높이를 천천히 따라간다 (걸음마다 오르내리는 건 걸러서 총이 안 출렁이게). 조준 안 할 때도 갱신
        Vector3 spineLocal = root.InverseTransformPoint(_spine.position);
        if (!_hasPivot)
        {
            _pivot = spineLocal;
            _hasPivot = true;
        }
        _pivot = Vector3.Lerp(_pivot, spineLocal, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.0001f, _profile.PivotSmoothTime)));

        // 반동 세기: RecoilRise 동안 최대까지 → 그 뒤 RecoilReturn 시간 상수로 0까지 (스프링처럼 돌아옴)
        _recoilTime += Time.deltaTime;
        _recoil = _recoilTime < RecoilRise
            ? Mathf.Lerp(_recoilFrom, 1f, _recoilTime / RecoilRise)
            : Mathf.Exp(-(_recoilTime - RecoilRise) / Mathf.Max(0.01f, _profile.RecoilReturn));

        if (_weight <= 0f) return;

        // 조준 틀 = 루트 회전을 카메라 수평 방향으로 맞춘 것 (몸이 돌아가는 중이어도 총은 카메라를 따른다) + 위아래
        //  반동: 피치는 + = 내려다봄이라 들리는 쪽은 −. 상체(조준 틀 aim)는 RecoilSpine만큼, 총(gunAim)은 전부
        Vector3 forward = _aimForward.sqrMagnitude > 0.0001f ? _aimForward : Flat(transform.forward);
        Quaternion yaw = Quaternion.AngleAxis(Vector3.SignedAngle(Flat(transform.forward), forward, Vector3.up), Vector3.up) * root.rotation;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float kickPitch = -_profile.RecoilPitch * _profile.RecoilScale * _recoil;
        float kickBack = _profile.RecoilBack * _profile.RecoilScale * _recoil;
        float spineKick = kickPitch * _profile.RecoilSpine;
        Quaternion aim = Quaternion.AngleAxis(_pitch + spineKick, right) * yaw;
        Quaternion gunAim = Quaternion.AngleAxis(_pitch + kickPitch, right) * yaw;

        Hold(root, yaw, aim, gunAim, spineKick, kickBack, right, Quaternion.AngleAxis(_pitch, right) * forward, twist, pelvisPosition,
            sway, hold);
    }

    // 겨누기 (걸으면서도 · 쏘면서도). aimDirection = 크로스헤어 방향 (위아래 포함). 골반 비틀기는 LateUpdate에서 이미 함
    //  aim = 상체 조준 틀(반동 일부 포함), gunAim = 총 각도(반동 전부), spineKick = 상체가 맡은 반동 피치, kickBack = 반동으로 총이 뒤로 밀린 거리
    //  sway = 숨쉬기 흔들림 (루트 기준 회전 차이)
    void Hold(Transform root, Quaternion yaw, Quaternion aim, Quaternion gunAim, float spineKick, float kickBack, Vector3 right, Vector3 aimDirection,
        float twist, Vector3 pelvisPosition, Quaternion sway, float hold)
    {
        AimProfile p = _profile;

        // 2. 상체: 겨눈 자세를 조준 틀에. 위아래는 PitchSpine만큼만 (나머지는 총 · 팔이)
        //    허리(Spine)는 비틀림의 WaistShare만큼 남겨 두고, 가슴(Spine1)에서 조준 방향으로 완전히 돌아온다
        //    → 골반~허리, 허리~가슴 두 관절이 비틀림을 나눠 맡는다
        //    숨쉬기는 겨눈 자세 바로 앞에 끼운다 (루트 기준 차이라서 조준 틀(yaw) 안쪽)
        Quaternion pitchSpine = Quaternion.AngleAxis(_pitch * p.PitchSpine + spineKick, right);
        Quaternion spineTarget = Quaternion.AngleAxis(twist * p.WaistShare, Vector3.up) * pitchSpine * yaw * sway * p.SpineRotation;
        _spine.rotation = Quaternion.Slerp(_spine.rotation, spineTarget, hold);
        _spine1.rotation = Quaternion.Slerp(_spine1.rotation, pitchSpine * yaw * sway * p.Spine1Rotation, hold);

        // 골반에 붙었지만 상체를 따라갈 보조 뼈(히나 날개 · 토키 꼬리): 같이 비틀렸으니 되돌린다
        Quaternion undo = Quaternion.AngleAxis(-twist, Vector3.up);
        foreach (Transform t in _twistKeep)
            t.SetPositionAndRotation(pelvisPosition + undo * (t.position - pelvisPosition), undo * t.rotation);

        // 머리: 얼굴 → 조준 방향. 목이 반, 머리가 나머지 (한 관절에서 다 꺾이지 않게)
        if (p.HeadAim > 0f)
        {
            Vector3 face = _head.rotation * p.HeadForward;
            Vector3 axis = Vector3.Cross(face, aimDirection);
            float angle = Mathf.Min(Vector3.Angle(face, aimDirection) * p.HeadAim * hold, p.MaxHeadAngle);
            if (axis.sqrMagnitude > 1e-8f)
            {
                // 같은 축으로 목 · 머리를 반씩 돌리면 머리 방향은 합쳐서 angle만큼 돈다 (머리는 목의 자식)
                Quaternion half = Quaternion.AngleAxis(angle * 0.5f, axis.normalized);
                _neck.rotation = half * _neck.rotation;
                _head.rotation = half * _head.rotation;
            }
        }

        // 3. 총: 총 중심 + 조준 틀 기준 구운 자리 (+ 보정). 몸 흔들림과 무관. 반동은 뒤로 밀림 + 총구 들림
        Vector3 gunPosition = root.TransformPoint(_pivot) + aim * (p.GunPosition + p.GunOffset) + gunAim * Vector3.back * kickBack;
        Quaternion gunRotation = gunAim * Quaternion.Euler(p.GunAngleOffset) * p.GunRotation;
        _gun.SetPositionAndRotation(
            Vector3.Lerp(_gun.position, gunPosition, hold),
            Quaternion.Slerp(_gun.rotation, gunRotation, hold));

        // 액세서리(방패 · 권총 등): 총 기준 구운 자리 — 총과 한 덩어리
        for (int i = 0; i < _attached.Length && i < p.AttachedPositions.Length; i++)
        {
            Transform t = _attached[i];
            t.SetPositionAndRotation(
                Vector3.Lerp(t.position, _gun.position + _gun.rotation * p.AttachedPositions[i], hold),
                Quaternion.Slerp(t.rotation, _gun.rotation * p.AttachedRotations[i], hold));
        }

        // 4. 양손: 총의 손잡이 자리로. 팔꿈치 힌트 = 겨눈 자세 팔꿈치 자리(Spine1 기준) + 보정
        //    총을 안 쥔 손은 건너뜀 (그 팔은 마스크에서 빠져 Idle · Move대로)
        Vector3 chestPosition = _spine1.position;
        Quaternion chestRotation = _spine1.rotation;
        if (!p.RightHandFree)
            TwoBoneIK.Solve(_rightUpperArm, _rightForearm, _rightHand,
                _gun.position + _gun.rotation * p.RightHandPosition, _gun.rotation * p.RightHandRotation,
                chestPosition + chestRotation * p.RightElbowPosition + aim * p.RightElbowOffset, hold);
        if (!p.LeftHandFree)
            TwoBoneIK.Solve(_leftUpperArm, _leftForearm, _leftHand,
                _gun.position + _gun.rotation * p.LeftHandPosition, _gun.rotation * p.LeftHandRotation,
                chestPosition + chestRotation * p.LeftElbowPosition + aim * p.LeftElbowOffset, hold);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.normalized;
    }
}
