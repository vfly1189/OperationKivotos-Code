using UnityEngine;

// 캐릭터 "몸"의 대표. 캐릭터 프리팹(키_InGame) 루트에 붙인다 (docs/08_Field F1).
//  - 몸은 스스로 움직이지 않는다. 조종하는 쪽(PlayerController, 나중엔 AI)이 명령한다 = 조종과 몸 분리
//    쉽게 말하면: 몸은 인형, 조종은 인형을 쥔 손. 교체 = 손이 다른 인형을 쥐는 것 (언리얼의 Possess)
//  - 부품: CharacterMotor(이동 · 회전) · CharacterAnimator(애니메이션). F3에서 SkillSystem이 여기에 붙는다
//  - 필드에 나와 있는지 = gameObject 켜짐. 교체로 들어간 캐릭터는 꺼져 있다
[RequireComponent(typeof(CharacterMotor))]
public class Character : MonoBehaviour
{
    [SerializeField] string _key;                 // "Hoshino" — 세이브 데이터 · 주소("키_InGame")의 캐릭터 키와 같은 값
    [SerializeField] CharacterMotor _motor;
    [SerializeField] CharacterAnimator _animator;

    public string Key => _key;
    public CharacterMotor Motor => _motor;
    public CharacterAnimator Animator => _animator;
    public bool IsShown => gameObject.activeSelf;

    // 지정 위치 · 방향에 세우고 켠다 (스폰 · 교체로 나올 때)
    //  힌트: gameObject.SetActive(true) → _motor.Place(position, rotation)
    //   (순서: 켠 다음 Place — Place가 NavMeshAgent를 껐다 켜서 그 자리 NavMesh에 붙인다. 꺼진 오브젝트에선 agent가 안 켜짐)
    public void Show(Vector3 position, Quaternion rotation)
    {
        gameObject.SetActive(true);
        _motor.Place(position, rotation);
    }

    // 필드에서 뺀다 (교체로 들어갈 때 · 씬을 떠날 때)
    //  힌트: _motor.Release() → gameObject.SetActive(false)
    public void Hide()
    {
        _motor.Release();
        gameObject.SetActive(false);
    }
}
