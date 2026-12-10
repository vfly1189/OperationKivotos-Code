using UnityEngine;

// 조준 자세 — 서서 겨누기 · 서서 쏘기 (12-10, 배그식 견착 → 조준 · 사격 중 정지로 확정)
//  - 서서 겨누기: Animator의 UpperBody 레이어(상체 마스크 · Attack_Ing 첫 프레임 고정)의 weight를 조준 중 1로
//      Spine은 "캐릭터 기준" 사격 자세 각도(+ pitch)로 덮어쓴다. 총(Bip001_Weapon) · 액세서리(bone_AccRoot)는
//      손 뼈 자식이 아니라서 Spine 기준 사격 자세 위치 · 회전으로 같이 덮어쓴다 (값은 AimLayerBuilder가 구움)
//      왜: 상체 레이어만 쓰면 척추가 골반 기준이라, 사격 자세와 최대 80° 다른 Idle 골반을 따라 상체가 쏠린다(12-10 측정)
//  - 흔들림: 기본 레이어(Idle)의 Spine 회전에서 "느린 평균"을 빼면 숨쉬기 흔들림만 남는다 → 그걸 _swayAmount만큼 얹는다
//      머리카락 · 리본 등 보조 뼈는 상체 마스크에서 빠져 있어서 원래 애니대로 흩날린다 (AimLayerBuilder)
//  - 서서 쏘기(조준 + 좌클릭): 기본 레이어가 Attack_Ing를 전신으로 튼다(CharacterAnimator) → 골반 · 척추 · 총이 원래 클립 그대로 맞음
//      그래서 상체 레이어 · 고정은 끄고(반동 모션이 살아 있게) 위아래(pitch)만 Spine 위치 기준으로 돌린다
//      Attack_Ing 첫 프레임 = 구운 조준 자세라 겨누기 ↔ 쏘기가 _blendTime 동안 이어진다
//  - 뼈 회전은 LateUpdate = Animator가 이번 프레임 자세를 만든 다음 덮어쓰기
//  - 조준 여부 · pitch · 사격 여부는 조종하는 쪽(PlayerController)이 매 프레임 SetAim으로 넘긴다. 몸은 입력을 모른다
//  - 레이어 · 마스크 · 뼈 참조는 Tools/Character/Build Aim Layers(AimLayerBuilder)가 만든다
//  쉽게 말하면: 겨눌 땐 상체를 사격 자세로 붙잡아 두고, 쏠 땐 원래 사격 모션에 고개(위아래)만 더한다
public class CharacterAimPose : MonoBehaviour
{
    const string UpperLayerName = "UpperBody";

    [SerializeField] Animator _animator;
    [SerializeField] Transform _spine;
    [SerializeField] Transform[] _attached;              // 손 뼈 자식이 아닌 총 · 액세서리 뿌리 — 상체와 같이 돌린다
    [Header("Baked (AimLayerBuilder)")]
    [SerializeField] Quaternion _aimSpineRotation = Quaternion.identity;   // 사격 자세 Spine 회전 (Animator 루트 기준)
    [SerializeField] Vector3[] _aimAttachedPositions;                      // 사격 자세 총 · 액세서리 위치 (Spine 기준)
    [SerializeField] Quaternion[] _aimAttachedRotations;                   // 사격 자세 총 · 액세서리 회전 (Spine 기준)
    [SerializeField] float _blendTime = 0.1f;            // 조준 풀기 · 겨누기 ↔ 쏘기 전환 (초). 조준 들어갈 땐 즉시
    [SerializeField, Range(0f, 1f)] float _swayAmount = 0.6f;   // 원래 애니 몸통 흔들림을 얼마나 얹을지 (0 = 완전 고정)
    [SerializeField] float _swayAverageTime = 0.6f;      // "느린 평균" 시간 (초) — 걸음 한 주기보다 길게

    int _layer = -1;
    bool _aiming;
    float _pitch;            // 양수 = 내려다봄 (카메라와 같은 기준)
    bool _firing;
    float _weight;           // 0 = 평소, 1 = 조준
    float _fireWeight;       // 0 = 겨누기, 1 = 쏘기 (조준 중일 때만 의미)
    Quaternion _spineAverage = Quaternion.identity;   // 기본 레이어 Spine 회전(루트 기준)의 느린 평균
    bool _hasAverage;
    void Awake()
    {
        _layer = _animator.GetLayerIndex(UpperLayerName);
    }

    // 켜질 때마다 평소 자세부터 (교체로 다시 나올 때 지난 조준이 남지 않게)
    void OnEnable()
    {
        _aiming = false;
        _pitch = 0f;
        _firing = false;
        _weight = 0f;
        _fireWeight = 0f;
        _hasAverage = false;
        if (_layer >= 0) _animator.SetLayerWeight(_layer, 0f);
    }

    // 조종하는 쪽이 매 프레임. 조준 안 할 땐 SetAim(false, 0, 사격 여부)
    public void SetAim(bool aiming, float pitch, bool firing)
    {
        _aiming = aiming;
        _pitch = pitch;
        _firing = firing;
    }

    // Animator 평가 전 — 겨누기 · 쏘기 weight와 상체 레이어 weight
    void Update()
    {
        float step = Time.deltaTime / Mathf.Max(0.0001f, _blendTime);
        _weight = _aiming ? 1f : Mathf.MoveTowards(_weight, 0f, step);   // 들어갈 땐 즉시 (카메라도 Cut), 풀 땐 부드럽게
        _fireWeight = Mathf.MoveTowards(_fireWeight, _firing ? 1f : 0f, step);

        if (_layer >= 0) _animator.SetLayerWeight(_layer, _weight * (1f - _fireWeight));
    }

    // Animator 평가 후 — 뼈 덮어쓰기. weight만큼만 적용해서 켜고 끌 때 부드럽게
    void LateUpdate()
    {
        Transform root = _animator.transform;

        // 0. 흔들림 = 지금 Spine(기본 레이어가 만든 값, 루트 기준) − 느린 평균. 조준 안 할 때도 평균은 계속 갱신(켜는 순간 튀지 않게)
        Quaternion animated = Quaternion.Inverse(root.rotation) * _spine.rotation;
        if (!_hasAverage)
        {
            _spineAverage = animated;
            _hasAverage = true;
        }
        _spineAverage = Quaternion.Slerp(_spineAverage, animated, Time.deltaTime / Mathf.Max(0.0001f, _swayAverageTime));
        Quaternion sway = Quaternion.Slerp(Quaternion.identity, animated * Quaternion.Inverse(_spineAverage), _swayAmount);

        if (_weight <= 0f) return;

        Quaternion pitch = Quaternion.AngleAxis(_pitch, root.right);   // 몸 오른쪽 축, 양수 = 숙임
        float hold = _weight * (1f - _fireWeight);
        float fire = _weight * _fireWeight;

        // 1. 겨누기: 상체를 캐릭터 기준 사격 자세 + 흔들림 + 위아래로. 골반이 어떻게 움직이든 같은 각도
        if (hold > 0f)
        {
            Quaternion spineTarget = pitch * root.rotation * sway * _aimSpineRotation;
            _spine.rotation = Quaternion.Slerp(_spine.rotation, spineTarget, hold);

            // 총 · 액세서리: 방금 정한 Spine 기준 사격 자세 자리로 (손에서 안 떨어지게)
            Vector3 spinePosition = _spine.position;
            Quaternion spineRotation = _spine.rotation;
            for (int i = 0; i < _attached.Length; i++)
            {
                Transform t = _attached[i];
                Vector3 position = spinePosition + spineRotation * _aimAttachedPositions[i];
                Quaternion rotation = spineRotation * _aimAttachedRotations[i];
                t.SetPositionAndRotation(
                    Vector3.Lerp(t.position, position, hold),
                    Quaternion.Slerp(t.rotation, rotation, hold));
            }
        }

        // 2. 쏘기: 사격 클립은 그대로 두고 위아래만 — Spine 위치를 축으로 상체와 총 · 액세서리를 같이 돌린다
        if (fire > 0f)
        {
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, pitch, fire);
            Vector3 pivot = _spine.position;
            _spine.rotation = turn * _spine.rotation;
            for (int i = 0; i < _attached.Length; i++)
            {
                Transform t = _attached[i];
                t.SetPositionAndRotation(pivot + turn * (t.position - pivot), turn * t.rotation);
            }
        }
    }
}
