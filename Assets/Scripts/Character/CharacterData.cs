using UnityEngine;

// 캐릭터 한 명의 "바뀌지 않는 정의" (12-10, docs/10_Character)
//  - 담는 것: 정체성(키 · 이름 · 학교 · 초상화) + 고유 무기 + 기본 스탯 + 레벨당 성장 배율
//  - 안 담는 것: 레벨 · 경험치 · 무기 강화 단계 · 인연 = 바뀌는 값 → 세이브 데이터 / 조준 자세(AimProfile) = 몸 데이터 → 프리팹 리그
//  - 필드는 전부 private + 읽기 전용 프로퍼티: 플레이 중 코드가 SO 값을 바꾸면 에셋 파일 자체가 바뀌기 때문
//  - 연결 방향: 프리팹(Character._data) → 이 SO. 이 SO는 프리팹을 모른다 (목록 화면에서 이름만 읽어도 모델이 끌려오지 않게)
//  쉽게 말하면: 학생 명부 한 장. "타고난 것"만 적고, 얼마나 자랐는지는 성장 기록부(세이브)에 적는다
[CreateAssetMenu(menuName = "Data/CharacterData")]
public class CharacterData : ScriptableObject
{
    [Header("정체성")]
    [SerializeField] string _key;             // "Hoshino" — 세이브 · 프리팹 주소("키_InGame")와 같은 값
    [SerializeField] string _displayName;     // "호시노"
    [SerializeField] School _school;
    [SerializeField] Sprite _portrait;        // Student_Portrait_키

    [Header("무기")]
    [SerializeField] WeaponData _weapon;      // 고유 무기 (00 V16) → 그 안에 종류(WeaponTypeData). 12-11 두 층

    //[Header("기본 스탯 (Lv1) — 임시 값, 00 V13에서 다듬음")]
    //[SerializeField] float _baseMaxHp = 1000f;
    //[SerializeField] float _baseAttack = 100f;
    //[SerializeField] float _baseDefense = 50f;

    //[Header("레벨당 성장 배율 — 스탯 = 기본 × (1 + 배율 × (레벨 − 1))")]
    //[SerializeField] float _maxHpGrowth = 0.1f;
    //[SerializeField] float _attackGrowth = 0.1f;
    //[SerializeField] float _defenseGrowth = 0.1f;

    public string Key => _key;
    public string DisplayName => _displayName;
    public School School => _school;
    public Sprite Portrait => _portrait;
    public WeaponData Weapon => _weapon;

    //// 레벨 → 그 레벨의 스탯. 세 함수 모두 Grow 하나를 거친다
    //public float MaxHpAt(int level) => Grow(_baseMaxHp, _maxHpGrowth, level);
    //public float AttackAt(int level) => Grow(_baseAttack, _attackGrowth, level);
    //public float DefenseAt(int level) => Grow(_baseDefense, _defenseGrowth, level);

    //// 힌트
    ////   1. level이 1보다 작으면 1로 (Mathf.Max) — 잘못된 세이브 값이 들어와도 기본 스탯 아래로 안 떨어지게
    ////   2. return baseValue * (1f + growth * (level - 1))
    ////   ※ static인 이유: 이 SO의 필드를 안 쓰고 받은 값만으로 계산 = 같은 입력이면 항상 같은 결과
    //static float Grow(float baseValue, float growth, int level)
    //{
    //    return baseValue;   // 임시
    //}
}
