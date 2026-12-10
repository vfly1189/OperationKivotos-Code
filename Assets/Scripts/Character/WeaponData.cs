using UnityEngine;

// 캐릭터 한 명의 고유 무기 (12-11, 00 V16 "캐릭터마다 무기 하나 고정, 강화 단계로만 성장")
//  - 두 층: CharacterData._weapon → 이 고유 무기 → _type(WeaponTypeData, 같은 종류끼리 공유하는 사격 성질 · 소리)
//  - 여기 = 그 캐릭터 무기만의 것. 지금은 종류 참조 + 이름 + 이펙트 색
//  - 강화 단계 · 단계별 수치 · 성장치는 피해가 생길 때(캐릭터 스탯과 같이) 이 자리에 넣는다 (12-11 유저 결정)
//    지금 강화 단계는 바뀌는 값이라 들어와도 세이브 데이터 쪽 — 여기는 "단계마다 얼마나"라는 표만
//  - 에셋 = Data/Weapons/{캐릭터키}_Weapon (12개)
//  쉽게 말하면: 종류 카드(AR · 샷건 …)가 "이런 총"이라면, 이건 "호시노의 그 총" 한 자루의 이름표
[CreateAssetMenu(menuName = "Data/WeaponData")]
public class WeaponData : ScriptableObject
{
    [SerializeField] WeaponTypeData _type;   // 사격 성질 · 이펙트 · 소리 (같은 종류끼리 공유)
    [SerializeField] string _displayName;    // 화면에 보일 무기 이름 ("호루스의 눈") — 12-11 옛 wpn_* 에셋에서 옮김
    [SerializeField] Color _fxColor = Color.white;   // 이펙트 색 (총구 · 탄 · 맞은 곳). 색 방향만 쓰고 밝기는 이펙트 재질이 냄 — 12-11 종류별 모양 + 캐릭터별 색

    // 나중 (피해 설계 때): 강화 단계별 수치 표 · 성장치

    public WeaponTypeData Type => _type;
    public string DisplayName => _displayName;
    public Color FxColor => _fxColor;
}
