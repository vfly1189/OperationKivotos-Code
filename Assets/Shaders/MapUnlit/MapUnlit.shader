// 맵의 투명 판 전용 Unlit — 바닥 위 얼룩·균열·창문 빛·안개 판처럼 "다른 면 위에 덧그리는" 것들.
//  URP 기본 Unlit은 블렌드 조합이 정해진 몇 가지뿐이고 깊이 오프셋이 없어서 따로 만들었다.
//   - 블렌드: _SrcBlend/_DstBlend를 그대로 쓴다 → 반투명(SrcAlpha, OneMinusSrcAlpha) · 더하기(SrcAlpha, One) · 2배 곱하기(DstColor, SrcColor)
//   - 깊이 오프셋: 같은 평면에 겹친 판이 깜빡이지 않게 카메라 쪽으로 당긴다(음수). 추출 머티리얼의 값을 같은 이름으로 읽는다.
//  조명은 받지 않는다(원본도 이 판들은 텍스처 색 그대로 덧그림).
Shader "OperationKivotos/MapUnlit"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)

        // 반투명 = SrcAlpha, OneMinusSrcAlpha · 더하기 = SrcAlpha, One · 2배 곱하기 = DstColor, SrcColor
        [Header(Blend)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 10
        [Enum(Off, 0, On, 1)] _ZWrite("ZWrite", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        [Header(Depth Offset  coplanar layers)]
        _ZOffsetFactor("Depth Offset Factor", Float) = 0
        _ZOffsetUnits("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]
            Offset [_ZOffsetFactor], [_ZOffsetUnits]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // SRP Batcher 호환: 머티리얼 값은 전부 이 버퍼 안에
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
