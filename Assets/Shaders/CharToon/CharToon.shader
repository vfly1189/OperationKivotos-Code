// 캐릭터 전용 툰 셰이더 — NiloToon 분위기를 목표로 직접 작성.
//  기존 SimpleURPToonLitOutlineExample(NiloCat 무료 예제, MIT)을 대체한다. 입 텍스처 속성 이름은 MouthController 때문에 그대로 둔다.
//  참고한 기법 (docs/03_LookDev/LookDev.md 실험 10 · 10-2)
//   - 셀 명암 1단계 + 부드러운 경계 + 그림자 색 채도 올리기 : NiloToon · UTS3 Step/Feather
//   - 머리 하이라이트(Hair_Spec A) · 피부 그림자 붉게 · 명암 경계 띠 : NiloToon 풀옵션 방향 (비교안 B로 시험 후 합침)
//   - 마스크 G로 그림자 경계 밀기 : 블루 아카이브 캐릭터 마스크(_Mask.png G채널)
//   - 깊이 기반 림라이트 : NiloToon의 2D 림 (화면 깊이 차이로 실루엣 안쪽 테두리)
//   - 외곽선 = 반전 메시 + 픽셀 고정 굵기 + 재질 색 기반 선 색 : NiloToon 외곽선
//   - 받는 그림자 검사 위치 띄우기 · 외곽선 Z 밀기 : NiloCat 예제
Shader "OperationKivotos/CharToon"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        // 기본값은 "linearGrey" (선형 0.5). "gray"는 선형 색 공간에서 약 0.21로 읽혀 마스크 없는 재질이 그림자 쪽으로 치우친다
        [NoScaleOffset] _MaskMap("Mask (G = shadow tendency, 0.5 = neutral)", 2D) = "linearGrey" {}

        [Header(Cel Shade)]
        _CelMidPoint("Mid Point (half lambert)", Range(0, 1)) = 0.45
        _CelSoftness("Softness", Range(0.001, 0.3)) = 0.03
        _MaskShadowStrength("Mask G Strength", Range(0, 2)) = 1.0
        _ReceiveShadowAmount("Receive Shadow Amount", Range(0, 1)) = 1.0
        _ReceiveShadowPosOffset("Receive Shadow Test Offset (m)", Range(0, 1)) = 0.1

        [Header(Shadow Color)]
        _ShadowTint("Shadow Tint (multiply)", Color) = (0.78, 0.74, 0.86, 1)
        _ShadowSaturation("Shadow Saturation", Range(1, 3)) = 1.4
        _LookTintBlend("Follow Shared Shadow Tint (LookSettings)", Range(0, 1)) = 1

        [Header(Light)]
        _MainLightMax("Main Light Max Intensity", Range(0.5, 3)) = 1.0
        _AmbientStrength("Ambient Strength", Range(0, 2)) = 0.1
        _AdditionalLightStrength("Additional Light Strength", Range(0, 4)) = 1.0
        _AdditionalLightMax("Additional Light Max (sum)", Range(0, 3)) = 0.2

        [Header(Depth Rim Light)]
        _RimColor("Rim Color", Color) = (1, 1, 1, 1)
        _RimStrength("Rim Strength", Range(0, 2)) = 0.5
        _RimWidth("Rim Width (px)", Range(0, 8)) = 2.0
        _RimDepthThreshold("Rim Depth Threshold (m)", Range(0.01, 1)) = 0.08
        _RimLightDirMask("Rim Only Toward Light", Range(0, 1)) = 0.6

        [Header(Outline)]
        _OutlineColor("Outline Color (multiply)", Color) = (0.4, 0.36, 0.42, 1)
        _OutlineSaturation("Outline Saturation", Range(0, 3)) = 1.4
        _OutlineWidth("Outline Width (px)", Range(0, 4)) = 1.0
        [ToggleUI] _OutlineUseVertexAlpha("Width x Vertex Color A", Float) = 0
        _OutlineZOffset("Outline Z Offset (m)", Range(0, 0.1)) = 0.0001
        _InnerLineWeight("Inner Line Weight (screen-space)", Range(0, 1)) = 1

        [Header(Mouth Texture)]
        [ToggleUI] _UseMouthTex("Use Mouth Texture", Float) = 0
        _MouthTex("Mouth Atlas", 2D) = "white" {}
        _MouthTile("Mouth Tile (xy)", Vector) = (8, 8, 0, 0)
        _MouthOffset("Mouth Offset (xy, set by MouthController)", Vector) = (0, 0, 0, 0)
        _MouthRegion("Mouth UV Region (xMin, yMin, xMax, yMax)", Vector) = (0, 0, 0.25, 0.25)

        [Header(Hair Highlight)]
        [NoScaleOffset] _HairSpecMap("Hair Spec (A = strand mask)", 2D) = "black" {}
        _HairSpecColor("Hair Spec Color", Color) = (1, 1, 1, 1)
        _HairSpecStrength("Hair Spec Strength", Range(0, 2)) = 0.6
        _HairSpecThreshold("Hair Spec Threshold (N dot H)", Range(0, 1)) = 0.8
        _HairSpecSoftness("Hair Spec Softness", Range(0.001, 0.3)) = 0.05

        [Header(Skin Shadow)]
        _SkinShadowTint("Skin Shadow Tint (multiply)", Color) = (1.0, 0.78, 0.76, 1)
        _SkinShadowAmount("Skin Shadow Amount (0 on hair)", Range(0, 1)) = 1.0

        [Header(Shade Border)]
        _BorderColor("Border Color (multiply)", Color) = (1.0, 0.8, 0.8, 1)
        _BorderWidth("Border Width", Range(0.001, 0.2)) = 0.05
        _BorderStrength("Border Strength", Range(0, 1)) = 0.5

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
            #pragma vertex CharToonVertex
            #pragma fragment CharToonFragment

            #pragma shader_feature_local_fragment _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            #include "CharToonInput.hlsl"
            #include "CharToonForwardPass.hlsl"
            ENDHLSL
        }

        // 외곽선: LightMode가 SRPDefaultUnlit이면 URP가 기본 렌더러 기능 없이 같이 그린다
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CharToonOutlineVertex
            #pragma fragment CharToonOutlineFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "CharToonInput.hlsl"
            #include "CharToonOutlinePass.hlsl"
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

            #include "CharToonInput.hlsl"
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

            #include "CharToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        // SSAO · 깊이 림이 이 패스(깊이 프리패스)의 결과를 읽는다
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

            #include "CharToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }

        // TAA용 모션 벡터 — 외곽선만큼 부풀려 그린다 (CharToonMotionVectorsPass.hlsl 설명 참고)
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CharMotionVectorsVertex
            #pragma fragment CharMotionVectorsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            #include "CharToonInput.hlsl"
            #include "CharToonMotionVectorsPass.hlsl"
            ENDHLSL
        }

        // 화면 공간 안쪽 선용 캐릭터 버퍼 — URP 기본 렌더러는 이 LightMode를 그리지 않고, CharLineFeature만 그린다
        Pass
        {
            Name "CharLineNormals"
            Tags { "LightMode" = "CharLineNormals" }
            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CharLineNormalsVertex
            #pragma fragment CharLineNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            #include "CharToonInput.hlsl"
            #include "CharToonLineNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
