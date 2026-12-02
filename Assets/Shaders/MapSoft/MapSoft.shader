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

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Unlit" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MapSoftVertex
            #pragma fragment MapSoftFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON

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
