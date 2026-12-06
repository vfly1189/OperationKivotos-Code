// Kivotos/MapGlass — 사실풍 유리 셰이더 (12-06)
//  · 겉 = URP PBR 반사(반사 프로브 · 해 하이라이트) · 속 = 인테리어 매핑 가짜 방(emission)
//  · 메시 UV0 = 유리 면 안의 실제 m(면 왼쪽 아래 = 0) → 방 크기(m)로 나눠 방 칸. 탄젠트 = UV u 방향이어야 방 원근이 맞음
//  · 정점 색 = 면 정보(R · G 면 크기 ÷ 16 m · B 면 난수) → 테두리 · 창살 · 스팬드럴 · 블라인드가 면에 맞춰짐
//  · 방마다 난수: 불 켬 · 가구 · 블라인드 길이 · 벽 톤 (건물 위치도 섞어 같은 메시 여러 채가 달라 보임)
//  · ForwardPass 는 Kivotos/Map 과 공용, 표면 함수만 KivotosMapGlassSurface.hlsl
//  설계 문서: docs/08_Field/Look/MapShader_v2_Design.md §4 · 줄 설명: docs/08_Field/Look/KivotosMap_Shader.md §7
Shader "Kivotos/MapGlass"
{
    Properties
    {
        [Header(Glass Surface)]
        [MainColor] _BaseColor("Glass Color", Color) = (0.03, 0.04, 0.05, 1)
        _Metallic("Metallic (coated glass)", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.95
        _GlassTint("Transmission Tint", Color) = (0.85, 0.9, 0.92, 1)
        _Dirt("Dirt", Range(0, 1)) = 0.25
        _Broken("Broken Panes (Ruin)", Range(0, 1)) = 0
        _SandWall("Sand From Ground", Range(0, 1)) = 1
        _SandTop("Sand On Top Faces", Range(0, 1)) = 1

        [Header(Interior Rooms)]
        _RoomSize("Room W H (m) / Offset (m)", Vector) = (4, 3.2, 0, 0)
        _RoomDepth("Room Depth (m)", Float) = 5
        _WallColor("Wall", Color) = (0.78, 0.76, 0.72, 1)
        _FloorColor("Floor", Color) = (0.45, 0.42, 0.38, 1)
        _CeilColor("Ceiling", Color) = (0.85, 0.85, 0.83, 1)
        _FurnitureColor("Furniture", Color) = (0.35, 0.34, 0.33, 1)
        _FurnitureChance("Furniture Chance", Range(0, 1)) = 0.6
        _InteriorLight("Daylight Inside", Range(0, 1)) = 0.5
        [HDR] _LitColor("Lamp Light", Color) = (0.55, 0.5, 0.42, 1)
        _LitChance("Lit Room Chance", Range(0, 1)) = 0.35

        [Header(Blinds)]
        _BlindColor("Blind", Color) = (0.82, 0.8, 0.76, 1)
        _BlindChance("Blind Chance", Range(0, 1)) = 0.45
        _BlindSlat("Slat Spacing (m)", Float) = 0.05

        [Header(Frame and Mullions)]
        _MullionColor("Frame / Mullion", Color) = (0.3, 0.31, 0.32, 1)
        _Pane("Pane W H (m) / Frame (m) / Mullion (m)", Vector) = (0, 0, 0.05, 0.05)
        _MullionMetal("Frame Metallic", Range(0, 1)) = 0.6

        [Header(Spandrel)]
        _Spandrel("Bottom (m) / Top (m)", Vector) = (0, 0, 0, 0)
        _SpandrelColor("Spandrel", Color) = (0.2, 0.22, 0.24, 1)

        // URP 공용 패스가 찾는 값
        [HideInInspector] _BaseMap("Base", 2D) = "white" {}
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

            #include "KivotosMapGlassInput.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif
            #include "KivotosMapGlassSurface.hlsl"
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
            #include "KivotosMapGlassInput.hlsl"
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
            #include "KivotosMapGlassInput.hlsl"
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
            #include "KivotosMapGlassInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
