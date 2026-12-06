#ifndef MAP_SOFT_FORWARD_PASS_INCLUDED
#define MAP_SOFT_FORWARD_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
#ifdef _NORMALMAP
    float4 tangentOS  : TANGENT;
#endif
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
#ifdef _NORMALMAP
    half4  tangentWS  : TEXCOORD5;   // xyz = 탄젠트, w = 비탄젠트 방향 부호(UV 뒤집힌 면)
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
#ifdef _NORMALMAP
    output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
#endif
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

#ifdef MAP_GROUND
    half alpha = 1.0h;
    half3 albedo = StylizeAlbedo(GroundAlbedo(input.uv, input.positionWS) * _BaseColor.rgb);   // MapGroundBlend.hlsl
#else
    half4 baseSample = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
    half alpha = Alpha(baseSample.a, _BaseColor, _Cutoff);
    half3 albedo = StylizeAlbedo(baseSample.rgb * _BaseColor.rgb);
#endif

#ifdef _NORMALMAP
    // 트림 시트 노멀(탄젠트 공간) → 월드. 이후 명암 · 그림자 경계 · SH 모두 이 노멀로 계산
    half3 normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    half3 bitangentWS = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
    half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangentWS, input.normalWS)));
#else
    half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
#endif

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

#if defined(_GLASSMASK) && !defined(MAP_GROUND)
    // --- 유리 · 발광 (마스크 R = 유리, G = 발광)
    //  무광 계산은 그대로 두고, 유리 자리만 '하늘이 비친 색' 으로 덮는다. 덮는 양 = 프레넬(정면은 적게, 비스듬히 볼수록 많이)
    //  반사색은 환경맵이 아니라 하늘 · 지평선 · 땅 세 색 그라데이션 → 씬 프로브에 상관없이 화풍이 일정하다
    half2 maskSample = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv).rg;
    half3 viewWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
    half3 reflectWS = reflect(-viewWS, normalWS);
    //  평평한 벽은 반사 방향이 한 가지라 한 색으로 뭉개진다 → 높이로 기울인다: 아래층은 길 · 맞은편 건물(어두움), 위층은 하늘
    half heightT = saturate(input.positionWS.y / _GlassHeightRange);
    half up = reflectWS.y + (heightT - 0.35h) * _GlassHeightBias;
    half3 sky = lerp(_GlassSkyHorizon.rgb, _GlassSkyTop.rgb, saturate(up * 1.6h));
    sky = lerp(sky, _GlassGround.rgb, saturate(-up * 4.0h));
    half fresnel = lerp(_GlassReflectMin, _GlassReflectMax, PositivePow(1.0h - saturate(dot(normalWS, viewWS)), _GlassFresnelPower));
    color = lerp(color, sky, fresnel * maskSample.r);
    //  사선 줄무늬: 카툰 유리의 약속 기호(굵은 줄 + 가는 줄). 월드 좌표로 그어서 이웃 창이 한 줄로 이어진다
    float streakPhase = frac(dot(input.positionWS.xyz, float3(0.7071, 0.9, 0.7071)) / _GlassStreakPeriod);
    half streak = smoothstep(0.0h, 0.015h, streakPhase) * (1.0h - smoothstep(0.09h, 0.105h, streakPhase))
                + 0.6h * smoothstep(0.15h, 0.16h, streakPhase) * (1.0h - smoothstep(0.185h, 0.195h, streakPhase));
    color = lerp(color, _GlassSkyHorizon.rgb, streak * _GlassStreak * maskSample.r);
    //  해 반짝임: 반사 방향이 해와 겹치는 곳에 작고 또렷한 점(그림자 속에선 꺼짐)
    half glint = PositivePow(saturate(dot(reflectWS, mainLight.direction)), _GlassGlintSize);
    color += sunColor * smoothstep(0.35h, 0.6h, glint) * _GlassSpecular * maskSample.r * mainLight.shadowAttenuation;
    color += albedo * maskSample.g * _EmissionStrength;
#endif

    color = MixFog(color, input.fogFactor);
    return half4(color, alpha);
}

#endif
