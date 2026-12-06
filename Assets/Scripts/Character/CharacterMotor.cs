using UnityEngine;
using UnityEngine.AI;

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

    Vector3 _velocity;   // 이번 프레임 이동 속도 (CharacterAnimator가 읽는다)

    public float Speed => _velocity.magnitude;
    public bool IsMoving => _velocity.sqrMagnitude > 0.0001f;

    //  힌트: _agent.updateRotation = false   (위치는 agent가, 회전은 Move가)
    void Awake()
    {
        _agent.updateRotation = false;
    }

    // 월드 방향(y = 0, 길이 0~1)으로 한 프레임 이동. 조종하는 쪽이 매 프레임 부른다 (입력 없음 = Vector3.zero)
    //  힌트 순서
    //   1. _agent.enabled && _agent.isOnNavMesh가 아니면 _velocity = 0 후 return (세우기 전 · NavMesh 없는 씬)
    //   2. _velocity = direction * _moveSpeed
    //   3. _agent.Move(_velocity * Time.deltaTime)   (transform.position을 직접 바꾸면 agent가 되돌린다)
    //   4. direction이 0이 아니면: transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), _turnSpeed * Time.deltaTime)
    public void Move(Vector3 direction)
    {
        if(!_agent.enabled || !_agent.isOnNavMesh)
        {
            _velocity = Vector3.zero;
            return;
        }

        _velocity = direction * _moveSpeed;
        _agent.Move(_velocity * Time.deltaTime);

        if(direction != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), _turnSpeed * Time.deltaTime);
    }

    // 세우기 (스폰 · 교체 이어받기). 켜진 오브젝트에서 부른다
    //  힌트: _agent.enabled = false → transform.SetPositionAndRotation(position, rotation) → _agent.enabled = true → _velocity = Vector3.zero
    //   (agent는 켜지는 순간 그 자리에서 가장 가까운 NavMesh에 붙는다. 켜진 채로 옮기려면 Warp지만, 꺼져 있던 경우까지 한 모양으로 처리)
    public void Place(Vector3 position, Quaternion rotation)
    {
        _agent.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        _agent.enabled = true;
        _velocity = Vector3.zero;
    }

    // 필드에서 빠질 때 — 멈추고 agent를 끈다
    //  힌트: _velocity = Vector3.zero → _agent.enabled = false
    public void Release()
    {
        _velocity = Vector3.zero;
        _agent.enabled = false;
    }
}
