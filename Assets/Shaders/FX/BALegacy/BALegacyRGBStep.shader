// [BALegacy] 블루 아카이브 추출 이펙트(호시노무장 폴더) 호환 전용. 새 이펙트는 FX/Particle · FX/ToonStep을 쓴다.
// RGB 스텝 이펙트 셰이더 — 텍스처 한 장의 R·G·B 채널에 서로 다른 역할을 담아 셀 느낌의 타격 · 총구 · 연기를 그린다.
//  블루 아카이브 추출 머티리얼(_Main_TexRGBA 계열, 호시노무장 Hit · Muzzle_RGB · Smoke_RGB)의 속성 이름을 그대로 받는다.
//  원본 셰이더 코드는 없으므로 동작은 머티리얼 값 + 파티클 Custom Data 곡선을 보고 추정한 것이다.
//
// 채널 역할
//  R = 모양 · 밝기 → _Shadow_Value보다 어두우면 그림자 색(× _Shadow_Color_Multiply)으로 한 단계 내려 칠한다
//  G = 색 영역     → 문턱값보다 큰 곳을 _GColor 쪽으로 물들인다 (_GColor_Sharpness = 경계 선명도)
//  B = 사라짐 순서 → 스텝을 켜면 B가 문턱값보다 작은 곳부터 사라진다 (디졸브)
//  쉽게 말하면: 한 장의 그림에 "어디가 어두운지 · 어디가 주황인지 · 어디부터 꺼지는지"를 따로 적어 둔 것.
//
// Custom Data 칸 (추정)
//  Custom1.x → 그림자 문턱값에 더함 (_Color_Custom_Data_Use)
//  Custom1.z → G 문턱값에 더함 (_GCustom_Data_Use) — 수명 동안 커지면 주황 영역이 줄어든다
//  Custom1.w → B 문턱값에 더함 (_BCustom_Data_Use) — 수명 동안 커지면 사라진다
Shader "OperationKivotos/FX/BALegacy/RGBStep"
{
    Properties
    {
        [Header(Texture)]
        _Main_TexRGBA("Texture (R shape, G color area, B disappear)", 2D) = "white" {}
        [ToggleUI] _RGBRGBA("Alpha from A (off = from R)", Float) = 0
        _Main_Speed_X("Scroll Speed X", Float) = 0
        _Main_Speed_Y("Scroll Speed Y", Float) = 0

        [Header(Color)]
        [HDR] _MainColor("Main Color", Color) = (1,1,1,1)
        [HDR] _Color("Tint", Color) = (1,1,1,1)
        _Multiply("Brightness Multiply", Float) = 1
        _AdditiveAmount("Additive (0 = alpha blend, 1 = add)", Range(0, 1)) = 0
        [ToggleUI] _Vertex_Alpha_Use("Multiply Vertex Alpha", Float) = 0

        [Header(R  Shadow)]
        _Shadow_Value("Shadow Threshold (R below = shadow)", Range(-1, 1)) = 0
        _Shadow_Color_Multiply("Shadow Brightness", Range(0, 1)) = 0.5
        [ToggleUI] _Color_Custom_Data_Use("Shadow Threshold += Custom1.x", Float) = 0

        [Header(G  Color Area)]
        _GColor("G Color", Color) = (1, 0.3, 0, 0)
        _GColor_Sharpness("G Edge Sharpness", Float) = 20
        _GDisappear_Offset("G Threshold", Float) = 0
        [ToggleUI] _GCustom_Data_Use("G Threshold += Custom1.z", Float) = 0

        [Header(B  Disappear)]
        [ToggleUI] _Step_Scroll_Use("Step Use", Float) = 0
        _Step_Power("Step Softness (0 = hard edge)", Range(0, 1)) = 1
        _BDisappear_Offset("B Threshold", Float) = 0
        [ToggleUI] _BCustom_Data_Use("B Threshold += Custom1.w", Float) = 0

        [Header(Render State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull_Mode("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest_Mode("ZTest", Float) = 4
        [Enum(Off, 0, On, 1)] _ZWrite_Mode("ZWrite", Float) = 0
        _ZOffsetFactor("Depth Offset Factor", Float) = 0
        _ZOffsetUnits("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "FXRGBStep"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite [_ZWrite_Mode]
            ZTest [_ZTest_Mode]
            Cull [_Cull_Mode]
            Offset [_ZOffsetFactor], [_ZOffsetUnits]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BaFxVert
            #pragma fragment Frag

            #include "BALegacyInput.hlsl"

            TEXTURE2D(_Main_TexRGBA); SAMPLER(sampler_Main_TexRGBA);

            // SRP Batcher 호환: 머티리얼 값은 전부 이 버퍼 안에
            CBUFFER_START(UnityPerMaterial)
                float4 _Main_TexRGBA_ST;
                half _RGBRGBA;
                float _Main_Speed_X, _Main_Speed_Y;
                half4 _MainColor;
                half4 _Color;
                half _Multiply;
                half _AdditiveAmount;
                half _Shadow_Value, _Shadow_Color_Multiply, _Color_Custom_Data_Use;
                half4 _GColor;
                half _GColor_Sharpness, _GDisappear_Offset, _GCustom_Data_Use;
                half _Step_Scroll_Use, _Step_Power, _BDisappear_Offset, _BCustom_Data_Use;
                half _Vertex_Alpha_Use;
            CBUFFER_END

            half4 Frag(BaFxVaryings input) : SV_Target
            {
                float4 c1 = input.custom1;
                float2 uv = input.uv * _Main_TexRGBA_ST.xy + _Main_TexRGBA_ST.zw
                          + _Time.y * float2(_Main_Speed_X, _Main_Speed_Y);
                half4 tex = SAMPLE_TEXTURE2D(_Main_TexRGBA, sampler_Main_TexRGBA, uv);

                half3 color = _MainColor.rgb * _Color.rgb * input.color.rgb;

                // R — 그림자 한 단계 (경계는 1픽셀 폭으로 부드럽게)
                half shadowThreshold = _Shadow_Value + c1.x * _Color_Custom_Data_Use;
                half lit = FxStep(tex.r, shadowThreshold, 0.0h);
                color *= lerp(_Shadow_Color_Multiply, 1.0h, lit);

                // G — 색 영역 물들이기
                half gThreshold = _GDisappear_Offset + c1.z * _GCustom_Data_Use;
                half gArea = saturate((tex.g - gThreshold) * _GColor_Sharpness);
                color = lerp(color, color * _GColor.rgb, gArea);

                color *= _Multiply;

                // B — 사라짐 (스텝)
                half alpha = lerp(tex.r, tex.a, _RGBRGBA) * _MainColor.a * _Color.a;
                alpha *= lerp(1.0h, input.color.a, _Vertex_Alpha_Use); // 파티클 색 알파는 토글이 켜졌을 때만
                half bThreshold = _BDisappear_Offset + c1.w * _BCustom_Data_Use;
                alpha *= lerp(1.0h, FxStep(tex.b, bThreshold, _Step_Power), _Step_Scroll_Use);

                return FxOutput(color, alpha, _AdditiveAmount);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
