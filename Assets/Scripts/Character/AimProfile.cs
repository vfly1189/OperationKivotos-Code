using UnityEngine;

// 캐릭터별 조준 자세 데이터 (12-10, 조준 IK — 인게임 12명)
//  - 구운 값(Baked): AimRigBuilder가 Attack_Ing 첫 프레임(= 겨눈 자세)에서 읽어 채운다. 손으로 고치지 않는다
//  - 보정 값(Tuning): 캐릭터마다 어색한 부분을 인스펙터에서 맞춘다. 플레이 중 바꿔도 바로 반영. 굽기를 다시 돌려도 안 지워진다
//  쉽게 말하면: "이 캐릭터는 총을 가슴 앞 어디에 어떤 각도로 들고, 손은 총의 어디를 쥐나"를 적은 카드
[CreateAssetMenu(menuName = "Data/AimProfile")]
public class AimProfile : ScriptableObject
{
    [Header("Baked (AimRigBuilder) — 전부 Animator 루트 기준")]
    public Quaternion SpineRotation = Quaternion.identity;   // 겨눈 자세 Spine 회전
    public Quaternion Spine1Rotation = Quaternion.identity;  // 겨눈 자세 Spine1 회전 (허리 비틀기를 나눠 맡은 뒤 가슴을 다시 조준 방향으로)
    public Vector3 GunPosition;                              // 총 뼈 위치 = Spine에서 얼마나 떨어졌나 (루트 축)
    public Quaternion GunRotation = Quaternion.identity;     // 총 뼈 회전
    public Vector3 RightHandPosition;                        // 오른손 = 총 기준 위치 · 회전
    public Quaternion RightHandRotation = Quaternion.identity;
    public Vector3 LeftHandPosition;                         // 왼손 = 총 기준 위치 · 회전
    public Quaternion LeftHandRotation = Quaternion.identity;
    public Vector3 RightElbowPosition;                       // 팔꿈치 방향 힌트 = Spine1(가슴) 기준 위치
    public Vector3 LeftElbowPosition;
    public bool RightHandFree;                               // 총을 안 쥔 손 (사격 자세에서 총과 40cm 넘게 떨어짐 — 토키 가방 손)
    public bool LeftHandFree;                                //  → IK 안 함 + 상체 레이어 마스크에서 그 팔을 빼서 Idle · Move대로 흔들림
    public Vector3 HeadForward = Vector3.forward;           // 얼굴 정면 = 머리 뼈 기준 축 (Idle에서 루트 정면)
    public Vector3[] AttachedPositions = new Vector3[0];     // 액세서리(bone_AccRoot — 방패 · 권총 등) = 총 기준 위치 · 회전
    public Quaternion[] AttachedRotations = new Quaternion[0];   //  총과 한 덩어리로 움직인다 (손이 총을 따라가니 손에 든 것도 같이)
    public float RecoilBack;                                 // 한 발 반동: 총이 뒤로 밀리는 거리 (m) — 원작 Attack_Ing에서 발사(AbilityBeat) 직후 3프레임 최대값의 평균
    public float RecoilPitch;                                // 한 발 반동: 총구가 들리는 각도 (도, + = 위)
    public float RecoilReturn = 0.12f;                       // 반동이 돌아오는 시간 상수 (초) — 원작에서 최대 → 절반까지 걸린 시간으로

    [Header("Tuning")]
    public Vector3 GunOffset;                                // 총 위치 보정 (조준 틀 기준 = 루트 축, m)
    public Vector3 GunAngleOffset;                           // 총 각도 보정 (조준 틀 기준, 도)
    public Vector3 RightElbowOffset;                         // 팔꿈치 힌트 보정 (조준 틀 기준, m)
    public Vector3 LeftElbowOffset;
    [Range(0f, 1f)] public float PitchSpine = 1f;            // 위아래 조준 중 상체가 숙이는 비율 (나머지는 팔이 맡음)
    [Range(0f, 1f)] public float PelvisShare = 0.25f;        // 옆 · 대각선으로 걸을 때 골반이 걷는 방향으로 도는 비율 (나머지는 발 궤적만 돌림 = 몸통은 정면)
    [Range(0f, 1f)] public float WaistShare = 0.5f;          // 골반 비틀기 중 허리(Spine)가 나눠 맡는 비율 — 골반 · 허리 관절 하나에 몰리면 치마가 벌어짐
    public float TwistSpeed = 540f;                          // 발 궤적 방향이 따라가는 속도 (도/초)
    [Range(0.2f, 2f)] public float StrideScale = 1f;         // 보폭 배율 (1 = 이동 속도에 맞춘 보폭)
    public float PivotSmoothTime = 0.15f;                    // 총 중심이 몸 높이를 따라가는 시간 (초) — 걸음 흔들림을 걸러냄
    [Range(0f, 1f)] public float HeadAim = 0f;               // 머리가 조준 방향을 보는 정도 (0 = 사격 자세 그대로)
    [Range(0f, 90f)] public float MaxHeadAngle = 60f;        // 머리가 돌아가는 최대 각도 (도)
    [Range(0f, 3f)] public float RecoilScale = 1f;           // 반동 배율 (1 = 원작 크기)
    [Range(0f, 1f)] public float RecoilSpine = 0.3f;         // 반동으로 총구가 들릴 때 상체가 같이 들리는 비율 (나머지는 팔 · 손목)
    [Range(0f, 1f)] public float SwayAmount = 0.6f;          // 서 있을 때 Idle 숨쉬기를 상체에 얼마나 얹을지 (0 = 완전 고정). 총구는 그대로 크로스헤어
    public float SwayAverageTime = 0.6f;                     // 숨쉬기를 골라낼 "느린 평균" 시간 (초) — 이보다 느린 움직임은 자세로 보고 뺀다
}
