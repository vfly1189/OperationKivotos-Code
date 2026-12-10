// Kivotos/BuildingPaint — 게임 화풍(원신풍 · 붕괴3rd풍) 건물 셰이더. 12-08 그림풍 시험본을 12-09 다시 꺼내 확장.
//  12-09 유저 선택 = 붕괴3rd풍(값 = Editor/Map/Blockout/BuildingGameStyle.cs). 원신풍(부드러운 세 톤 · 보라 그림자 · 칠한 듯한 텍스처)은
//  비교만 하고 탈락(값은 docs/08_Field/Map_Pipeline.md 5-8-1). 붕괴3rd풍 = 또렷한 두 톤 · 밝은 흰색 · 만화식 하이라이트 · 유리 사선 빛줄기.
//  Kivotos/Building과 입력 · 표면 · 패스가 같고, 빛 계산(BuildingPaintLighting.hlsl)과 _Paint* 속성만 다르다.
//  모든 패스에서 BUILDING_PAINT를 정의해야 CBUFFER가 같아진다(SRP Batcher).
Shader "Kivotos/BuildingPaint"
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

        [Header(Paint)]
        _PaintTexDetail("Photo Detail x", Range(0, 1)) = 0.45
        _PaintNormalScale("Normal x", Range(0, 2)) = 0.35
        _PaintShadowColor("Shadow Color", Color) = (0.55, 0.52, 0.78, 1)
        _PaintShadeEdge("Shade Edge", Range(0, 1)) = 0.45
        _PaintShadeSoft("Shade Softness", Range(0.01, 0.5)) = 0.12
        _PaintLightBoost("Light Boost", Range(0, 3)) = 1
        _PaintAmbient("Sky Ambient", Range(0, 2)) = 0.35
        _PaintSkyColor("Up Face Sky Color", Color) = (0.55, 0.7, 1, 1)
        _PaintSkyAmount("Up Face Sky Amount", Range(0, 1)) = 0.25
        _PaintUnderside("Underside Darken", Range(0, 1)) = 0.25
        _PaintGradHeight("Gradient Height (m)", Float) = 18
        _PaintGradBottom("Gradient Bottom", Color) = (0.86, 0.84, 0.92, 1)
        _PaintGradTop("Gradient Top", Color) = (1.04, 1.03, 1.02, 1)
        _PaintRimColor("Rim Color", Color) = (1, 0.92, 0.8, 1)
        _PaintRim("Rim", Range(0, 2)) = 0.4
        _PaintGlassTop("Glass Sky", Color) = (0.62, 0.8, 1, 1)
        _PaintGlassBottom("Glass Street", Color) = (0.22, 0.24, 0.34, 1)
        _PaintMidTone("Mid Tone (3 bands)", Range(0, 1)) = 0
        _PaintSaturation("Saturation", Range(0, 2)) = 1
        _PaintSpec("Toon Highlight", Range(0, 2)) = 0
        _PaintSpecSize("Highlight Size", Range(0, 1)) = 0.3
        _PaintSpecColor("Highlight Color", Color) = (1, 1, 1, 1)
        _PaintGlassStripe("Glass Stripes", Range(0, 1)) = 0
        _PaintGlassStripeSize("Glass Stripe Spacing (units)", Float) = 6
        _PaintGlassFloor("Glass Floor Lines", Range(0, 1)) = 0

        [HideInInspector] _Stylize("Stylize (0 real ~ 1 cel)", Range(0, 1)) = 0
        [HideInInspector] _StyleEdge("Shade Edge (N.L)", Range(-1, 1)) = 0
        [HideInInspector] _StyleSoft("Shade Softness", Range(0.001, 1)) = 0.2
        [HideInInspector] _StyleShadowSharp("Shadow Edge Width", Range(0.01, 0.5)) = 0.5
        [HideInInspector] _StyleShadowColor("Shade Color (rgb) + Amount (a)", Color) = (0.55, 0.6, 1, 0)
        [HideInInspector] _StyleRimColor("Rim Color (rgb) + Amount (a)", Color) = (1, 1, 1, 0)
        [HideInInspector] _StyleSpecToon("Toon Highlight", Range(0, 1)) = 0
        [HideInInspector] _StyleSaturation("Saturation", Range(0, 2)) = 1
        [HideInInspector] _GlassProbe("Glass Real Reflection (probe)", Range(0, 1)) = 0
        [HideInInspector] _WorldUV("World UV", Float) = 0
        [HideInInspector] _ZBiasFactor("Depth Bias Factor (- = in front)", Float) = 0
        [HideInInspector] _ZBiasUnits("Depth Bias Units (- = in front)", Float) = 0
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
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
            #pragma instancing_options renderinglayer

            #define BUILDING_PAINT
            #include "BuildingInput.hlsl"
            #include "BuildingPaintLighting.hlsl"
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #define BUILDING_PAINT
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
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #define BUILDING_PAINT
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
            #define BUILDING_PAINT
            #include "BuildingInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
