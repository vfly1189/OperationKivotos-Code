// 이펙트 셰이더 공용 부분 — FX/Particle · FX/ToonStep (그리고 BALegacy가 함수만) 같이 쓴다.
//
// 파티클 정점 스트림 규칙 (새 이펙트는 이 순서로 맞춘다)
//   Position · Color · UV · Custom1.xyzw
//   Unity는 스트림을 빈틈없이 채워 넣으므로 → TEXCOORD0 = UV.xy + Custom1.xy / TEXCOORD1.xy = Custom1.zw
//   셰이더 안에서는 다시 묶어 custom = Custom1.xyzw 로 쓴다.
//
// Custom1 칸 (모든 새 이펙트 셰이더 공통) — 0이면 아무 효과 없음
//   x  = 디졸브 진행도 (0 → 1이면 사라짐)
//   y  = 추가 밝기 (밝기 × (1 + y))
//   zw = 모양 UV 이동
//   메쉬 렌더러처럼 Custom Data가 없는 곳은 TEXCOORD에 다른 값(라이트맵 UV 등)이 올 수 있어
//   셰이더마다 _UseCustomData를 꺼서 무시한다.
//
// 블렌드 — 프리멀티플라이 하나로 고정 (Blend One OneMinusSrcAlpha)
//   출력 rgb = 색 × 알파,  출력 a = 알파 × (1 − _Additive)
//   _Additive 0 → 일반 반투명, 1 → 더하기(배경을 안 가림). 그 사이는 섞임.
//   쉽게 말하면: 블렌드 방식을 머티리얼마다 바꾸지 않고, 슬라이더 하나로 "얼마나 빛처럼 더할지"만 정한다.
//   블렌드 상태가 하나라 이펙트 머티리얼끼리 렌더 상태 전환이 줄어드는 장점도 있다.
#ifndef OK_FX_COMMON_INCLUDED
#define OK_FX_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct FxAttributes
{
    float4 positionOS : POSITION;
    half4 color : COLOR;
    float4 uv0 : TEXCOORD0; // xy = UV, zw = Custom1.xy
    float2 uv1 : TEXCOORD1; // Custom1.zw
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FxVaryings
{
    float4 positionCS : SV_POSITION;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    float4 custom : TEXCOORD1; // Custom1.xyzw
    UNITY_VERTEX_OUTPUT_STEREO
};

FxVaryings FxVert(FxAttributes input)
{
    FxVaryings output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.color = input.color;
    output.uv = input.uv0.xy;
    output.custom = float4(input.uv0.zw, input.uv1);
    return output;
}

// 문턱값 깎기 (디졸브) — value가 threshold보다 크면 남고, 작으면 사라진다.
//  threshold 0 → 그대로, 1 → 전부 사라짐.
//  softness = 경계 폭. 0이면 딱 끊기는 경계(셀 느낌), 1이면 원래 그라데이션 그대로.
//  fwidth = 화면 한 픽셀 사이 값 변화량. 경계 폭을 최소 1픽셀로 잡아 계단(앨리어싱)을 막는다.
half FxStep(half value, half threshold, half softness)
{
    half width = max(softness, fwidth(value));
    return saturate((value - threshold) / max(width, 1e-4h));
}

half4 FxOutput(half3 rgb, half alpha, half additive)
{
    alpha = saturate(alpha);
    return half4(rgb * alpha, alpha * (1.0h - additive));
}

#endif
