// 블루 아카이브 추출 이펙트 호환용 정점 입력 — BALegacyMaster · BALegacyRGBStep 전용.
//  추출 프리팹의 파티클 정점 스트림: Position · Normal · Color · UV · UV2 · Custom1.xyzw · Custom2.xyzw
//   → TEXCOORD0 = UV.xy + UV2.xy / TEXCOORD1 = Custom1 / TEXCOORD2 = Custom2
//  UV2가 없는 렌더러는 한 칸씩 당겨진다(TEXCOORD0.zw = Custom1.xy, TEXCOORD1 = Custom1.zw + Custom2.xy).
//  새 이펙트는 이 파일이 아니라 FXCommon.hlsl의 입력 규칙(UV + Custom1)을 쓴다.
#ifndef OK_FX_BALEGACY_INPUT_INCLUDED
#define OK_FX_BALEGACY_INPUT_INCLUDED

#include "../FXCommon.hlsl"

struct BaFxAttributes
{
    float4 positionOS : POSITION;
    half4 color : COLOR;
    float4 uv0 : TEXCOORD0;     // xy = UV, zw = UV2
    float4 custom1 : TEXCOORD1; // 파티클 Custom1 (없으면 0)
    float4 custom2 : TEXCOORD2; // 파티클 Custom2 (없으면 0)
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct BaFxVaryings
{
    float4 positionCS : SV_POSITION;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    float4 custom1 : TEXCOORD1;
    float4 custom2 : TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
};

BaFxVaryings BaFxVert(BaFxAttributes input)
{
    BaFxVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.color = input.color;
    output.uv = input.uv0.xy;
    output.custom1 = input.custom1;
    output.custom2 = input.custom2;
    return output;
}

#endif
