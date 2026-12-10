// Kivotos/Map — 사실풍 맵 셰이더 (12-06, MapSoft 대체 예정)
//  · 빛 계산 = URP PBR(UniversalFragmentPBR) 그대로 · 앞단(표면 만들기)만 우리 규칙: KivotosMapSurface.hlsl
//  · 메시 UV0 = 실제 m → _TileSize(m)로 나눠 사진 재질 무늬 크기를 어디서나 같게
//  · 마스크 1장 = R 금속 · G AO · B 디테일 마스크 · A 매끈함
//  · 반복 깨기 = 디테일 노멀(작은 잔결) + 월드 얼룩(몇 m 단위 밝기 흔들림)
//  · 때 = 바닥에서 위로 옅어지는 오염(물체 피벗 = 바닥) + 정점 색 R(처마 밑 · 모서리)
//  · 유리는 별도 셰이더 Kivotos/MapGlass(같은 ForwardPass, 표면 함수만 다름)
//  설계 문서: docs/08_Field/Look/MapShader_v2_Design.md §4 · 줄 설명: docs/08_Field/Look/KivotosMap_Shader.md
Shader "Kivotos/Map"
{
    Properties
    {
        [Header(Photo Material)]
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Calibration Tint", Color) = (1, 1, 1, 1)
        _TileSize("Tile Size (m)", Float) = 2
        _AlbedoContrast("Texture Contrast", Range(0, 1.5)) = 1
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        [NoScaleOffset] _MaskMap("Mask (R Metal G AO B Detail A Smooth)", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 1
        _OcclusionStrength("AO Strength", Range(0, 1)) = 1

        [Header(Break Repetition)]
        [Toggle(_DETAIL_NORMAL)] _UseDetail("Detail Normal", Float) = 1
        [NoScaleOffset][Normal] _DetailNormalMap("Detail Normal", 2D) = "bump" {}
        _DetailTileSize("Detail Tile Size (m)", Float) = 0.6
        _DetailNormalScale("Detail Normal Scale", Range(0, 2)) = 0.5
        _BlotchSize("Blotch Size (m)", Float) = 3
        _BlotchStrength("Blotch Strength", Range(0, 0.5)) = 0.08

        [Header(Grime)]
        _GrimeColor("Grime Color (multiply)", Color) = (0.55, 0.5, 0.45, 1)
        _GrimeHeight("Grime Height (m)", Float) = 1.2
        _GrimeStrength("Grime Strength", Range(0, 1)) = 0.5
        [Toggle(_GRIME_VERTEX)] _UseGrimeVertex("Grime From Vertex Color R", Float) = 0
        _GrimeVertexStrength("Vertex Grime Strength", Range(0, 1)) = 0.6
        _GrimeSmoothness("Grime Smoothness Mul", Range(0, 1)) = 0.6

        [Header(Emission)]
        [Toggle(_EMISSION)] _UseEmission("Emission", Float) = 0
        [NoScaleOffset] _EmissionMap("Emission", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Painted Look)]
        // 애니 배경풍 '그린 듯한 색 변화' (12-08) — 끄면 예전과 똑같음
        [Toggle(_PAINT)] _UsePaint("Painted Look", Float) = 0
        _PaintHeight("Gradient Height (units)", Float) = 12
        _PaintBottom("Bottom Color (multiply)", Color) = (0.84, 0.78, 0.84, 1)
        _PaintTop("Top Color (multiply)", Color) = (1.10, 1.08, 1.12, 1)
        _PaintWashSize("Color Wash Size (units)", Float) = 6
        _PaintWashStrength("Color Wash Strength", Range(0, 0.4)) = 0.10
        _PaintSky("Sky Bounce On Up Faces", Range(0, 1)) = 0.15
        _PaintUnderside("Underside Darken", Range(0, 1)) = 0.35
        _PaintStreak("Vertical Streaks", Range(0, 0.5)) = 0.12
        _PaintStreakSize("Streak Width (units)", Float) = 0.8
        _PaintShadowTint("Shadow Tint (hue)", Color) = (0.78, 0.74, 0.86, 1)
        _PaintShadowSaturation("Shadow Saturation", Range(1, 3)) = 1.4
        _PaintShadowAmount("Shadow Color Amount", Range(0, 1)) = 0.85
        _PaintFollowLook("Follow Shared Shadow Tint (LookSettings)", Range(0, 1)) = 1

        [Header(Sand Cover)]
        _SandWall("Sand From Ground", Range(0, 1)) = 1
        _SandTop("Sand On Top Faces", Range(0, 1)) = 1

        // URP 공용 패스(ShadowCaster · DepthOnly · DepthNormals)가 찾는 값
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
            Tags { "LightMode" = "UniversalForward" }
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex KivotosMapVertex
            #pragma fragment KivotosMapFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _DETAIL_NORMAL
            #pragma shader_feature_local_fragment _GRIME_VERTEX
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _PAINT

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

            #include "KivotosMapInput.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif
            #include "KivotosMapSurface.hlsl"
            #include "KivotosMapForwardPass.hlsl"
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
            #include "KivotosMapInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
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
            #include "KivotosMapInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            // SSAO · 데칼이 쓰는 노멀(정점 노멀 — 노멀맵 잔결까지 넣을 필요는 없음)
            Name "DepthNormals"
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
            #include "KivotosMapInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
