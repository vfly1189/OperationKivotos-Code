// 가로등 유리 · LED (12-09, 젠레스 캠퍼스) — 빛 계산 없이 '스스로 빛나는 유백 유리'
//  가운데(정면)가 밝고 가장자리(비스듬)는 살짝 어두운 유백색 + 세기(_Intensity)만큼 발광 → 블룸 문턱을 넘으면 번짐
//  낮에는 세기 ~1(흰 유리), 밤 조명을 만들 때 세기만 올리면 된다
// 쉽게 말하면: 전구가 켜진 젖빛 유리 — 해와 상관없이 늘 같은 밝기.
Shader "Kivotos/LampGlow"
{
    Properties
    {
        _Color("Color", Color) = (1, 0.93, 0.8, 1)
        _Intensity("Intensity", Float) = 1.1
        _EdgeDark("Edge Dark", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color; half _Intensity, _EdgeDark;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = (half3)TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = saturate(dot(normalize(i.normalWS), v));
                half3 c = _Color.rgb * _Intensity * lerp(1.0h - _EdgeDark, 1.0h, facing);
                return half4(MixFog(c, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V2F Vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = (half3)TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 Frag(V2F i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
