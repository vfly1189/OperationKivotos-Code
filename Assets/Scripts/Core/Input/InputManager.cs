// 게임 입력의 유일한 주인 (docs/08_Field F1). Managers.Input으로 접근한다.
//  하는 일 두 가지
//   1. 입력 에셋 인스턴스를 딱 한 벌 만들어 쥔다 → 컨트롤러는 Managers.Input.Player.Move 처럼 여기서 빌려 읽는다
//   2. "지금 게임 입력을 받아도 되는가" 스위치 — UIManager 맨 위 창의 InputMode에 맞춰 Player 맵을 켜고 끈다
//      게임 맵이 꺼지면 ReadValue = 0, WasPressedThisFrame = false → 컨트롤러는 따로 막을 필요가 없다
//  - UI 맵은 건드리지 않는다 (EventSystem의 InputSystemUIInputModule이 따로 쓴다)
//
//  왜 생성 클래스(InputSystem_Actions)인가 (12-04 결정, Field_F1 9절)
//   - 씬이 입력 에셋을 인스펙터로 참조하면 Addressables 번들이 에셋을 한 벌 더 복사해 간다
//     → 켜는 객체와 읽는 객체가 갈려 키가 안 먹었다
//   - 생성 클래스는 여기서 new로 한 번만 만든다. 씬에는 입력 참조가 없다 → 복사될 것 자체가 없다
//   - 액션 이름은 코드 속성(Player.Move). 오타면 컴파일 에러 → 문자열 없음 조건도 그대로
//   - InputSystem_Actions.cs는 에셋(Assets/InputSystem_Actions)에서 자동 생성된다. 직접 고치지 말 것
//
//  쉽게 말하면: 리모컨은 여기 한 대뿐이고 다들 빌려 쓴다. 메인 전원 스위치도 여기 있다
public class InputManager
{
    InputSystem_Actions _actions;     // 입력 에셋의 유일한 인스턴스
    InputMode _mode = InputMode.Game;

    public InputMode Mode => _mode;
    public InputSystem_Actions.PlayerActions Player => _actions.Player;   // 게임 조작 액션 (Move · Swap1~3 …)
    public bool GameInputEnabled => _actions != null && _actions.Player.enabled;

    // Managers.Awake에서 한 번
    //  힌트 순서
    //   1. _actions = new InputSystem_Actions()   (이 순간 에셋 인스턴스가 만들어진다. 맵은 아직 전부 꺼짐)
    //   2. Apply(InputMode.Game)
    public void Init()
    {
        _actions = new InputSystem_Actions();
        Apply(InputMode.Game);
    }

    // UIManager가 맨 위 창이 바뀔 때마다 부른다
    //  Game · GameAndUI → 게임 맵 켬 / UIOnly → 끔
    //  힌트: _actions가 null이면 GameLog.LogError 후 return → _mode = mode
    //        → Game · GameAndUI면 _actions.Player.Enable(), 아니면 _actions.Player.Disable()
    //   (전에 쓴 본문에서 _gameMap 자리만 _actions.Player로 바뀐다)
    public void Apply(InputMode mode)
    {
        if(_actions == null)
        {
            GameLog.LogError("InputManager.Apply : _actions NULL");
            return;
        }

        if(mode == InputMode.Game || mode == InputMode.GameAndUI)
        {
            Player.Enable();
        }
        else if(mode == InputMode.UIOnly)
        {
            Player.Disable();
        }
        _mode = mode;
    }

    // Managers.OnDestroy(재생 종료)에서 한 번
    //  new로 만든 에셋은 Unity가 알아서 치우지 않는다 → 직접 정리
    //  생성 클래스는 맵이 켜진 채 사라지면 "Disable() has not been called" 경고를 낸다 → 끄고 버린다
    //  힌트: _actions가 null이면 return → _actions.Disable() → _actions.Dispose() → _actions = null
    public void Dispose()
    {
        if(_actions != null)
        {
            _actions.Disable();
            _actions.Dispose();
            _actions = null;
        }

        return;
    }
}
