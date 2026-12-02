#ifndef CHAR_TOON_MOTION_VECTORS_PASS_INCLUDED
#define CHAR_TOON_MOTION_VECTORS_PASS_INCLUDED

// 모션 벡터 — TAA가 "이 픽셀이 지난 프레임에 어디 있었나"를 알게 해서 움직일 때도 이전 프레임을 이어 쓰게 한다.
//  없으면 움직이는 순간 TAA가 이전 프레임을 버리고 현재 프레임만 써서, 멈춤(섞여서 연함) ↔ 이동(진함) 사이에 외곽선이 깜빡인다.
//  URP ObjectMotionVectors.hlsl과 같은 계산에 하나를 더했다: 현재 · 이전 위치를 외곽선과 똑같이 부풀린다(CharOutlinePush).
//  → 몸 밖으로 튀어나온 외곽선 부분도 캐릭터의 움직임을 갖는다.
//  스킨드 메시는 이전 프레임 정점 위치를 TEXCOORD4로 받는다(unity_MotionVectorsParams.x == 1일 때).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

struct MotionAttributes
{
    float4 positionOS  : POSITION;
    float3 normalOS    : NORMAL;
    half4  color       : COLOR;      // a = 부위별 외곽선 굵기 (외곽선 패스와 같은 값)
    float2 texcoord    : TEXCOORD0;
    float3 positionOld : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct MotionVaryings
{
    float4 positionCS                 : SV_POSITION;
    float4 positionCSNoJitter         : POSITION_CS_NO_JITTER;
    float4 previousPositionCSNoJitter : PREV_POSITION_CS_NO_JITTER;
    float2 uv                         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

MotionVaryings CharMotionVectorsVertex(MotionAttributes input)
{
    MotionVaryings output = (MotionVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    // 현재 위치: 래스터용(지터 있음) · 모션 계산용(지터 없음) 둘 다 외곽선만큼 부풀린다
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.positionCS = CharOutlinePush(TransformWorldToHClip(positionWS),
                                        mul((float3x3)UNITY_MATRIX_VP, normalWS).xy, input.color.a);
    output.positionCSNoJitter = CharOutlinePush(mul(_NonJitteredViewProjMatrix, float4(positionWS, 1.0)),
                                                mul((float3x3)_NonJitteredViewProjMatrix, normalWS).xy, input.color.a);

    // 이전 위치: 스킨드 메시는 이전 프레임 정점, 아니면 같은 정점을 이전 행렬로
    float4 prevPositionOS = (unity_MotionVectorsParams.x == 1) ? float4(input.positionOld, 1.0) : input.positionOS;
    float3 prevPositionWS = mul(UNITY_PREV_MATRIX_M, prevPositionOS).xyz;
    float3 prevNormalWS = normalize(mul((float3x3)UNITY_PREV_MATRIX_M, input.normalOS));   // 균일 스케일 가정 — 방향만 쓴다
    output.previousPositionCSNoJitter = CharOutlinePush(mul(_PrevViewProjMatrix, float4(prevPositionWS, 1.0)),
                                                        mul((float3x3)_PrevViewProjMatrix, prevNormalWS).xy, input.color.a);

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    return output;
}

float4 CharMotionVectorsFragment(MotionVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    Alpha(SampleCharAlbedo(input.uv).a, half4(1, 1, 1, 1), _Cutoff);
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionCSNoJitter, input.previousPositionCSNoJitter), 0, 0);
}

#endif
