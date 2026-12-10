#ifndef KIVOTOS_BUILDING_LIGHTING_INCLUDED
#define KIVOTOS_BUILDING_LIGHTING_INCLUDED

// Kivotos/Building 빛 계산(사실풍) — URP UniversalFragmentPBR 그대로.
//  그림자 · 반사 프로브 · SSAO · 추가 광원 · 데칼이 URP Lit과 똑같이 동작한다.
//  사실감은 빛 계산이 아니라 표면(BuildingSurface의 노후화 + 마스크 AO)에서 만든다.
//  _Stylize > 0이면 아래 '애니 PBR'로(12-09, 건물 화풍 비교).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ── 애니 PBR(_Stylize > 0, 12-09) — 이환 · 젠레스 존 제로 같은 '사진 질감 + 그림 명암' ──
//  재료(알베도 · 거칠기 · 반사 · 환경광)는 PBR 그대로 두고, 해가 비추는 양만 계단으로 바꾼다.
//   ① 명암: N·L을 경계(_StyleEdge) ± 폭(_StyleSoft)으로 자름 → 빛 / 그늘 두 덩어리
//   ② 그림자: 그림자 맵 값도 같은 식으로 경계를 세움(_StyleShadowSharp)
//   ③ 그늘 색: 회색이 되지 않게 그늘 쪽에만 색(보라 · 하늘빛)을 더함 — 그림 그릴 때 그림자를 색으로 칠하는 것
//   ④ 반사점: PBR 하이라이트를 경계 있는 덩어리로(_StyleSpecToon)
//   ⑤ 테두리 빛: 비스듬히 보이는 모서리에 얇은 빛
//  _Stylize는 ①②를 사실 ↔ 계단 사이로 섞고 ③⑤의 세기를 곱한다 → 같은 재질로 '사실 0 · 이환 0.6 · 젠레스 1'.
// 쉽게 말하면: 사진으로 찍은 재료에, 빛과 그림자만 붓으로 다시 칠한 것.
half3 BuildingStyleSaturate(half3 c, half amount)
{
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    return max(lerp(l.xxx, c, amount), 0.0h);
}

half4 BuildingShadeStylized(InputData inputData, SurfaceData s)
{
    s.albedo = BuildingStyleSaturate(s.albedo, _StyleSaturation);
    BRDFData brdf;
    InitializeBRDFData(s.albedo, s.metallic, s.specular, s.smoothness, s.alpha, brdf);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, s);
    Light light = GetMainLight(inputData, shadowMask, aoFactor);
    MixRealtimeAndBakedGI(light, inputData.normalWS, inputData.bakedGI, aoFactor);
    half3 n = inputData.normalWS;
    half3 v = inputData.viewDirectionWS;

    // 환경광 + 환경 반사(PBR 그대로)
    half3 c = GlobalIllumination(brdf, (BRDFData)0, 0.0, inputData.bakedGI, aoFactor.indirectAmbientOcclusion,
                                 inputData.positionWS, n, v, inputData.normalizedScreenSpaceUV);

    // ①② 해가 비추는 양
    half NdotL = dot(n, light.direction);
    half sh = light.shadowAttenuation * light.distanceAttenuation;
    half toonN = smoothstep(_StyleEdge - _StyleSoft, _StyleEdge + _StyleSoft, NdotL);
    half toonS = smoothstep(0.5h - _StyleShadowSharp, 0.5h + _StyleShadowSharp, sh);
    half lit = lerp(saturate(NdotL) * sh, toonN * toonS, _Stylize);
    half3 radiance = light.color * lit;

    // ④ 반사점
    half specTerm = DirectBRDFSpecular(brdf, n, light.direction, v);
    specTerm = lerp(specTerm, smoothstep(0.8h, 1.2h, specTerm) * 3.0h, _StyleSpecToon);
    c += (brdf.diffuse + brdf.specular * specTerm) * radiance;

    // ③ 그늘 색(해 세기에 비례, 구석 어둠은 따름)
    half sunLum = dot(light.color, half3(0.2126h, 0.7152h, 0.0722h));
    c += brdf.diffuse * _StyleShadowColor.rgb * _StyleShadowColor.a * sunLum * (1.0h - lit) * _Stylize * aoFactor.indirectAmbientOcclusion;

    // ⑤ 테두리 빛(빛 받는 쪽이 더 세게)
    half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
    c += _StyleRimColor.rgb * _StyleRimColor.a * fres * lerp(0.35h, 1.0h, lit) * _Stylize;

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light addLight = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
        c += LightingPhysicallyBased(brdf, addLight, n, v);
    LIGHT_LOOP_END
#endif
    c += s.emission;
    return half4(c, s.alpha);
}

half4 BuildingShade(InputData inputData, SurfaceData s, float groundY)
{
    if (_Stylize > 0.001h) return BuildingShadeStylized(inputData, s);
    return UniversalFragmentPBR(inputData, s);
}

#endif
