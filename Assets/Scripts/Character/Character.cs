using UnityEngine;

// 캐릭터 "몸"의 대표. 캐릭터 프리팹(키_InGame) 루트에 붙인다 (docs/08_Field F1).
//  - 몸은 스스로 움직이지 않는다. 조종하는 쪽(PlayerController, 나중엔 AI)이 명령한다 = 조종과 몸 분리
//    쉽게 말하면: 몸은 인형, 조종은 인형을 쥔 손. 교체 = 손이 다른 인형을 쥐는 것 (언리얼의 Possess)
//  - 부품: CharacterMotor(이동 · 회전) · CharacterAnimator(애니메이션) · CharacterAimRig(조준 자세) · CharacterWeapon(방아쇠). F3에서 SkillSystem이 여기에 붙는다
//  - 필드에 나와 있는지 = gameObject 켜짐. 교체로 들어간 캐릭터는 꺼져 있다
[RequireComponent(typeof(CharacterMotor))]
public class Character : MonoBehaviour
{
    [SerializeField] CharacterData _data;         // 이 캐릭터의 정의 — 키 · 이름 · 학교 · 무기 (docs/10_Character)
    [SerializeField] CharacterMotor _motor;
    [SerializeField] CharacterAnimator _animator;
    [SerializeField] CharacterAimPose _aimPose;   // 조준 자세 (상체 레이어 · 상체 고정 · 사격 중 위아래)
    [SerializeField] CharacterAimRig _aimRig;     // 조준 자세 IK판 (12-10, 인게임 12명) — 있으면 _aimPose 대신 쓴다
    [SerializeField] CharacterWeapon _weapon;     // 방아쇠 → 발사 시각 (12-10). 지금은 반동 모션만

    public string Key => _data.Key;               // "Hoshino" — 세이브 · 주소("키_InGame")와 같은 값
    public CharacterData Data => _data;
    public CharacterMotor Motor => _motor;
    public CharacterAnimator Animator => _animator;
    public CharacterAimPose AimPose => _aimPose;
    public CharacterAimRig AimRig => _aimRig;
    public CharacterWeapon Weapon => _weapon;
    public bool IsShown => gameObject.activeSelf;

    // 1회 조립 (생명주기 계약: Awake = 조립). 무기는 CharacterData 한 곳에만 적혀 있고, 여기서 몸의 무기에 넘긴다
    //  순서 걱정 없음: CharacterWeapon은 첫 SetTrigger 전까지 무기 데이터를 읽지 않는다 (OnEnable은 타이머만 초기화)
    void Awake()
    {
        if (_weapon != null && _data != null)
            _weapon.Init(_data.Weapon);
    }

    // 지정 위치 · 방향에 세우고 켠다 (스폰 · 교체로 나올 때)
    //  순서: 켠 다음 Place — Place가 NavMeshAgent를 껐다 켜서 그 자리 NavMesh에 붙인다 (꺼진 오브젝트에선 agent가 안 켜짐)
    public void Show(Vector3 position, Quaternion rotation)
    {
        gameObject.SetActive(true);
        _motor.Place(position, rotation);
    }

    // 필드에서 뺀다 (교체로 들어갈 때 · 씬을 떠날 때)
    public void Hide()
    {
        _motor.Release();
        gameObject.SetActive(false);
    }
}
