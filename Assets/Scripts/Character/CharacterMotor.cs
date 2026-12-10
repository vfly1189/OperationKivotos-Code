using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

// 몸의 이동 · 회전. NavMeshAgent 위에서 움직인다 (docs/08_Field F1 결정: NavMeshAgent.Move)
//  - 갈 수 있는 곳 = NavMesh 하나로 통일 (몬스터와 같은 기준). 벽에 닿으면 NavMesh 가장자리를 따라 미끄러진다
//  - 길찾기(SetDestination)는 안 쓴다. 매 프레임 "이만큼 움직여"(Move)만 받는다
//  - 회전은 agent에게 안 맡기고 여기서 직접 (updateRotation = false) — 입력 방향으로 바로 돌게
//  - 프리팹의 NavMeshAgent는 꺼 둔 채 저장한다. 씬에 세울 때(Place)만 켠다
//    이유: 파티 인스턴스는 Boot 씬(NavMesh 없음)에서 생기고 전환 중에도 거기 산다 → 켜 둔 agent는 "NavMesh에 못 붙음" 경고를 낸다
public class CharacterMotor : MonoBehaviour
{
    [SerializeField] NavMeshAgent _agent;
    [SerializeField] float _moveSpeed = 5f;     // m/s
    [SerializeField] float _turnSpeed = 720f;   // 도/초
    [FormerlySerializedAs("_strafeTurnSpeed")]
    [SerializeField] float _holdTurnSpeed = 1440f;      // 제자리 회전(조준 · 사격 중) (도/초) — 180° 돌기 0.125초
    [SerializeField, Range(0f, 1f)] float _aimMoveScale = 0.5f;   // 조준하면서 걷는 속도 배율 (Strafe)

    Vector3 _velocity;   // 이번 프레임 이동 속도 (CharacterAnimator가 읽는다)

    public Vector3 Velocity => _velocity;
    public float Speed => _velocity.magnitude;
    public float BaseSpeed => _moveSpeed;   // 평소 걷기 속도 = Move 클립 보폭이 맞는 속도 (조준 중 보폭 줄이기 기준)
    public bool IsMoving => _velocity.sqrMagnitude > 0.0001f;

    void Awake()
    {
        _agent.updateRotation = false;
    }

    // 월드 방향(y = 0, 길이 0~1)으로 한 프레임 이동. 조종하는 쪽이 매 프레임 부른다 (입력 없음 = Vector3.zero)
    //  몸은 가는 방향으로 돈다
    public void Move(Vector3 direction)
    {
        if (!Step(direction, _moveSpeed)) return;

        if (direction != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), _turnSpeed * Time.deltaTime);
    }

    // 제자리에 서서 facing(y = 0) 쪽으로만 돈다 — 옛 조준 자세(CharacterAimPose) 캐릭터의 조준 · 사격 중 (조준 IK 캐릭터는 Strafe)
    //  회전은 빠르게(_holdTurnSpeed) — 마우스를 휙 돌려도 몸이 바로 따라오게
    public void Hold(Vector3 facing)
    {
        _velocity = Vector3.zero;

        if (facing != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), _holdTurnSpeed * Time.deltaTime);
    }

    // 조준하면서 걷기 (12-10 조준 IK 시범) — direction으로 느리게 걷고, 몸은 facing(카메라) 쪽을 본다
    //  다리가 걷는 방향을 보는 건 몸이 아니라 애니(CharacterAimRig 골반 비틀기) 몫
    public void Strafe(Vector3 direction, Vector3 facing)
    {
        Step(direction, _moveSpeed * _aimMoveScale);

        if (facing != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), _holdTurnSpeed * Time.deltaTime);
    }

    // 실제 한 걸음. NavMesh 위가 아니면 멈추고 false
    bool Step(Vector3 direction, float speed)
    {
        if (!_agent.enabled || !_agent.isOnNavMesh)
        {
            _velocity = Vector3.zero;
            return false;
        }

        _velocity = direction * speed;
        _agent.Move(_velocity * Time.deltaTime);
        return true;
    }

    // 세우기 (스폰 · 교체 이어받기). 켜진 오브젝트에서 부른다
    //   (agent는 켜지는 순간 그 자리에서 가장 가까운 NavMesh에 붙는다. 켜진 채로 옮기려면 Warp지만, 꺼져 있던 경우까지 한 모양으로 처리)
    public void Place(Vector3 position, Quaternion rotation)
    {
        _agent.enabled = false;

        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

        _agent.enabled = true;
        _velocity = Vector3.zero;
    }

    // 필드에서 빠질 때 — 멈추고 agent를 끈다
    public void Release()
    {
        _velocity = Vector3.zero;
        _agent.enabled = false;
    }
}
