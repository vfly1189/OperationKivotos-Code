// Kivotos/Building — 12-08 새 건물(docs/08_Field/Concept/Remodel) 전용 셰이더(사실풍).
//  재질 값 = Blender 재질표(바탕색 + 사진 명암 + 노멀 + 거칠기) + 건물 마스크(UV2: 구운 AO).
//  노후화(큰 얼룩 · 바닥 때 · 빗물 자국 · 구석 때) 세기는 BuildingLook 컴포넌트가 장면 전체에 넣는다.
//  유리(_Glass) = 가짜 하늘 반사 + 인테리어 매핑(BuildingGlass.hlsl). 하늘 색은 BuildingLook 전역 값.
//  폭심(_RuinAmount) = 파괴된 도시 색 변화, 알파 클립(_ALPHATEST_ON) = 덩굴 카드.
//  그림풍은 Kivotos/BuildingPaint로 따로 보관(같은 입력 · 표면 코드 공유).
Shader "Kivotos/Building"
{
    Properties
    {
        [MainTexture] _BaseMap("Photo (명암만 씀)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.8, 0.8, 0.8, 1)
        _TexMean("Photo Mean Brightness", Range(0.02, 1)) = 0.5
        _TexDetail("Photo Detail", Range(0, 1)) = 1
        [Normal] _BumpMap("Normal (OpenGL)", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [NoScaleOffset] _RoughMap("Roughness Map", 2D) = "white" {}
        _RoughMapWeight("Use Roughness Map", Range(0, 1)) = 0
        _Roughness("Roughness", Range(0, 1)) = 0.7
        _Metallic("Metallic", Range(0, 1)) = 0
        [Toggle] _Glass("Glass", Float) = 0
        [NoScaleOffset] _MaskMap("Building Mask (UV2: R near AO, G wide AO)", 2D) = "white" {}
        [Toggle] _UseMask("Use Building Mask", Float) = 0
        _Weather("Weathering Amount", Range(0, 1)) = 1
        _AOStrength("Mask AO Strength", Range(0, 1)) = 1
        [Header(Glass)]
        _GlassF0("Glass Facing Reflectance", Range(0, 1)) = 0.25
        _GlassReflect("Glass Sky Reflection", Range(0, 2)) = 1
        _GlassReflTint("Glass Reflection Tint", Range(0, 1)) = 0.35
        _GlassSheen("Glass Sheen (anime streaks)", Range(0, 1)) = 0
        [Toggle] _Interior("Glass Interior", Float) = 1
        _RoomSize("Room (width, floor height, depth, pane width) m", Vector) = (4, 2.8, 3.5, 1)
        _InteriorTint("Interior Light Color", Color) = (1, 0.95, 0.88, 1)
        _InteriorLight("Interior Brightness", Range(0, 2)) = 0.5
        _PaneWarp("Pane Warp", Range(0, 0.2)) = 0.03
        [Header(Sand)]
        _SandAmount("Sand Amount (Abydos)", Range(0, 1)) = 0
        [Header(Ruin)]
        _RuinAmount("Ruin Amount (Destroyed City)", Range(0, 1)) = 0
        [Header(Anime PBR)]
        _Stylize("Stylize (0 real ~ 1 cel)", Range(0, 1)) = 0
        _StyleEdge("Shade Edge (N.L)", Range(-1, 1)) = 0
        _StyleSoft("Shade Softness", Range(0.001, 1)) = 0.2
        _StyleShadowSharp("Shadow Edge Width", Range(0.01, 0.5)) = 0.5
        _StyleShadowColor("Shade Color (rgb) + Amount (a)", Color) = (0.55, 0.6, 1, 0)
        _StyleRimColor("Rim Color (rgb) + Amount (a)", Color) = (1, 1, 1, 0)
        _StyleSpecToon("Toon Highlight", Range(0, 1)) = 0
        _StyleSaturation("Saturation", Range(0, 2)) = 1
        _GlassProbe("Glass Real Reflection (probe)", Range(0, 1)) = 0
        _WorldUV("World UV (1 / tile, units; 0 = mesh UV)", Float) = 0
        _ZBiasFactor("Depth Bias Factor (- = in front)", Float) = 0
        _ZBiasUnits("Depth Bias Units (- = in front)", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip (vine cards)", Float) = 0

        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [HideInInspector] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Offset [_ZBiasFactor], [_ZBiasUnits]   // 겹친 면 우선순위(12-09 z-fighting, 0 = 없음)
            Tags { "LightMode" = "UniversalForward" }
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BuildingVertex
            #pragma fragment BuildingFragment

            #pragma shader_feature_local _NORMALMAP

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma instancing_options renderinglayer

            #include "BuildingInput.hlsl"
            #include "BuildingLighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif
            #include "BuildingForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "BuildingInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Offset [_ZBiasFactor], [_ZBiasUnits]   // 겹친 면 우선순위(12-09 z-fighting, 0 = 없음)
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "BuildingInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Offset [_ZBiasFactor], [_ZBiasUnits]   // 겹친 면 우선순위(12-09 z-fighting, 0 = 없음)
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #include "BuildingInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
