#ifndef KIVOTOS_NATURE_COMMON_INCLUDED
#define KIVOTOS_NATURE_COMMON_INCLUDED

// 자연물(잔디 · 풀잎 · 잎 · 물) 공용 (12-09, 젠레스 캠퍼스)
//  ① 노이즈: 월드 좌표 값 노이즈 · fbm — 바닥 얼룩, 풀 키, 물결이 전부 같은 함수
//  ② 잔디 색: 바닥과 풀잎 뿌리가 '같은 식'으로 색을 구해서, 풀이 바닥에서 자라난 것처럼 이어진다
//  ③ 셀 명암: 건물의 애니 PBR(BuildingLighting ①②③⑤)과 같은 값(경계 · 폭 · 그늘 색 · 테두리 빛)을 쓴다
//  쉽게 말하면: 건물과 같은 붓 · 같은 물감으로 풀 · 나무 · 물을 칠하려고 뽑아 둔 공용 팔레트.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float NatHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float NatNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = NatHash(i), b = NatHash(i + float2(1, 0)), c = NatHash(i + float2(0, 1)), d = NatHash(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float NatFbm(float2 p)
{
    float v = 0.0, a = 0.5;
    [unroll] for (int k = 0; k < 4; k++)
    {
        v += a * NatNoise(p);
        p = p * 2.03 + 17.1;
        a *= 0.5;
    }
    return v;
}

// 잔디 색 — 기본색에 큰 얼룩 세 겹: 진한 패치 · 밝은 패치 · 마른(누런) 패치. 경계는 좁은 smoothstep → 그림처럼 덩어리진 얼룩
//  p = (패치 크기 배율, 진한 양, 밝은 양, 마른 양)
half3 NatGrassColor(float2 xz, half3 baseCol, half3 darkCol, half3 lightCol, half3 dryCol, half4 p)
{
    float2 q = xz * p.x;
    half3 c = baseCol;
    c = lerp(c, darkCol, smoothstep(0.50h, 0.62h, (half)NatFbm(q)) * p.y);
    c = lerp(c, lightCol, smoothstep(0.56h, 0.68h, (half)NatFbm(q * 0.53 + 31.7)) * p.z);
    c = lerp(c, dryCol, smoothstep(0.64h, 0.74h, (half)NatFbm(q * 0.27 + 71.3)) * p.w);
    return c;
}

half3 NatSaturate(half3 c, half amount)
{
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    return max(lerp(l.xxx, c, amount), 0.0h);
}

// 셀 명암(shadowAmt = 받는 그림자 세기) — 해(계단) + 그림자(계단) + 환경광(SH) + 그늘 색 + 테두리 빛 + SSAO. lit = 해가 비추는 양(0~1, 반투과 · 반사점용)
half3 NatToon(half3 albedo, float3 positionWS, half3 n, half3 v, float2 screenUV,
              half edge, half soft, half shadowSharp, half4 shadeCol, half4 rimCol, half rimMul, half shadowAmt,
              out half lit, out Light light)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    light = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));
    half ao = 1.0h;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(screenUV);
    ao = aof.indirectAmbientOcclusion;
    light.color *= aof.directAmbientOcclusion;
#endif
    half NdotL = dot(n, light.direction);
    half toonN = smoothstep(edge - soft, edge + soft, NdotL);
    half toonS = lerp(1.0h, smoothstep(0.5h - shadowSharp, 0.5h + shadowSharp, light.shadowAttenuation), shadowAmt);   // shadowAmt < 1 = 남의 그림자를 덜 받음(나무 속 얼룩 줄이기)
    lit = toonN * toonS;

    half3 c = albedo * (SampleSH(n) * ao + light.color * lit);
    half sunLum = dot(light.color, half3(0.2126h, 0.7152h, 0.0722h));
    c += albedo * shadeCol.rgb * shadeCol.a * sunLum * (1.0h - lit) * ao;
    half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
    c += rimCol.rgb * rimCol.a * fres * lerp(0.35h, 1.0h, lit) * rimMul;

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light addLight = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        c += albedo * addLight.color * addLight.distanceAttenuation * addLight.shadowAttenuation * saturate(dot(n, addLight.direction));
    LIGHT_LOOP_END
#endif
    return c;
}

// 그림자 맵용 위치(바이어스 적용) — 그림자 패스 공용
float3 _LightDirection;
float3 _LightPosition;
float4 NatShadowPositionCS(float3 positionWS, float3 normalWS)
{
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDir = normalize(_LightPosition - positionWS);
#else
    float3 lightDir = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return positionCS;
}

#endif
