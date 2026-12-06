// [BALegacy] 블루 아카이브 추출 이펙트(호시노무장 폴더) 호환 전용. 새 이펙트는 FX/Particle · FX/ToonStep을 쓴다.
// 이펙트 마스터 셰이더 — 텍스처 3장(메인 · 마스크 · 왜곡)을 흘리고 · 흔들고 · 깎는 범용 파티클 셰이더.
//  블루 아카이브 추출 이펙트 머티리얼(_Tex_Main/_Tex_Mask/_Tex_Distort 계열, 호시노무장 98개)은 셰이더가 빠진 채라
//  속성 이름을 그대로 받아, 셰이더만 바꿔 끼우면 남아 있는 값(텍스처 · 색 · 속도 · 컬 · Z)이 그대로 먹게 만들었다.
//  원본 셰이더 코드는 없으므로 동작은 머티리얼 값 + 파티클 Custom Data 곡선을 보고 추정한 것이다.
//
// 그리는 순서
//  1) 왜곡: 왜곡 텍스처 R(0.5 = 안 움직임)을 −1~1로 펴서 × 세기 → 메인/마스크 UV를 흔든다 (화면 왜곡 아님)
//  2) 메인: R만 쓰면 흑백 모양(색은 _Color가 정함), RGBA를 쓰면 텍스처 색 그대로
//  3) 마스크: R을 알파에 곱한다 (모양을 잘라내는 틀)
//  4) 스텝(디졸브): 합친 알파를 문턱값으로 깎는다. 문턱값 = Custom1.x 또는 (1 − 정점 알파)
//  5) 파티클 색: rgb는 언제나 곱하고, 알파는 _Vertex_Alpha_Use가 켜졌을 때만 곱한다
//
// Custom Data 칸 (추정 · 파티클 곡선과 맞춰 본 결과)
//  Custom1.x  → 스텝 문턱값 (수명 동안 0→1 곡선이 가장 흔함)
//  Custom1.zw → 마스크 UV 이동(_Custom_Data_Mask_Offset_Use) · 왜곡 UV 이동(_Custom_Data_Offset_Use)
//  Custom1.z  → 왜곡 세기 배수(_Custom_Data_Distort_Power_Use)
//  Custom2.xy → 메인 UV 이동(_Custom_Data_Main_Offset_Use)
//  Custom2.zw → 마스크 UV 이동(_Custom_Data_Mask_Offset_Usecustom78, "커스텀 7·8번째 값")
//  _Custom_Data_MainMask_Offset_Use는 뜻을 특정하지 못해 받기만 하고 쓰지 않는다.
//
// 토글은 키워드가 아니라 float 값으로 고른다 → 셰이더 변형(variant) 1개, 머티리얼 키워드 목록과 어긋날 일이 없다.
//  계산량이 작은 이펙트라 안 쓰는 갈래까지 계산해도 비용 차이가 거의 없다.
Shader "OperationKivotos/FX/BALegacy/Master"
{
    Properties
    {
        [Header(Textures)]
        _Tex_Main("Main Texture", 2D) = "white" {}
        [ToggleUI] _Main_Texture_No("No Main Texture (mask only)", Float) = 0
        [ToggleUI] _RGBRGBA("Main Uses RGBA (off = R as gray)", Float) = 0
        _Tex_Mask("Mask Texture (R)", 2D) = "white" {}
        _Tex_Distort("Distort Texture (R, 0.5 = none)", 2D) = "linearGrey" {}

        [Header(Color)]
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _Multiply("Brightness Multiply", Float) = 1
        _AdditiveAmount("Additive (0 = alpha blend, 1 = add)", Range(0, 1)) = 0

        [Header(Scroll  UV per second)]
        _Main_Speed_X("Main Speed X", Float) = 0
        _Main_Speed_Y("Main Speed Y", Float) = 0
        _Mask_Speed_X("Mask Speed X", Float) = 0
        _Mask_Speed_Y("Mask Speed Y", Float) = 0
        _Dis_Speed_X("Distort Speed X", Float) = 0
        _Dis_Speed_Y("Distort Speed Y", Float) = 0

        [Header(Distortion  UV wobble)]
        _Distortion_Power_X("Distortion Power X", Float) = 0
        _Distortion_Power_Y("Distortion Power Y", Float) = 0
        [ToggleUI] _Main_Distortion_Use("Distort Main", Float) = 0
        [ToggleUI] _Mask_Distortion_Use("Distort Mask", Float) = 0

        [Header(Step  dissolve)]
        [ToggleUI] _Step_Scroll_Use("Step Use", Float) = 0
        _Step_Power("Step Softness (0 = hard edge)", Range(0, 1)) = 1
        [ToggleUI] _Step_Custom_DataVertex_color_Use("Threshold = 1 - Vertex Alpha (off = Custom1.x)", Float) = 0

        [Header(Vertex Color)]
        // 파티클 색의 알파를 곱할지. 원본 머티리얼은 전부 0 — 파티클 시작 색 알파가 0인 경우가 있어(예: Hit_02 flare_ring) 곱하면 안 보인다
        [ToggleUI] _Vertex_Alpha_Use("Multiply Vertex Alpha", Float) = 0

        [Header(Particle Custom Data)]
        [ToggleUI] _Custom_Data_Main_Offset_Use("Main Offset += Custom2.xy", Float) = 0
        [ToggleUI] _Custom_Data_Mask_Offset_Use("Mask Offset += Custom1.zw", Float) = 0
        [ToggleUI] _Custom_Data_Mask_Offset_Usecustom78("Mask Offset += Custom2.zw", Float) = 0
        [ToggleUI] _Custom_Data_Offset_Use("Distort Offset += Custom1.zw", Float) = 0
        [ToggleUI] _Custom_Data_Distort_Power_Use("Distort Power *= Custom1.z", Float) = 0
        [HideInInspector] _Custom_Data_MainMask_Offset_Use("(unused)", Float) = 0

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
            Name "FXMaster"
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

            TEXTURE2D(_Tex_Main);    SAMPLER(sampler_Tex_Main);
            TEXTURE2D(_Tex_Mask);    SAMPLER(sampler_Tex_Mask);
            TEXTURE2D(_Tex_Distort); SAMPLER(sampler_Tex_Distort);

            // SRP Batcher 호환: 머티리얼 값은 전부 이 버퍼 안에
            CBUFFER_START(UnityPerMaterial)
                float4 _Tex_Main_ST;
                float4 _Tex_Mask_ST;
                float4 _Tex_Distort_ST;
                half4 _Color;
                half _Multiply;
                half _AdditiveAmount;
                half _Main_Texture_No;
                half _RGBRGBA;
                float _Main_Speed_X, _Main_Speed_Y;
                float _Mask_Speed_X, _Mask_Speed_Y;
                float _Dis_Speed_X, _Dis_Speed_Y;
                float _Distortion_Power_X, _Distortion_Power_Y;
                half _Main_Distortion_Use, _Mask_Distortion_Use;
                half _Step_Scroll_Use, _Step_Power, _Step_Custom_DataVertex_color_Use;
                half _Vertex_Alpha_Use;
                half _Custom_Data_Main_Offset_Use, _Custom_Data_Mask_Offset_Use, _Custom_Data_Mask_Offset_Usecustom78;
                half _Custom_Data_Offset_Use, _Custom_Data_Distort_Power_Use;
            CBUFFER_END

            half4 Frag(BaFxVaryings input) : SV_Target
            {
                float time = _Time.y;
                float4 c1 = input.custom1;
                float4 c2 = input.custom2;

                // 1) 왜곡 — UV를 흔들 양
                float2 disUV = input.uv * _Tex_Distort_ST.xy + _Tex_Distort_ST.zw
                             + time * float2(_Dis_Speed_X, _Dis_Speed_Y)
                             + c1.zw * _Custom_Data_Offset_Use;
                half distort = SAMPLE_TEXTURE2D(_Tex_Distort, sampler_Tex_Distort, disUV).r * 2.0h - 1.0h;
                float2 disPower = float2(_Distortion_Power_X, _Distortion_Power_Y)
                                * lerp(1.0, c1.z, _Custom_Data_Distort_Power_Use);
                float2 disOffset = distort * disPower;

                // 2) 메인
                float2 mainUV = input.uv * _Tex_Main_ST.xy + _Tex_Main_ST.zw
                              + time * float2(_Main_Speed_X, _Main_Speed_Y)
                              + c2.xy * _Custom_Data_Main_Offset_Use
                              + disOffset * _Main_Distortion_Use;
                half4 mainTex = SAMPLE_TEXTURE2D(_Tex_Main, sampler_Tex_Main, mainUV);
                half4 main = lerp(mainTex.rrrr, mainTex, _RGBRGBA); // R만 쓰면 흑백 모양
                main = lerp(main, 1.0h, _Main_Texture_No);         // 메인 없음 = 마스크만으로 모양

                // 3) 마스크
                float2 maskUV = input.uv * _Tex_Mask_ST.xy + _Tex_Mask_ST.zw
                              + time * float2(_Mask_Speed_X, _Mask_Speed_Y)
                              + c1.zw * _Custom_Data_Mask_Offset_Use
                              + c2.zw * _Custom_Data_Mask_Offset_Usecustom78
                              + disOffset * _Mask_Distortion_Use;
                half mask = SAMPLE_TEXTURE2D(_Tex_Mask, sampler_Tex_Mask, maskUV).r;

                half3 color = main.rgb * _Color.rgb * input.color.rgb * _Multiply;
                half alpha = main.a * mask * _Color.a;

                // 4) 스텝(디졸브) → 5) 정점 알파는 토글이 켜졌을 때만 곱한다
                half threshold = lerp(c1.x, 1.0h - input.color.a, _Step_Custom_DataVertex_color_Use);
                alpha = lerp(alpha, FxStep(alpha, threshold, _Step_Power), _Step_Scroll_Use);
                alpha *= lerp(1.0h, input.color.a, _Vertex_Alpha_Use);

                return FxOutput(color, alpha, _AdditiveAmount);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
