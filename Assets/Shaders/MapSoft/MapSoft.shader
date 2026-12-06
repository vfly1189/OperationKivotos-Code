// 맵 전용 셰이더 — 툰 아님. 부드러운 명암 + 색이 살아 있는 그림자.
//  목표: 그림자 속이 회색으로 탁해지지 않고 재질 색(채도)이 잘 보이게.
//  참고한 기법 (docs/03_LookDev/LookDev.md 실험 9)
//   - 명암 경계를 부드럽게 감싸기(wrap Lambert) : Valve Half-Lambert의 일반화
//   - 그림자에 색 입히기 · 어두울수록 채도 올리기 : Survival Kids 렌더링 팁(Unity 블로그)의 색 그림자, 회화의 "그림자는 더 진한 색" 원칙
//   - 환경광을 그림자 속에 더해 입체감 유지 : RyShade · roitoon (배경용 반 툰)
//  나머지 패스(그림자 생성 · 깊이 · 깊이+노멀)는 URP 기본 패스 파일을 그대로 쓴다.
Shader "OperationKivotos/MapSoft"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0

        // 트림 시트용 노멀맵 (선택). 끄면 기존 맵 재질과 똑같다(키워드 없음 → 탄젠트 · 샘플 코드 자체가 빠짐)
        [Header(Normal Map  trim sheet)]
        [Toggle(_NORMALMAP)] _UseNormalMap("Use Normal Map", Float) = 0
        [Normal][NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1.0

        [Header(Albedo Stylize)]
        _AlbedoGamma("Gamma (1 = original, lower = brighter darks)", Range(0.3, 1.5)) = 1.0
        _AlbedoSaturation("Saturation (1 = original)", Range(0, 2)) = 1.0
        _AlbedoTint("Tint (multiply)", Color) = (1,1,1,1)

        [Header(Diffuse)]
        _Wrap("Wrap (0 = Lambert, 1 = light wraps to the back)", Range(0, 1)) = 0.3
        _ShadeMidPoint("Shade Mid Point (on wrapped diffuse)", Range(0, 1)) = 0.35
        _ShadeSoftness("Shade Softness (0.5 = no step)", Range(0.01, 0.5)) = 0.2

        [Header(Shadow  faces turned away and cast shadows and SSAO)]
        _ShadowColor("Shadow Color (used when no LookSettings)", Color) = (0.72, 0.76, 0.88, 1)
        _ShadowSaturation("Shadow Saturation (1 = same as lit)", Range(1, 3)) = 1.5
        _ShadowBrightness("Shadow Brightness x shared tint", Range(0.2, 1.5)) = 0.92

        [Header(Shade Border  same look as CharToon)]
        _BorderColor("Border Color (multiply)", Color) = (1.0, 0.8, 0.8, 1)
        _BorderStrength("Border Strength", Range(0, 1)) = 0.4

        [Header(Light)]
        _MainLightMax("Main Light Max Intensity", Range(0.5, 3)) = 1.7
        _AmbientStrength("Ambient Strength", Range(0, 2)) = 0.35
        _SSAODirectStrength("SSAO on Direct Light", Range(0, 1)) = 0.35
        _AdditionalLightStrength("Additional Light Strength", Range(0, 4)) = 1.0

        // 유리 · 발광 마스크 (선택, 12-06 밀레니엄). 끄면 기존 맵 재질과 똑같다(키워드 없음 → 코드 자체가 빠짐)
        //  마스크 = 트림 시트와 같은 UV 의 세 번째 텍스처(trim_sheet.py 가 굽는 _mask.png): R = 유리, G = 발광
        //  유리: 무광 재질 위에 하늘 반사(위 = 하늘색, 아래 = 땅색, 비스듬히 볼수록 세게) + 해 반짝임을 얹는다 — 그림자 속에서도 반사는 남음
        //  발광: 알베도 색을 그대로 더함(LED · 스크린이 그림자 속에서도 밝게)
        [Header(Glass and Emission Mask  trim sheet)]
        [Toggle(_GLASSMASK)] _UseGlassMask("Use Glass Mask", Float) = 0
        [NoScaleOffset] _MaskMap("Mask (R glass, G emission)", 2D) = "black" {}
        _GlassReflectMin("Glass Reflect (facing)", Range(0, 1)) = 0.1
        _GlassReflectMax("Glass Reflect (grazing)", Range(0, 1)) = 0.85
        _GlassFresnelPower("Glass Fresnel Power", Range(0.5, 8)) = 3
        _GlassSkyTop("Glass Sky Top", Color) = (0.42, 0.68, 0.95, 1)
        _GlassSkyHorizon("Glass Sky Horizon", Color) = (0.82, 0.92, 0.98, 1)
        _GlassGround("Glass Ground", Color) = (0.45, 0.50, 0.56, 1)
        _GlassHeightRange("Glass Height Range (world units, sky at top)", Range(5, 120)) = 40
        _GlassHeightBias("Glass Height Bias (low floors reflect street)", Range(0, 2)) = 0.9
        _GlassStreak("Glass Diagonal Streak", Range(0, 1)) = 0.35
        _GlassStreakPeriod("Glass Streak Period (world units)", Range(2, 60)) = 18
        _GlassSpecular("Glass Sun Glint", Range(0, 3)) = 1.2
        _GlassGlintSize("Glass Glint Size (higher = smaller)", Range(8, 512)) = 96
        _EmissionStrength("Emission Strength", Range(0, 3)) = 0.8

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        // 같은 평면에 겹친 판(바닥 위 페인트·모래 등)의 앞뒤 순서. 음수 = 카메라 쪽으로 당김.
        // 추출한 블루 아카이브 머티리얼에 같은 이름으로 값이 남아 있어 그대로 읽힌다. 기본 0 = 영향 없음.
        [Header(Depth Offset  coplanar layers)]
        _ZOffsetFactor("Depth Offset Factor", Float) = 0
        _ZOffsetUnits("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Unlit" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Offset [_ZOffsetFactor], [_ZOffsetUnits]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MapSoftVertex
            #pragma fragment MapSoftFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP   // 버텍스(탄젠트 전달) · 프래그먼트(샘플) 둘 다 써서 _fragment 아님
            #pragma shader_feature_local_fragment _GLASSMASK

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            #include "MapSoftInput.hlsl"
            #include "MapSoftForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "MapSoftInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            Offset [_ZOffsetFactor], [_ZOffsetUnits] // 깊이 프리패스도 같은 값이어야 본 패스와 깊이가 맞는다

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            #include "MapSoftInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        // SSAO가 이 패스의 노멀을 읽는다
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            Offset [_ZOffsetFactor], [_ZOffsetUnits]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            #include "MapSoftInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
