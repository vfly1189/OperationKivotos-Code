using UnityEngine;

// Effect(EffectData) 실행 문맥. 플레이어 스킬은 SkillSystem으로 옮겨 갔고,
// 지금은 투사체 명중 시 효과(BulletController._onHitEffects)가 이 문맥으로 Effect를 돌린다.
public class AbilityContext
{
    public IAbilityCaster Caster;   // 스킬 시전자
    public GameObject CasterGO;     // 데미지 source 등 구체 참조
    public Transform Object;        // 시전 기준점 (총구 등)
    public GameObject Target;       // 대상 (없을 수도)
    public BaseStat CasterStat;     // 데미지 계산용
    public Vector3 TargetPoint;     // 착탄/조준 월드 좌표 (AoE·포격 등)
    public GameplayTagContainer Tags; // 캐스터 보유 태그 (게이트 판독·GrantsTags 부여 대상). 없으면 태그 제약 없음.
    public float CoolDown = -1f;

    public AbilityContext CloneAt(Vector3 point) => new AbilityContext
    {
        Caster = Caster,
        CasterGO = CasterGO,
        Object = Object,
        Target = Target,
        CasterStat = CasterStat,
        Tags = Tags,
        TargetPoint = point, //  이것만 교체
        CoolDown = CoolDown
    };
}
