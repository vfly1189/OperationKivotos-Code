// 툰 스텝 이펙트 셰이더 — 텍스처 한 장의 R·G·B 채널에 역할을 나눠 담아, 단계가 딱 끊긴 셀 느낌의 타격 · 연기를 그린다.
//  텍스처 규칙 (Assets/Effects/Textures/FX_T_*Toon, sRGB 끔)
//   R = 모양 + 밝기. _ShapeCutoff 위가 보이는 영역, _ShadowThreshold 아래는 그림자 색
//   G = 강조색 영역. _AccentThreshold 위를 _AccentColor로 칠한다 (타격 중심의 흰 심 · 연기의 하이라이트)
//   B = 사라지는 순서. Custom1.x(디졸브)가 커지면 B가 작은 곳부터 꺼진다
//  쉽게 말하면: 한 장의 그림에 "어디가 모양이고 · 어디가 어둡고 · 어디가 강조이고 · 어디부터 꺼지는지"를 채널별로 적어 둔 것.
//  셀 경계는 전부 1픽셀 폭으로만 부드럽게(FxStep softness 0) — 계단은 막고 툰 느낌은 유지.
Shader "OperationKivotos/FX/ToonStep"
{
    Properties
    {
        [Header(Texture  R shape  G accent  B dissolve order)]
        _BaseMap("Toon Texture (RGB)", 2D) = "white" {}
        _BaseScroll("Scroll (UV per sec, xy)", Vector) = (0, 0, 0, 0)
        _ShapeCutoff("Shape Cutoff (R)", Range(0, 1)) = 0.05

        [Header(Color)]
        [HDR] _Color("Color", Color) = (1, 1, 1, 1)
        _ShadowColor("Shadow Color (multiply)", Color) = (0.55, 0.45, 0.6, 1)
        _ShadowThreshold("Shadow Threshold (R below = shadow)", Range(0, 1)) = 0.3
        [HDR] _AccentColor("Accent Color", Color) = (1, 1, 1, 1)
        _AccentThreshold("Accent Threshold (G above = accent)", Range(0, 1)) = 0.5
        _Intensity("Intensity", Range(0, 20)) = 1
        _Additive("Additive (0 = alpha blend, 1 = add)", Range(0, 1)) = 0

        [Header(Dissolve  by B)]
        _DissolveSoftness("Edge Softness (0 = hard)", Range(0, 1)) = 0

        [Header(Particle Custom Data  x dissolve  y brightness  zw uv offset)]
        [ToggleUI] _UseCustomData("Use Custom1", Float) = 1

        [Header(Render State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "FXToonStep"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FxVert
            #pragma fragment Frag

            #include "FXCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            // SRP Batcher 호환: 머티리얼 값은 전부 이 버퍼 안에
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BaseScroll;
                half _ShapeCutoff;
                half4 _Color;
                half4 _ShadowColor;
                half _ShadowThreshold;
                half4 _AccentColor;
                half _AccentThreshold;
                half _Intensity;
                half _Additive;
                half _DissolveSoftness;
                half _UseCustomData;
            CBUFFER_END

            half4 Frag(FxVaryings input) : SV_Target
            {
                float4 custom = input.custom * _UseCustomData;
                float2 uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw + _Time.y * _BaseScroll.xy + custom.zw;
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;

                // R — 모양(보이는가) · 그림자(어두운가)
                half visible = FxStep(tex.r, _ShapeCutoff, 0.0h);
                half lit = FxStep(tex.r, _ShadowThreshold, 0.0h);
                half3 color = _Color.rgb * input.color.rgb * lerp(_ShadowColor.rgb, 1.0h, lit);

                // G — 강조색
                half accent = FxStep(tex.g, _AccentThreshold, 0.0h);
                color = lerp(color, _AccentColor.rgb, accent);
                color *= _Intensity * (1.0h + custom.y);

                // B — 사라지는 순서
                half alpha = visible * FxStep(tex.b, custom.x, _DissolveSoftness) * _Color.a * input.color.a;
                return FxOutput(color, alpha, _Additive);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
