using UnityEngine;

// 무기 종류 (12-10 유저 분류)
public enum WeaponType
{
    AR,   // 돌격소총 연발 — 세리카 · 시로코 · 아스나 · 토키
    MG,   // 기관총 — 히나 · 노노미
    HG,   // 권총 — 아코
    SG,   // 샷건 — 호시노
    SR,   // 저격 — 카린 · 아루 · 이오리
    RG,   // 레일건 — 아리스
}

// 무기 종류 하나의 데이터 = 같은 종류 총이 같이 쓰는 사격 성질 (docs/09_Combat 5절, docs/10_Character)
//  - 12-11 두 층으로 나눔: 캐릭터 → 고유 무기(WeaponData) → 이 종류. 캐릭터는 이걸 직접 들지 않는다
//  - 코드는 하나, 차이는 데이터: 공속 · 단발/연발 · 한 번에 나가는 탄 수 · 퍼짐 · 사거리 · 탄 모양 · 소리
//  - 같은 종류면 소리도 같다 (12-11 유저 — 캐릭터 전용 원작 소리 없앰)
//  - 시작값은 WeaponBuilder가 처음 만들 때만 넣는다. 그 뒤엔 인스펙터에서 플레이하며 다듬는다 (다시 돌려도 안 덮음)
//  - SO = 바뀌지 않는 정의 → 필드는 감추고 읽기 전용 프로퍼티만 연다 (CharacterData와 같은 규칙)
//  쉽게 말하면: "이 종류의 총은 얼마나 빨리, 몇 알을, 얼마나 퍼지게, 어떤 소리로 쏘나"를 적은 카드
[CreateAssetMenu(menuName = "Data/WeaponTypeData")]
public class WeaponTypeData : ScriptableObject
{
    [Header("발사")]
    [SerializeField] WeaponType _type;
    [SerializeField] float _fireInterval = 0.1f;   // 발 사이 최소 간격 (초)
    [SerializeField] bool _semiAuto;                    // 단발: 꾹 눌러도 한 발 (다음 발은 다시 클릭)
    [SerializeField, Min(1)] int _pellets = 1;          // 한 번에 나가는 탄 수 (샷건)
    [SerializeField] float _spread = 1f;                  // 평시 퍼짐 = 조준점 둘레 원뿔 반각 (도)
    [SerializeField] float _aimSpread = 0.5f;          // 조준(우클릭) 중 퍼짐 (도)
    [SerializeField] float _range = 60f;                   // 사거리 (m). 이보다 멀면 허공 끝까지 탄만 날아감

    [Header("이펙트 (풀 · Party 스코프)")]
    [SerializeField] GameObject _muzzleFx;              // 총구 불꽃 (FxAutoReturn)
    [SerializeField] GameObject _tracerFx;              // 날아가는 탄 (BulletTracer)
    [SerializeField] GameObject _hitFx;                    // 맞은 곳 (FxAutoReturn). 허공이면 안 나옴
    [SerializeField] float _fxScale = 1f;                // 총구 · 맞은 곳 이펙트 크기 배율
    [SerializeField] float _tracerSpeed = 200f;      // 탄이 날아가는 속도 (m/초) — 판정은 이미 끝났고 눈에만 보이는 속도
    [SerializeField] float _tracerLength = 2f;      // 탄 꼬리 길이 (m)
    [SerializeField] float _tracerWidth = 0.03f;     // 탄 굵기 (m)
    // 이펙트 색은 여기 없다 — 캐릭터마다 다른 색이라 고유 무기(WeaponData.FxColor)에 (12-11)

    [Header("소리")]
    [SerializeField] AudioClip[] _shotSounds;         // 총소리. 여러 개면 매 발 무작위 (직전 것 제외) — 같은 소리 반복을 숨김
    [SerializeField] AudioClip _lastShotSound;     // 연발에서 방아쇠를 놓을 때 마지막 발을 이 소리로 바꿔 끼움 (꼬리가 긴 판). 비우면 안 바꿈
    [SerializeField, Range(0f, 1f)] float _shotVolume = 1f;   // 연발 무기는 낮게 — 겹쳐 울리니까

    public WeaponType Type => _type;
    public float FireInterval => _fireInterval;
    public bool SemiAuto => _semiAuto;
    public int Pellets => _pellets;
    public float Spread => _spread;
    public float AimSpread => _aimSpread;
    public float Range => _range;

    public GameObject MuzzleFx => _muzzleFx;
    public GameObject TracerFx => _tracerFx;
    public GameObject HitFx => _hitFx;
    public float FxScale => _fxScale;
    public float TracerSpeed => _tracerSpeed;
    public float TracerLength => _tracerLength;
    public float TracerWidth => _tracerWidth;

    public System.Collections.Generic.IReadOnlyList<AudioClip> ShotSounds => _shotSounds;
    public AudioClip LastShotSound => _lastShotSound;
    public float ShotVolume => _shotVolume;
}
