// 범용 이펙트 셰이더 — 흑백 모양 텍스처에 색을 입혀 그린다. 글로우 · 링 · 별빛 · 불꽃 · 총구 화염용.
//  텍스처 규칙: R 한 채널 = 모양 (Assets/Effects/Textures의 흑백 텍스처, Single Channel R · sRGB 끔)
//
// 그리는 순서
//  1) 흔들기: 노이즈 텍스처(0.5 = 안 움직임)로 UV를 흔든다 — 불꽃이 일렁이는 느낌
//  2) 모양: _BaseMap R. 흘리기(_BaseScroll) + Custom1.zw 이동
//  3) 마스크: _MaskMap R을 곱해 모양을 잘라낸다 (없으면 흰색 = 그대로)
//  4) 디졸브: 모양값을 Custom1.x 문턱으로 깎는다. _DissolveSoftness 1 = 원래 그라데이션, 0 = 딱 끊긴 툰 경계
//  5) 색: _Color × 파티클 색 × _Intensity × (1 + Custom1.y)
//  쉽게 말하면: "흑백 도장(모양)을 찍고, 색을 칠하고, 시간에 따라 갉아먹는" 셰이더.
Shader "OperationKivotos/FX/Particle"
{
    Properties
    {
        [Header(Shape)]
        _BaseMap("Shape (R)", 2D) = "white" {}
        _BaseScroll("Shape Scroll (UV per sec, xy)", Vector) = (0, 0, 0, 0)
        _MaskMap("Mask (R, optional)", 2D) = "white" {}
        _MaskScroll("Mask Scroll (UV per sec, xy)", Vector) = (0, 0, 0, 0)

        [Header(Wobble)]
        _NoiseMap("Noise (R, 0.5 = none)", 2D) = "linearGrey" {}
        _NoiseScroll("Noise Scroll (UV per sec, xy)", Vector) = (0, 0, 0, 0)
        _NoiseStrength("Wobble Strength", Range(0, 0.5)) = 0

        [Header(Color)]
        [HDR] _Color("Color", Color) = (1, 1, 1, 1)
        _Intensity("Intensity", Range(0, 20)) = 1
        _Additive("Additive (0 = alpha blend, 1 = add)", Range(0, 1)) = 1

        [Header(Dissolve)]
        _DissolveSoftness("Edge Softness (1 = gradient, 0 = hard)", Range(0, 1)) = 1

        [Header(Particle Custom Data  x dissolve  y brightness  zw shape offset)]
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
            Name "FXParticle"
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

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            // SRP Batcher 호환: 머티리얼 값은 전부 이 버퍼 안에
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _BaseScroll;
                float4 _MaskMap_ST, _MaskScroll;
                float4 _NoiseMap_ST, _NoiseScroll;
                half _NoiseStrength;
                half4 _Color;
                half _Intensity;
                half _Additive;
                half _DissolveSoftness;
                half _UseCustomData;
            CBUFFER_END

            // 타일링 · 오프셋(머티리얼의 Tiling/Offset 칸) + 시간에 따른 흘리기
            float2 TileScroll(float2 uv, float4 st, float4 scroll)
            {
                return uv * st.xy + st.zw + _Time.y * scroll.xy;
            }

            half4 Frag(FxVaryings input) : SV_Target
            {
                float4 custom = input.custom * _UseCustomData;

                // 1) 흔들기
                half noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, TileScroll(input.uv, _NoiseMap_ST, _NoiseScroll)).r;
                float2 wobble = (noise * 2.0h - 1.0h) * _NoiseStrength;

                // 2) 모양 · 3) 마스크
                float2 baseUV = TileScroll(input.uv, _BaseMap_ST, _BaseScroll) + custom.zw + wobble;
                half shape = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV).r;
                half mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, TileScroll(input.uv, _MaskMap_ST, _MaskScroll)).r;
                half value = shape * mask;

                // 4) 디졸브
                half alpha = FxStep(value, custom.x, _DissolveSoftness) * _Color.a * input.color.a;

                // 5) 색
                half3 color = _Color.rgb * input.color.rgb * _Intensity * (1.0h + custom.y);
                return FxOutput(color, alpha, _Additive);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
