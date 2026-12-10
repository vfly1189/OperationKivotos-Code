// 나무 잎 (12-09, 젠레스 캠퍼스) — Blender 나무(trees.py)의 잎 다발 카드
//  UV(trees.py가 굽는 값): UV1 = (관 안 높이 0~1, 바람 무게) · UV2 = (카드 난수, 카드 1 / 아님 0) · UV3.x = 수관 속 어둠(AO, 속 0.3 ~ 겉 1)
//  ① 모양: 카드는 잎 다발 아틀라스 알파로 잘라냄(_Cutoff) → 실루엣이 진짜 잔가지 · 잎 모양
//  ② 색: 아래 짙고 위 밝은 그라데이션 + 카드마다 살짝 다른 색 + 아틀라스 명암(잎맥 · 접힌 잎) × 수관 속 어둠(AO)
//  ③ 명암: 법선은 trees.py가 '수관 타원 바깥 방향'으로 틀어 둠 → 큰 덩어리 하나처럼 빛/그늘이 갈림. 남의 그림자는 덜 받음(_ShadowReceive)
//  ④ 빛 비침: 해를 등지고 보면 잎 가장자리가 연두로 빛남(반투과)
//  ⑤ 바람: 나무 전체가 천천히 흔들리고(+돌풍), 카드 하나하나가 잘게 떨림. 그림자 · 깊이 패스도 같은 흔들림
// 쉽게 말하면: 둥근 잎 뭉치 겉에 종이로 오린 잎 다발을 수백 장 꽂고, 해가 비치는 쪽만 밝게 칠한 것.
Shader "Kivotos/Foliage"
{
    Properties
    {
        [NoScaleOffset] _LeafTex("Leaf Atlas (RGB shade, A mask)", 2D) = "white" {}
        _Cutoff("Cutoff", Range(0, 1)) = 0.5
        _ColorBottom("Bottom", Color) = (0.03, 0.10, 0.04, 1)
        _ColorTop("Top", Color) = (0.20, 0.40, 0.08, 1)
        _ColorVar("Card Color Var", Color) = (0.30, 0.38, 0.06, 1)
        _VarAmount("Card Color Var Amount", Range(0, 1)) = 0.3
        _TexDetail("Atlas Shade Amount", Range(0, 1)) = 0.6
        _AOStrength("Crown AO", Range(0, 1)) = 0.8
        _TransColor("Translucency", Color) = (0.55, 0.8, 0.2, 0.8)
        _ShadowReceive("Shadow Receive", Range(0, 1)) = 0.65
        [Header(Wind)]
        _WindDir("Wind Dir", Vector) = (1, 0, 0.3, 0)
        _WindSway("Sway (world)", Float) = 0.06
        _WindSpeed("Speed", Float) = 0.9
        _Flutter("Flutter (world)", Float) = 0.025
        [Header(Toon)]
        _StyleEdge("Edge", Float) = 0.05
        _StyleSoft("Soft", Float) = 0.025
        _StyleShadowSharp("Shadow Sharp", Float) = 0.04
        _StyleShadowColor("Shade Color", Color) = (0.42, 0.5, 1, 0.45)
        _StyleRimColor("Rim Color", Color) = (0.9, 0.95, 1, 0.45)
        _StyleSaturation("Saturation", Float) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "NatureCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Cutoff; half4 _ColorBottom, _ColorTop, _ColorVar; half _VarAmount, _TexDetail, _AOStrength; half4 _TransColor; half _ShadowReceive;
            float4 _WindDir; float _WindSway, _WindSpeed, _Flutter;
            half _StyleEdge, _StyleSoft, _StyleShadowSharp; half4 _StyleShadowColor, _StyleRimColor; half _StyleSaturation;
        CBUFFER_END
        TEXTURE2D(_LeafTex); SAMPLER(sampler_LeafTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float2 uv1 : TEXCOORD1;          // 높이 · 바람
            float2 uv2 : TEXCOORD2;          // 난수 · 카드
            float2 uv3 : TEXCOORD3;          // AO
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // 예전 점 색 자리(R 높이 · G 바람 · B 난수 · A 카드)로 묶어 넘김
        half4 LeafData(Attributes v) { return half4(v.uv1.x, v.uv1.y, v.uv2.x, v.uv2.y); }

        float3 WindOffset(float3 positionWS, half3 normalWS, half4 col)
        {
            float3 origin = TransformObjectToWorld(float3(0, 0, 0));
            float3 dir = normalize(float3(_WindDir.x, 0.0, _WindDir.z) + 1e-5);
            float gust = NatNoise(origin.xz * 0.03 - dir.xz * _Time.y * 0.4);
            float sway = (0.4 + 0.6 * gust) * (0.5 + 0.5 * sin(_Time.y * _WindSpeed + dot(origin.xz, dir.xz) * 0.2));
            float flutter = sin(_Time.y * 6.0 + col.b * 40.0 + positionWS.y * 3.0);
            return dir * (_WindSway * sway * col.g) + normalWS * (_Flutter * flutter * col.g * col.a);
        }

        void LeafClip(float2 uv, half card)
        {
            if (card > 0.5h)
            {
                clip(SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, uv).a - _Cutoff);
            }
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fog : TEXCOORD4;
                half ao : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                half3 n = (half3)TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p += WindOffset(p, n, LeafData(v));
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = n;
                o.uv = v.uv;
                o.color = LeafData(v);
                o.ao = (half)v.uv3.x;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, i.uv);
                if (i.color.a > 0.5h) clip(tex.a - _Cutoff);
                else tex.rgb = 0.75h;

                half3 albedo = lerp(_ColorBottom.rgb, _ColorTop.rgb, smoothstep(0.0h, 1.0h, i.color.r));
                albedo = lerp(albedo, albedo * _ColorVar.rgb / max(_ColorTop.rgb, 0.01h), (i.color.b - 0.5h) * 2.0h * _VarAmount);
                albedo *= lerp(1.0h, tex.r * 1.35h, _TexDetail);
                albedo *= lerp(1.0h, i.ao, _AOStrength);
                albedo = NatSaturate(max(albedo, 0.0h), _StyleSaturation);

                half3 n = normalize(i.normalWS);
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(i.positionWS);
                half lit; Light light;
                half3 c = NatToon(albedo, i.positionWS, n, v, suv,
                                  _StyleEdge, _StyleSoft, _StyleShadowSharp, _StyleShadowColor, _StyleRimColor, 0.6h, _ShadowReceive, lit, light);
                half back = pow(saturate(dot(v, -light.direction)), 3.0h) * (0.35h + 0.65h * light.shadowAttenuation);
                c += albedo * _TransColor.rgb * _TransColor.a * light.color * back * (1.0h - 0.5h * lit) * i.ao;
                return half4(MixFog(c, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half card : TEXCOORD1; };
            V2F Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                half3 n = (half3)TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p += WindOffset(p, n, LeafData(v));
                V2F o;
                o.positionCS = NatShadowPositionCS(p, n);
                o.uv = v.uv;
                o.card = v.uv2.y;
                return o;
            }
            half4 Frag(V2F i) : SV_Target { LeafClip(i.uv, i.card); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half card : TEXCOORD1; };
            V2F Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                half3 n = (half3)TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p += WindOffset(p, n, LeafData(v));
                V2F o;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.card = v.uv2.y;
                return o;
            }
            half Frag(V2F i) : SV_Target { LeafClip(i.uv, i.card); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half card : TEXCOORD1; half3 normalWS : TEXCOORD2; };
            V2F Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                half3 n = (half3)TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                p += WindOffset(p, n, LeafData(v));
                V2F o;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.card = v.uv2.y;
                o.normalWS = n;
                return o;
            }
            half4 Frag(V2F i) : SV_Target { LeafClip(i.uv, i.card); return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
