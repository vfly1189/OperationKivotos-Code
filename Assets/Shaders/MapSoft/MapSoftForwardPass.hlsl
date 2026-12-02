#ifndef MAP_SOFT_FORWARD_PASS_INCLUDED
#define MAP_SOFT_FORWARD_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord : TEXCOORD4;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings MapSoftVertex(Attributes input)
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
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(posInput);
#endif
    return output;
}

// 감싼 Lambert: N·L을 뒤쪽으로 _Wrap만큼 밀어서 명암 경계를 부드럽게 한다.
//  _Wrap 0 = 보통 Lambert (90°에서 0) / 0.5 ≒ Half-Lambert에 가까움 / 1 = 정반대 면에서야 0
half WrapDiffuse(half ndotl)
{
    return saturate((ndotl + _Wrap) / (1.0h + _Wrap));
}

half4 MapSoftFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 baseSample = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    half alpha = Alpha(baseSample.a, _BaseColor, _Cutoff);
    half3 albedo = StylizeAlbedo(baseSample.rgb * _BaseColor.rgb);

    half3 normalWS = NormalizeNormalPerPixel(input.normalWS);

    // LIGHT_LOOP_BEGIN 매크로가 inputData라는 이름을 직접 읽는다
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = normalWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
    half4 shadowMask = half4(1, 1, 1, 1);

    // SSAO — 간접광에는 그대로, 직접광에는 일부만
    half aoIndirect = 1.0h;
    half aoDirect = 1.0h;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    aoIndirect = ao.indirectAmbientOcclusion;
    aoDirect = lerp(1.0h, ao.directAmbientOcclusion, _SSAODirectStrength);
#endif

    // --- 해 (메인 라이트)
    // 1. 빛 받는 양(0~1) 하나로 합친다: 면 방향 × 받는 그림자 × 구석(SSAO)
    //    → 어떤 이유로 어두워지든 같은 규칙으로 색이 바뀐다
    //    면 방향은 감싼 Lambert를 넓게 한 번 더 끊는다(반셀) — 툰처럼 뚝 끊기진 않지만 면끼리 구분이 생긴다
    //    (_ShadeSoftness 0.5 · _ShadeMidPoint 0.5면 거의 끊지 않은 것과 같다)
    Light mainLight = GetMainLight(inputData.shadowCoord, input.positionWS, shadowMask);
    half face = WrapDiffuse(dot(normalWS, mainLight.direction));
    face = smoothstep(_ShadeMidPoint - _ShadeSoftness, _ShadeMidPoint + _ShadeSoftness, face);
    half lit = face * mainLight.shadowAttenuation * aoDirect;

    // 2. 어두울수록 재질 채도를 올린다 (그림자 속 색이 회색으로 탁해지지 않게)
    half3 shadowAlbedo = saturate(AdjustSaturation(albedo, _ShadowSaturation * LookMul(_LookMap).y));
    half3 surface = lerp(shadowAlbedo, albedo, lit);

    // 3. 빛 색은 그림자 색 → 해 색으로 이어진다 (그림자 속은 검정이 아니라 그림자 색)
    //    해 세기는 _MainLightMax까지만 (캐릭터 CharToon과 같은 규칙) — 흰 벽이 하얗게 날아가지 않게
    half3 sunColor = mainLight.color * min(1.0h, _MainLightMax / max(max(mainLight.color.r, mainLight.color.g), max(mainLight.color.b, 1e-3h)));
    half3 shadowColor = GetShadowColor();
    half3 lightColor = lerp(shadowColor, sunColor, lit);
    half3 color = surface * lightColor;

    // 4. 명암 경계 띠: 빛 받는 양이 절반쯤인 곳(면 경계 · 받는 그림자 가장자리)에 채도 높은 색을 섞는다
    //    4·lit·(1−lit)은 lit = 0.5에서 1, 0과 1에서 0
    half border = 4.0h * lit * (1.0h - lit);
    half3 borderColor = saturate(AdjustSaturation(albedo, 2.0h)) * _BorderColor.rgb * lerp(shadowColor, sunColor, 0.5h);
    color = lerp(color, borderColor, border * border * _BorderStrength);

    // --- 환경광 : 평평하게 더해 그림자 속이 죽지 않게 (방향은 SH로 아주 약하게만)
    color += surface * SampleSH(normalWS) * _AmbientStrength * aoIndirect;

    // --- 추가 조명 (가로등 등) : 감싼 Lambert로 더한다
#if defined(_ADDITIONAL_LIGHTS)
    uint lightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
    {
        Light dirLight = GetAdditionalLight(dirIndex, input.positionWS, shadowMask);
        half d = WrapDiffuse(dot(normalWS, dirLight.direction)) * dirLight.shadowAttenuation;
        color += albedo * dirLight.color * d * _AdditionalLightStrength;
    }
    #endif
    LIGHT_LOOP_BEGIN(lightCount)
        Light addLight = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
        half d = WrapDiffuse(dot(normalWS, addLight.direction)) * addLight.distanceAttenuation * addLight.shadowAttenuation;
        color += albedo * addLight.color * d * _AdditionalLightStrength;
    LIGHT_LOOP_END
#endif

    color = MixFog(color, input.fogFactor);
    return half4(color, alpha);
}

#endif
