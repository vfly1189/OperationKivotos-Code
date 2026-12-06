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

    InputAction _moveAction;            // Player/Move (Vector2)
    InputAction[] _swapActions;         // Player/Swap1~3 → 파티 0~2번

    Party _party;
    Character _target;

    public Character Target => _target;

    // 파티 연결 — 씬 Prepare에서. 지금 Active를 조종하고, 교체 이벤트를 구독한다
    //  힌트: Unbind() 먼저(두 번 불려도 안전하게) → _party = party → _party.ActiveChanged += OnActiveChanged → Possess(_party.Active)
    public void Bind(Party party)
    {
        Unbind();

        _party = party;
        _party.ActiveChanged += OnActiveChanged;
        Possess(_party.Active);
    }

    //  힌트: _party가 null이 아니면 _party.ActiveChanged -= OnActiveChanged → _party = null → Possess(null)
    public void Unbind()
    {
        if (_party != null) _party.ActiveChanged -= OnActiveChanged;
        _party = null;
        Possess(null);
    }

    // 조종 대상 바꾸기
    //  힌트: _target = character   (옛 대상은 교체 때 Party가 Hide → Motor.Release로 이미 멈춘다)
    public void Possess(Character character)
    {
        _target = character;
    }

    //  힌트: Possess(next)
    void OnActiveChanged(Character prev, Character next)
    {
        Possess(next);
    }

    // 쓸 액션을 한 번 받아 둔다. Managers(Boot)가 먼저 깨어 있으므로 여기선 이미 Init이 끝난 상태
    //  힌트: var player = Managers.Input.Player
    //        → _moveAction = player.Move
    //        → _swapActions = new InputAction[] { player.Swap1, player.Swap2, player.Swap3 }
    //   (배열로 두는 이유: Update에서 i번 키 = 파티 i번으로 반복문 한 줄)
    void Awake()
    {
        InputSystem_Actions.PlayerActions player = Managers.Input.Player;
        _moveAction = player.Move;
        _swapActions = new InputAction[] { player.Swap1, player.Swap2, player.Swap3 };
    }

    //  힌트: Unbind()
    void OnDestroy()
    {
        Unbind();
    }

    //  힌트 순서
    //   1. _target == null이면 return
    //   2. 교체: for i → _swapActions[i].WasPressedThisFrame() && _party.TrySwap(i) 이면 return
    //      (성공한 프레임은 이동 안 함 — 이 줄에 닿으면 _target이 이미 새 캐릭터)
    //   3. Vector2 input = _moveAction.ReadValue<Vector2>()
    //   4. _target.Motor.Move(ToWorld(input))
    void Update()
    {
        if (_target == null || _moveAction == null) return;

        for (int i = 0; i < _swapActions.Length; i++)
        {
            if (_swapActions[i] != null && _swapActions[i].WasPressedThisFrame() && _party.TrySwap(i))
                return;
        }

        Vector2 input = _moveAction.ReadValue<Vector2>();
        _target.Motor.Move(ToWorld(input));
    }

    // 화면 입력(x = 오른쪽, y = 위) → 땅 위 방향
    //  힌트: Vector3 forward = _view.forward, right = _view.right → 둘 다 y = 0 → normalized
    //        → Vector3 dir = right * input.x + forward * input.y → Vector3.ClampMagnitude(dir, 1f) (대각선이 빨라지지 않게)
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
