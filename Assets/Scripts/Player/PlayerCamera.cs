using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어를 따라가는 카메라 (docs/08_Field F1 결정: Cinemachine).
//  - Cinemachine에 "누구를 따라갈지"만 넘긴다. 구도 · 거리 · 감쇠는 CinemachineCamera 인스펙터에서
//  - 씬마다 하나 (필드 · 던전 · 보스 구도가 다를 수 있다). Main Camera에는 CinemachineBrain
//  - 나중에 컷씬은 Timeline의 Cinemachine Track이 이 카메라 → 컷씬 카메라로 블렌드한다 (이 스크립트는 안 바뀜)
//
//  원신식 회전 (12-07, 유저 결정: 커서 잠금 · 거리 고정 · 건물에 가리면 앞으로 당김)
//  - 카메라 컴포넌트 셋: OrbitalFollow(캐릭터 둘레 구 위를 돎) · RotationComposer(캐릭터 가슴을 봄) · Deoccluder(건물에 가리면 당김)
//  - 여기서 하는 일 = 마우스 이동량(Player/Look)을 OrbitalFollow의 가로 · 세로 축 값에 더하기 + 커서 잠금
//  - 이동은 PlayerController가 "카메라가 보는 방향 = W"로 이미 계산한다 → 카메라만 돌면 이동도 따라 돈다
//  - 커서 잠금 = "카메라가 마우스를 쓰는 동안만"
//      잠금 조건 = 게임 입력 켜짐(UI 창이 막지 않음) && Alt 안 누름(Player/FreeCursor) && 창에 포커스
//      그 밖엔 커서를 풀고 회전도 멈춘다. 이 오브젝트가 꺼지거나 사라질 때도 푼다
//  쉽게 말하면: 캐릭터를 가운데 둔 공 표면 위에 카메라를 올려 두고, 마우스로 공을 굴린다
public class PlayerCamera : MonoBehaviour
{
    [SerializeField] CinemachineCamera _camera;
    [SerializeField] CinemachineOrbitalFollow _orbit;
    [SerializeField] Vector2 _sensitivity = new Vector2(0.12f, 0.08f);   // 마우스 1픽셀당 회전(도) — 가로 · 세로

    Party _party;
    InputAction _lookAction;         // Player/Look (마우스 이동량, 픽셀)
    InputAction _freeCursorAction;   // Player/FreeCursor (왼쪽 Alt — 누르는 동안 커서 보임)
    bool _rotating;                  // 지금 커서를 잠그고 회전 중인가

    void Awake()
    {
        InputSystem_Actions.PlayerActions player = Managers.Input.Player;
        _lookAction = player.Look;
        _freeCursorAction = player.FreeCursor;
    }

    void Update()
    {
        bool rotate = Managers.Input.GameInputEnabled && !_freeCursorAction.IsPressed() && Application.isFocused;
        if(rotate != _rotating)
        {
            SetCursorLocked(rotate);

            // 잠금이 바뀐 프레임의 이동량은 버린다 — 커서가 화면 가운데로 옮겨지며 큰 값이 한 번 튄다
            return;
        }

        if(!rotate)
        {
            return;
        }

        Vector2 delta = _lookAction.ReadValue<Vector2>();
        _orbit.HorizontalAxis.Value = WrapAngle(_orbit.HorizontalAxis.Value + delta.x * _sensitivity.x);

        // 마우스를 위로 = 카메라가 아래로 내려가 위를 봄(원신과 같음) → 세로 값에서 뺀다
        Vector2 range = _orbit.VerticalAxis.Range;
        _orbit.VerticalAxis.Value = Mathf.Clamp(_orbit.VerticalAxis.Value - delta.y * _sensitivity.y, range.x, range.y);
    }

    void SetCursorLocked(bool locked)
    {
        _rotating = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    static float WrapAngle(float degrees)
    {
        return Mathf.Repeat(degrees + 180f, 360f) - 180f;
    }

    // 힌트: Unbind() → _party = party → _party.ActiveChanged += OnActiveChanged → Follow(_party.Active, true)
    public void Bind(Party party)
    {
        Unbind();

        _party = party;
        _party.ActiveChanged += OnActiveChanged;
        Follow(_party.Active, true);
    }

    // 힌트: _party가 null이 아니면 -= OnActiveChanged → _party = null
    public void Unbind()
    {
        if(_party != null) _party.ActiveChanged -= OnActiveChanged;
        _party = null;

    }

    // 힌트: _camera.Follow = target != null ? target.transform : null
    //        snap이면 _camera.PreviousStateIsValid = false
    //   snap = 감쇠 없이 바로 그 자리로. 스폰 직후에 안 하면 카메라가 맵 원점에서 날아온다
    //   교체는 snap 안 함 — 새 캐릭터가 같은 자리에 서므로 거의 안 움직이고, 움직여도 감쇠로 부드럽게
    //   snap 때는 카메라를 캐릭터 등 뒤로 돌려 둔다 — 가로 축 0 = 월드 +Z를 보는 자리 → 값 = 캐릭터가 보는 방향(도)
    void Follow(Character target, bool snap)
    {
        _camera.Follow = target != null ? target.transform : null;

        if (snap)
        {
            if(target != null)
            {
                _orbit.HorizontalAxis.Value = WrapAngle(target.transform.eulerAngles.y);
            }

            _camera.PreviousStateIsValid = false;
        }
    }

    //  힌트: Follow(next, false)
    void OnActiveChanged(Character prev, Character next)
    {
        Follow(next, false);
    }

    // 씬이 내려가거나 꺼질 때 커서를 돌려준다 — 잠긴 채 Start 화면으로 가면 버튼을 못 누른다
    void OnDisable()
    {
        SetCursorLocked(false);
    }

    //  힌트: Unbind()
    void OnDestroy()
    {
        Unbind();
    }
}
