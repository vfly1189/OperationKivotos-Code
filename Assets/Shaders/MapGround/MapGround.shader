// 월드 바닥 셰이더 — MapSoft와 같은 빛 계산, 색만 "땅 · 테두리 · 길" 세 그림을 거리 마스크로 섞어서 만든다.
//  자세한 설명: MapGroundBlend.hlsl · docs/08_Field/World_Mood.md "② 바닥 다시"
//  조각마다 다른 마스크(_SurfaceMask)는 MaterialPropertyBlock으로 넣는다 (재질은 지역마다 하나).
Shader "OperationKivotos/MapGround"
{
    Properties
    {
        [Header(Layers  world space tiling)]
        [NoScaleOffset] _GroundTex("Ground", 2D) = "white" {}
        _GroundTile("Ground Tile (units)", Float) = 8
        [NoScaleOffset] _EdgeTex("Edge (sidewalk cells)", 2D) = "white" {}
        _EdgeTile("Edge Tile (units)", Float) = 8
        [NoScaleOffset] _PathTex("Path (road cells)", 2D) = "white" {}
        _PathTile("Path Tile (units)", Float) = 8
        [NoScaleOffset] _NoiseTex("Noise (R wobble, G macro)", 2D) = "gray" {}
        _NoiseTile("Noise Tile (units)", Float) = 8
        _MacroTile("Macro Tile (units)", Float) = 40
        _MacroStrength("Macro Strength", Range(0, 0.3)) = 0.06

        [Header(Shape)]
        [NoScaleOffset] _SurfaceMask("Surface Mask (set per chunk)", 2D) = "white" {}
        _MaskRange("Mask Range (units, = WorldSurfaceMask.Range)", Float) = 4
        _EdgeNoise("Edge Noise (units)", Range(0, 2)) = 0.5
        _Soft("Edge Softness (units)", Range(0, 1)) = 0.15
        _WearWidth("Wear Width (units)", Range(0, 4)) = 1.0
        _WearStrength("Wear Strength", Range(0, 1)) = 0.3
        _WearColor("Wear Color (multiply)", Color) = (0.85, 0.8, 0.75, 1)

        [Header(Lines  from paved border inward)]
        _LineColor("Line 1 Color (a = on)", Color) = (1, 1, 1, 0)
        _LineWidth("Line 1 Width", Float) = 0.15
        _LineOffset("Line 1 Offset", Float) = 0.1
        _Line2Color("Line 2 Color (a = on)", Color) = (0.2, 0.75, 0.95, 0)
        _Line2Width("Line 2 Width", Float) = 0.08
        _Line2Offset("Line 2 Offset", Float) = 0.3
        [MaterialToggle] _Line2OnPath("Line 2 follows Road edge (off = paved edge)", Float) = 0

        [Header(MapSoft)]
        [HideInInspector] _BaseMap("Albedo", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _AlbedoGamma("Gamma", Range(0.3, 1.5)) = 1.0
        _AlbedoSaturation("Saturation", Range(0, 2)) = 1.0
        _AlbedoTint("Tint (multiply)", Color) = (1,1,1,1)
        _Wrap("Wrap", Range(0, 1)) = 0.3
        _ShadeMidPoint("Shade Mid Point", Range(0, 1)) = 0.35
        _ShadeSoftness("Shade Softness", Range(0.01, 0.5)) = 0.2
        _ShadowColor("Shadow Color", Color) = (0.72, 0.76, 0.88, 1)
        _ShadowSaturation("Shadow Saturation", Range(1, 3)) = 1.5
        _ShadowBrightness("Shadow Brightness", Range(0.2, 1.5)) = 0.92
        _BorderColor("Border Color", Color) = (1.0, 0.8, 0.8, 1)
        _BorderStrength("Border Strength", Range(0, 1)) = 0.4
        _MainLightMax("Main Light Max Intensity", Range(0.5, 3)) = 1.7
        _AmbientStrength("Ambient Strength", Range(0, 2)) = 0.35
        _SSAODirectStrength("SSAO on Direct Light", Range(0, 1)) = 0.35
        _AdditionalLightStrength("Additional Light Strength", Range(0, 4)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Unlit" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MapSoftVertex
            #pragma fragment MapSoftFragment
            #define MAP_GROUND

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

            #include "../MapSoft/MapSoftInput.hlsl"
            #include "MapGroundBlend.hlsl"
            #include "../MapSoft/MapSoftForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #define MAP_GROUND
            #pragma multi_compile_instancing
            #include "../MapSoft/MapSoftInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #define MAP_GROUND
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include "../MapSoft/MapSoftInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
