using System.Collections.Generic;
using UnityEngine;

// 방아쇠 → 발사 (12-10, docs/09_Combat C1). 판정 = 히트스캔, 탄은 눈에만 날아간다
//  - 좌클릭 한 번 = 한 발, 꾹 누르면 FireInterval마다 연발. 단발 무기(저격)는 꾹 눌러도 한 발, 간격 안의 클릭은 무시
//  - 한 발: 총구(fire_01) → 조준점 방향으로 퍼짐만큼 흩뜨려 레이 (샷건은 Pellets알) → 맞은 곳 / 사거리 끝
//    → 총구 불꽃 · 날아가는 탄 · 맞은 곳 이펙트(풀, Party 스코프) + 총소리 + 몸 반동(CharacterAimRig.Kick)
//  - 무기 값 = 고유 무기(WeaponData) → 그 종류(WeaponTypeData). CharacterData._weapon에 적혀 있고 Character.Awake가 Init으로 넘김
//    사격에 쓰는 값은 전부 종류 쪽(_type), 이펙트 색만 고유 무기 쪽(_weapon.FxColor — 같은 모양에 캐릭터마다 다른 색, 12-11). 프리팹 몫은 총구 뼈뿐 (WeaponBuilder가 연결). 소리도 종류 공용 (12-11 유저 — 원작 전용 소리 없앰)
//  - 총소리: 매 발 짧은 한 발(변형 무작위) → 방아쇠를 놓으면 방금 낸 한 발을 꼬리가 긴 Last로 바꿔 끼움 (SoundManager.SwapShot)
//    쉽게 말하면: 쏘는 동안은 "탕 탕 탕"을 짧게 끊어 겹치고, 손을 떼는 순간 마지막 "탕"만 길게 울린다
//  - 사격 자세 유지: 마지막 발 뒤 StanceHoldTime 동안은 IsFiring = true (연발 사이에 자세가 풀리지 않게)
//  - 피해는 아직 없음 — 맞은 콜라이더는 Shoot 안에서 알고 있으니, 적이 생기면 거기서 넘긴다
//  쉽게 말하면: 방아쇠를 당기는 손가락 + 총. 조준점은 손(PlayerController)이 찍어 주고, 몸 흔들림은 리그에 맡긴다
public class CharacterWeapon : MonoBehaviour
{
    const float StanceHoldTime = 0.3f;   // 마지막 발 뒤 사격 자세를 유지하는 시간 (초)
    const ResourceScopeType FxScope = ResourceScopeType.Party;   // 이펙트 수명 = 캐릭터와 같은 파티 스코프 (씬을 넘어 풀 재사용)

    // 탄이 맞는 레이어 = 캐릭터(Player) · 레이 무시 · UI 빼고 전부. 조준점 레이(PlayerController)도 같은 마스크
    public static int HitMask => ~LayerMask.GetMask("Player", "Ignore Raycast", "UI", "TransparentFX");

    static readonly RaycastHit[] Hits = new RaycastHit[16];

    WeaponData _weapon;                      // 고유 무기. Character.Awake가 Init으로 넣는다 — 무기가 적힌 곳은 CharacterData 한 곳 (프리팹에 따로 저장 안 함)
    WeaponTypeData _type;                    // = _weapon.Type. 사격 값은 매 발 여기서 읽으니 한 번 꺼내 둔다
    [SerializeField] CharacterAimRig _aimRig;
    [SerializeField] Transform _muzzle;      // 총구 = 총 뼈 밑 fire_01 (12명 전부 있음)

    float _nextShotTime;   // 이 시각부터 다음 발이 나갈 수 있다
    float _stanceUntil;    // 이 시각까지 사격 자세
    bool _wasPressed;      // 지난 프레임에 방아쇠를 당기고 있었나 (단발의 "새로 누름" 판별)
    int _lastShotId;       // 방금 낸 한 발의 번호표 (SoundManager.PlayShot). 놓을 때 Last로 바꿀 대상, 0 = 없음
    int _lastVariant = -1; // 직전에 고른 ShotSounds 칸 (같은 소리 연속 방지), -1 = 아직 없음

    public WeaponData Weapon => _weapon;
    public WeaponTypeData Type => _type;
    public float Range => _type != null ? _type.Range : 60f;

    // 사격 자세 중 (방아쇠를 당기고 있거나, 마지막 발 뒤 잠깐)
    public bool IsFiring => _wasPressed || Time.time < _stanceUntil;

    // 무기 데이터를 받는다 — Character.Awake가 CharacterData.Weapon을 넘김 (12-10)
    public void Init(WeaponData weapon)
    {
        if (weapon != null)
        {
            _weapon = weapon;
            _type = weapon.Type;
        }
    }

    // 매 프레임 방아쇠 상태를 넘긴다 (조종하는 쪽이 부름). aimPoint = 탄이 향할 곳(월드), aiming = 우클릭 조준 중(퍼짐 줄임)
    public void SetTrigger(bool pressed, Vector3 aimPoint, bool aiming)
    {
        bool pull = _type != null && _type.SemiAuto ? pressed && !_wasPressed : pressed;
        if (!pressed && _wasPressed) Release();
        _wasPressed = pressed;
        if (pull && _type != null && Time.time >= _nextShotTime) Shoot(aimPoint, aiming);
    }

    // 방아쇠를 놓음 → 방금 낸 한 발을 마지막 발 소리로 (이미 끝났으면 SoundManager가 무시)
    void Release()
    {
        if (_type != null && _type.LastShotSound != null)
            Managers.Sound.SwapShot(_lastShotId, _type.LastShotSound);
        _lastShotId = 0;
    }

    void Shoot(Vector3 aimPoint, bool aiming)
    {
        _nextShotTime = Time.time + _type.FireInterval;
        _stanceUntil = Time.time + StanceHoldTime;
        if (_aimRig != null) _aimRig.Kick();

        Vector3 origin = _muzzle != null ? _muzzle.position : transform.position + Vector3.up;
        Vector3 forward = aimPoint - origin;
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
        float spread = aiming ? _type.AimSpread : _type.Spread;

        for (int i = 0; i < _type.Pellets; i++)
        {
            Vector3 direction = Scatter(forward, spread);
            bool hit = Cast(origin, direction, out RaycastHit hitInfo);
            Vector3 end = hit ? hitInfo.point : origin + direction * _type.Range;
            SpawnTracer(origin, end);
            if (hit) SpawnFx(_type.HitFx, hitInfo.point, Quaternion.LookRotation(hitInfo.normal));
        }

        SpawnFx(_type.MuzzleFx, origin, Quaternion.LookRotation(forward));

        _lastShotId = Managers.Sound.PlayShot(PickShotSound(), _type.ShotVolume);
    }

    // ShotSounds 중 하나 — 무작위, 단 직전 것은 빼고 (하나뿐이면 그것)
    AudioClip PickShotSound()
    {
        IReadOnlyList<AudioClip> clips = _type.ShotSounds;
        if (clips == null || clips.Count == 0) return null;
        if (clips.Count == 1) return clips[0];

        bool skip = _lastVariant >= 0 && _lastVariant < clips.Count;
        int i = Random.Range(0, skip ? clips.Count - 1 : clips.Count);
        if (skip && i >= _lastVariant) i++;   // 직전 칸을 건너뛰도록 한 칸 밀기
        _lastVariant = i;
        return clips[i];
    }

    // 원뿔 안 고르게: 반지름 = 퍼짐 × √난수 (그냥 난수면 가운데로 몰림), 방향 = 0~360° 무작위
    static Vector3 Scatter(Vector3 forward, float spreadDegrees)
    {
        if (spreadDegrees <= 0f) return forward;
        float angle = spreadDegrees * Mathf.Sqrt(Random.value);
        Vector3 side = Vector3.Cross(forward, Mathf.Abs(forward.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
        side = Quaternion.AngleAxis(Random.value * 360f, forward) * side;
        return Quaternion.AngleAxis(angle, side) * forward;
    }

    // 가장 가까운 맞은 것 — 자기 몸(혹시 Player 레이어가 아닌 자식 콜라이더)은 건너뜀
    bool Cast(Vector3 origin, Vector3 direction, out RaycastHit nearest)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(origin, direction, Hits, _type.Range, HitMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (Hits[i].distance >= best || Hits[i].collider.transform.IsChildOf(transform)) continue;
            best = Hits[i].distance;
            nearest = Hits[i];
        }
        return best < float.MaxValue;
    }

    void SpawnTracer(Vector3 from, Vector3 to)
    {
        if (_type.TracerFx == null) return;
        GameObject go = Managers.Resource.Instantiate(_type.TracerFx, FxScope);
        if (go != null && go.TryGetComponent(out ITracer tracer))   // 날아가는 탄이든 빔이든 (ITracer)
            tracer.Launch(from, to, _type.TracerSpeed, _type.TracerLength, _type.TracerWidth, FxColor);
    }

    void SpawnFx(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return;
        GameObject go = Managers.Resource.Instantiate(prefab, FxScope);
        if (go == null) return;
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = Vector3.one * _type.FxScale;
        if (go.TryGetComponent(out FxTint tint)) tint.Apply(FxColor);   // 모양은 종류 공용, 색은 캐릭터
    }

    Color FxColor => _weapon != null ? _weapon.FxColor : Color.white;

    // 교체로 다시 나올 때 지난 방아쇠가 남지 않게
    void OnEnable()
    {
        _nextShotTime = 0f;
        _stanceUntil = 0f;
        _wasPressed = false;
        _lastShotId = 0;
    }
}
