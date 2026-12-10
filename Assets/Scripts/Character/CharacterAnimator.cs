using UnityEngine;

// 몸의 애니메이션. 지금은 Idle · Move (F3에서 스킬 · 사망이 붙는다)
//  - 조준 · 사격 중에도 서 있으면 Idle, 걸으면 Move. 상체 · 총 · 반동 · 옆걸음은 CharacterAimRig가 코드로
//    (12-10 유저: 서서 쏠 때 사격 자세 첫 프레임에 멈추던 Aim_Stand → Idle. 숨을 쉬게, 조준 ↔ 사격 사이 다리도 안 바뀜)
//  - 상태 이름으로 CrossFade한다. Animator Controller의 전이 화살표를 안 쓰는 옛 방식 그대로
//  - 이동 여부는 CharacterMotor에서 읽는다 (Motor는 애니메이션을 모른다 = 한 방향 의존)
public class CharacterAnimator : MonoBehaviour
{
    static readonly int IdleHash = UnityEngine.Animator.StringToHash("Idle");
    static readonly int MoveHash = UnityEngine.Animator.StringToHash("Move");

    [SerializeField] Animator _animator;
    [SerializeField] CharacterMotor _motor;
    [SerializeField] float _idleFade = 0.3f;   // 옛 값
    [SerializeField] float _moveFade = 0.1f;

    int _current;    // 지금 재생 중인 상태 해시

    // 켜질 때마다 Idle부터 (교체로 다시 나올 때 지난 상태가 남지 않게)
    void OnEnable()
    {
        _animator.Play(IdleHash, 0, 0f);
        _current = IdleHash;
    }

    // 원하는 상태를 고르고, 바뀔 때만 CrossFade (매 프레임 부르면 전이가 계속 처음부터 다시 시작된다)
    void Update()
    {
        int desired = _motor.IsMoving ? MoveHash : IdleHash;
        if (desired == _current) return;

        _animator.CrossFadeInFixedTime(desired, desired == MoveHash ? _moveFade : _idleFade);
        _current = desired;
    }
}
