#ifndef CHAR_TOON_FORWARD_PASS_INCLUDED
#define CHAR_TOON_FORWARD_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 texcoord   : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3  normalWS   : TEXCOORD2;
    half   fogFactor  : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings CharToonVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs posInput = GetVertexPositionInputs(input.positionOS.xyz);
    output.positionCS = posInput.positionCS;
    output.positionWS = posInput.positionWS;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    output.fogFactor = ComputeFogFactor(posInput.positionCS.z);
    return output;
}

// 값을 경계 하나로 끊는다. softness = 경계 양쪽으로 부드럽게 이어지는 폭
half CelStep(half value, half midPoint, half softness)
{
    return smoothstep(midPoint - softness, midPoint + softness, value);
}

// 해 색은 그대로 쓰되 세기는 _MainLightMax까지만 — 맵용으로 세게 둔 해(2.0)에 캐릭터가 하얗게 날아가지 않게
half3 ClampLightColor(half3 c)
{
    half peak = max(max(c.r, c.g), max(c.b, 1e-3h));
    return c * min(1.0h, _MainLightMax / peak);
}

// 깊이 림라이트 (NiloToon 방식)
//  노멀이 향하는 화면 방향으로 _RimWidth 픽셀 옆의 깊이를 읽는다.
//  그 자리가 나보다 충분히 멀면(= 실루엣 바로 안쪽) 테두리로 본다.
//  카메라 깊이 텍스처 필요 — SSAO(깊이+노멀 소스)가 깊이 프리패스를 돌려서 불투명 그리기 전에 준비돼 있다.
half DepthRim(float4 positionCS, float3 positionWS, half3 normalWS)
{
    float3 positionVS = TransformWorldToView(positionWS);
    float selfDepth = -positionVS.z;

    half3 normalVS = TransformWorldToViewNormal(normalWS, true);
    half2 dir = normalVS.xy;
    half len = length(dir);
    if (len < 1e-3h) return 0;
    dir /= len;

    // 픽셀 폭 → 뷰 공간 거리 (화면 높이 기준)
    float vsPerPixel = 2.0 * selfDepth / (UNITY_MATRIX_P._m11 * _ScreenParams.y);
    float3 offsetVS = positionVS + float3(dir * _RimWidth * vsPerPixel, 0);

    // 두 점을 같은 투영 행렬로 투영해 화면 UV 차이를 구한다
    //  (렌더 타깃 뒤집힘은 투영 행렬에 이미 들어 있다. 남은 건 픽셀 원점이 위인지 아래인지뿐)
    float4 csSelf = TransformWViewToHClip(positionVS);
    float4 csOff = TransformWViewToHClip(offsetVS);
    float2 ndcDelta = csOff.xy / csOff.w - csSelf.xy / csSelf.w;
    float2 uvDelta = ndcDelta * 0.5;
#if UNITY_UV_STARTS_AT_TOP
    uvDelta.y = -uvDelta.y;
#endif

    float2 uv = GetNormalizedScreenSpaceUV(positionCS) + uvDelta;
    float otherDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
    return smoothstep(_RimDepthThreshold, _RimDepthThreshold * 2.0, otherDepth - selfDepth);
}

half4 CharToonFragment(Varyings input, FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 baseSample = SampleCharAlbedo(input.uv);
    half alpha = Alpha(baseSample.a, half4(1, 1, 1, 1), _Cutoff);
    half3 albedo = baseSample.rgb;
    half mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv).g;

    // 양면(Cull Off)으로 그릴 때 뒷면은 노멀을 뒤집는다 — 치마 안쪽 · 머리 안쪽이 바깥 명암을 따라가지 않게
    half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
    normalWS = IS_FRONT_VFACE(isFrontFace, normalWS, -normalWS);

    // LIGHT_LOOP_BEGIN 매크로가 inputData라는 이름을 직접 읽는다
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = normalWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half4 shadowMask = half4(1, 1, 1, 1);

    // --- 해 (메인 라이트)
    // 받는 그림자는 해 쪽으로 조금 띄운 위치에서 검사 — 얼굴 · 머리에 생기는 지저분한 자기 그림자를 줄인다
    Light mainLight = GetMainLight();
    float3 shadowTestPosWS = input.positionWS + mainLight.direction * _ReceiveShadowPosOffset;
    half castShadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(shadowTestPosWS));
    castShadow = lerp(1.0h, castShadow, _ReceiveShadowAmount);

    // 1. 명암: Half-Lambert(0~1) + 마스크 G(그림자 경향)로 경계를 밀고 당긴 뒤 한 번 끊는다
    half halfLambert = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
    half shade = halfLambert + (mask - 0.5h) * _MaskShadowStrength;
    half lit = CelStep(shade, _CelMidPoint, _CelSoftness) * castShadow;

    // 2. 그림자 색: 재질 색의 채도를 올리고 색을 곱한다 (회색으로 탁해지지 않게)
    //    LookSettings 배율: 그림자 채도(y) · 그림자 밝기
    half4 look = LookMul(_LookChar);
    half shadowBrightness = LookMul(_LookShadow).x;
    half3 shadowAlbedo = saturate(AdjustSaturation(albedo, _ShadowSaturation * look.y)) * GetShadowTint() * shadowBrightness;
    // 피부 그림자 붉게: 피부색(따뜻하고 밝은 R > G > B)일수록 그림자를 붉은 쪽으로
    half skin = smoothstep(0.02h, 0.06h, albedo.r - albedo.g) * smoothstep(0.02h, 0.06h, albedo.g - albedo.b)
              * smoothstep(0.6h, 0.75h, albedo.r) * (1.0h - smoothstep(0.3h, 0.45h, albedo.r - albedo.b));
    shadowAlbedo *= lerp(half3(1, 1, 1), _SkinShadowTint.rgb, skin * _SkinShadowAmount);
    half3 lightColor = ClampLightColor(mainLight.color);
    // 피부만 노란기를 덜어낸다 (옷 · 머리 · 맵은 그대로)
    //  ① 따뜻한 해(파랑이 적음)가 피부를 누렇게 만들어서, 피부 픽셀에서는 해 색을 가장 밝은 채널 기준의 흰빛 쪽으로 당긴다(세기는 그대로)
    //  ② 원작 피부는 녹색이 조금 낮은 분홍기 살색 → 녹색 · 파랑을 살짝 내린다 (1, 0.93, 0.95)
    //  슬라이더 1 = 원작 캡처 피부색(G − B ≈ 16)에 맞춘 값. 2026-12-02 측정
    half skinNeutral = ((_LookActive > 0.5h) ? _LookCharSkin.x : 0.0h) * skin;
    half lightPeak = max(max(lightColor.r, lightColor.g), lightColor.b);
    lightColor = lerp(lightColor, lightPeak.xxx, skinNeutral);
    half3 color = lerp(shadowAlbedo, albedo, lit) * lightColor;
    color *= lerp(half3(1, 1, 1), half3(1.0h, 0.93h, 0.95h), skinNeutral);

    // 명암 경계 띠: 밝은 면과 그림자 사이 좁은 폭에 채도 높은 색을 섞는다 (애니메이션 채색의 경계선 느낌)
    half border = smoothstep(_CelMidPoint - _BorderWidth, _CelMidPoint, shade)
                * (1.0h - smoothstep(_CelMidPoint, _CelMidPoint + _BorderWidth, shade)) * castShadow;
    half3 borderColor = saturate(AdjustSaturation(albedo, 2.0h)) * _BorderColor.rgb * lightColor;
    color = lerp(color, borderColor, border * _BorderStrength);

    // 머리 하이라이트: N·H를 끊어서 띠를 만들고 머리카락 결 마스크(A)로 가른다. 밝은 면에서만
    half hairMask = SAMPLE_TEXTURE2D(_HairSpecMap, sampler_HairSpecMap, input.uv).a;
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half ndoth = saturate(dot(normalWS, SafeNormalize(mainLight.direction + viewDirWS)));
    half spec = CelStep(ndoth, _HairSpecThreshold, _HairSpecSoftness) * hairMask * lit;
    color += lerp(albedo, _HairSpecColor.rgb, 0.5h) * lightColor * spec * _HairSpecStrength * look.z;

    // --- 환경광: 방향 없이 평평하게 (SH의 평균값만) — 툰 명암 위에 그라데이션이 생기지 않게
    color += albedo * SampleSH(half3(0, 0, 0)) * _AmbientStrength;

    // --- 추가 조명 (가로등 · 스킬 빛): 같은 셀 규칙
    //  추가 "방향광"(두 번째 해)은 받지 않는다 — 툰 명암은 해가 둘이면 그림자 경계가 두 겹이 되고,
    //  맵 프리팹에 해가 하나 더 들어 있으면(보스 던전) 캐릭터만 빛을 두 번 받아 하얗게 날아간다.
    //  Forward+에서는 방향광이 아래 LIGHT_LOOP에 들어오지 않으므로, 별도 방향광 루프를 두지 않는 것으로 충분하다.
    //  빛을 전부 더한 뒤 세기를 _AdditionalLightMax까지만 — 보스 던전처럼 맵에 조명이 수십 개 있어도 캐릭터가 하얗게 날아가지 않게
#if defined(_ADDITIONAL_LIGHTS)
    half3 addSum = 0;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        half d = CelStep(dot(normalWS, addLight.direction) * 0.5h + 0.5h, _CelMidPoint, _CelSoftness)
               * addLight.distanceAttenuation * addLight.shadowAttenuation;
        addSum += addLight.color * d;
    LIGHT_LOOP_END
    half addPeak = max(max(addSum.r, addSum.g), max(addSum.b, 1e-3h));
    addSum *= min(1.0h, _AdditionalLightMax / addPeak);
    color += albedo * addSum * _AdditionalLightStrength;
#endif

    // --- 깊이 림라이트: 실루엣 안쪽 얇은 테두리. 해가 오는 쪽을 더 밝게 (_RimLightDirMask)
    half rim = DepthRim(input.positionCS, input.positionWS, normalWS);
    half3 lightDirVS = TransformWorldToViewDir(mainLight.direction, true);
    half3 normalVS = TransformWorldToViewNormal(normalWS, true);
    half towardLight = saturate(dot(normalVS.xy, lightDirVS.xy) * 0.5h + 0.5h);
    rim *= lerp(1.0h, towardLight, _RimLightDirMask);
    color += albedo * _RimColor.rgb * lightColor * rim * _RimStrength * look.w;

    color = MixFog(color, input.fogFactor);
    return half4(color, alpha);
}

#endif
