using UnityEngine;

// 몸의 애니메이션. 지금은 Idle ↔ Move 두 상태만 (F3에서 공격 · 스킬 · 사망이 붙는다)
//  - 상태 이름으로 CrossFade한다. Animator Controller의 전이 화살표를 안 쓰는 옛 방식 그대로 → 컨트롤러 12개를 안 고쳐도 된다
//  - 이동 여부는 CharacterMotor에서 읽는다 (Motor는 애니메이션을 모른다 = 한 방향 의존)
public class CharacterAnimator : MonoBehaviour
{
    static readonly int IdleHash = UnityEngine.Animator.StringToHash("Idle");
    static readonly int MoveHash = UnityEngine.Animator.StringToHash("Move");

    [SerializeField] Animator _animator;
    [SerializeField] CharacterMotor _motor;
    [SerializeField] float _idleFade = 0.3f;   // 옛 값
    [SerializeField] float _moveFade = 0.1f;

    bool _moving;

    // 켜질 때마다 Idle부터 (교체로 다시 나올 때 지난 상태가 남지 않게)
    //  힌트: _moving = false → _animator.Play(IdleHash, 0, 0f)
    void OnEnable()
    {
        _moving = false;
        _animator.Play(IdleHash, 0, 0f);
    }

    // 힌트: bool moving = _motor.IsMoving → _moving과 같으면 return
    //       → _animator.CrossFade(moving ? MoveHash : IdleHash, moving ? _moveFade : _idleFade) → _moving = moving
    //  (바뀔 때만 부른다 — 매 프레임 CrossFade를 부르면 전이가 계속 처음부터 다시 시작된다)
    void Update()
    {
        bool moving = _motor.IsMoving;
        if (_moving == moving) return;

        _animator.CrossFade(moving ? MoveHash : IdleHash, moving ? _moveFade : _idleFade);
        _moving = moving;
    }
}
