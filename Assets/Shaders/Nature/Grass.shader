// 풀잎 (12-09, 젠레스 캠퍼스) — GrassField가 카메라 주변 칸(패치)마다 인스턴싱으로 그린다
//  메시: 풀잎마다 7점(좌우 3단 + 끝). 점에는 '뿌리 위치 · 단(0~1) · 좌우'만 있고 모양은 여기서 만든다
//   키 = 기본 × 개체 난수 × 월드 노이즈(덩어리로 키가 다름) × 잔디 마스크(R: 잔디 밖이면 0 = 납작) × 가장자리(G: 길 옆은 짧게) × 거리(멀면 땅속으로)
//   모양 = 뿌리 + 좌우 폭(끝으로 갈수록 0) + 위로 키 + 앞으로 휨 + 바람(끝이 많이, 큰 돌풍 + 잔떨림)
//  색 = 그 자리 바닥색(GrassGround와 같은 식)에서 시작해 끝으로 갈수록 밝은 풀색 → 바닥과 이음새가 안 보임
//  명암용 법선은 거의 위(_NormalUp) → 풀밭 전체가 바닥처럼 한 덩어리로 빛을 받음(셀 화풍 풀의 기본)
// 쉽게 말하면: 바닥 그림에서 풀이 솟아난 것처럼, 뿌리는 바닥색 · 끝은 햇빛 색으로 칠한 얇은 잎 수십만 장.
Shader "Kivotos/Grass"
{
    Properties
    {
        [Header(Blade)]
        _Height("Height (world)", Float) = 0.25
        _HeightVar("Height Random", Range(0, 1)) = 0.35
        _Width("Width (world)", Float) = 0.03
        _Bend("Bend", Range(0, 1)) = 0.35
        _NormalUp("Normal Up (lighting)", Range(0, 1)) = 0.8
        [Header(Color)]
        _TipColor("Tip Color", Color) = (0.55, 0.75, 0.2, 1)
        _TipAmount("Tip Amount", Range(0, 1)) = 0.55
        _RootDark("Root Dark", Range(0, 1)) = 0.7
        [Header(Ground Color (same as GrassGround))]
        _GrassBase("Base", Color) = (0.1, 0.22, 0.045, 1)
        _GrassDark("Dark Patch", Color) = (0.06, 0.15, 0.04, 1)
        _GrassLight("Light Patch", Color) = (0.16, 0.30, 0.06, 1)
        _GrassDry("Dry Patch", Color) = (0.25, 0.26, 0.08, 1)
        _GrassPatch("Patch (scale, dark, light, dry)", Vector) = (0.05, 0.6, 0.5, 0.25)
        [Header(Mask)]
        [NoScaleOffset] _MaskTex("Lawn Mask (R lawn, G blurred)", 2D) = "white" {}
        _MaskRect("Mask Rect (xMin, zMin, 1/w, 1/h)", Vector) = (0, 0, 0.001, 0.001)
        [Header(Wind)]
        _WindDir("Wind Dir", Vector) = (1, 0, 0.3, 0)
        _WindStrength("Wind Strength", Float) = 0.35
        _WindSpeed("Wind Speed", Float) = 1.6
        _WindFreq("Wind Freq", Float) = 0.35
        [Header(Fade)]
        _FadeStart("Fade Start", Float) = 22
        _FadeEnd("Fade End", Float) = 30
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
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "NatureCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Height, _HeightVar, _Width, _Bend, _NormalUp;
            half4 _TipColor; half _TipAmount, _RootDark;
            half4 _GrassBase, _GrassDark, _GrassLight, _GrassDry; float4 _GrassPatch;
            float4 _MaskRect;
            float4 _WindDir; float _WindStrength, _WindSpeed, _WindFreq;
            float _FadeStart, _FadeEnd;
            half _StyleEdge, _StyleSoft, _StyleShadowSharp; half4 _StyleShadowColor, _StyleRimColor; half _StyleSaturation;
        CBUFFER_END
        TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);

        struct Attributes
        {
            float4 positionOS : POSITION;   // xz = 뿌리(패치 안)
            float2 uv : TEXCOORD0;          // x = 좌우(-1, 0, 1) · y = 단(0~1)
            float4 rnd : TEXCOORD1;         // 방향 · 키 · 휨 · 색/위상 난수
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Blade
        {
            float3 positionWS;
            half3 normalWS;
            half3 ground;
            half t;
        };

        Blade BuildBlade(Attributes v)
        {
            Blade b;
            float3 root = TransformObjectToWorld(float3(v.positionOS.x, 0.0, v.positionOS.z));
            float2 muv = (root.xz - _MaskRect.xy) * _MaskRect.zw;
            half2 mask = SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, muv, 0).rg;
            float dist = distance(root.xz, GetCameraPositionWS().xz);

            float h = _Height * lerp(1.0 - _HeightVar, 1.0 + _HeightVar, v.rnd.y);
            h *= 0.55 + 0.9 * NatNoise(root.xz * 0.45);                         // 덩어리로 키가 다름
            h *= smoothstep(0.35, 0.65, mask.r);                                 // 잔디 밖 = 납작
            h *= lerp(0.45, 1.0, smoothstep(0.55, 0.95, mask.g));                 // 길 옆은 짧게
            h *= 1.0 - smoothstep(_FadeStart, _FadeEnd, dist);                   // 멀면 땅속으로

            float ang = v.rnd.x * 6.2831853;
            float3 face = float3(cos(ang), 0.0, sin(ang));
            float3 right = float3(-face.z, 0.0, face.x);
            float t = v.uv.y;
            float width = _Width * (1.0 - t * 0.85) * (0.7 + 0.6 * v.rnd.w) * step(0.0001, h);

            float3 windDir = normalize(float3(_WindDir.x, 0.0, _WindDir.z) + 1e-5);
            float phase = _Time.y * _WindSpeed + dot(root.xz, windDir.xz) * _WindFreq;
            float gust = NatNoise(root.xz * 0.04 - windDir.xz * _Time.y * 0.6);
            float sway = (0.35 + 0.65 * gust) * (0.6 + 0.4 * sin(phase + v.rnd.w * 6.0)) + 0.15 * sin(_Time.y * 7.0 + v.rnd.w * 40.0);
            float3 bendVec = face * (_Bend * (0.4 + 0.6 * v.rnd.z)) + windDir * (_WindStrength * sway);

            b.positionWS = root + right * (v.uv.x * width) + float3(0.0, h * t, 0.0) + bendVec * (h * t * t);
            b.normalWS = (half3)normalize(lerp(face, float3(0, 1, 0), _NormalUp));
            b.ground = NatGrassColor(root.xz, _GrassBase.rgb, _GrassDark.rgb, _GrassLight.rgb, _GrassDry.rgb, (half4)_GrassPatch);
            b.t = (half)t;
            return b;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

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
                half4 ground : TEXCOORD2;      // rgb 바닥색 · a 단
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Blade b = BuildBlade(v);
                Varyings o;
                o.positionWS = b.positionWS;
                o.positionCS = TransformWorldToHClip(b.positionWS);
                o.normalWS = b.normalWS;
                o.ground = half4(b.ground, b.t);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half t = i.ground.a;
                half3 rootCol = i.ground.rgb * _RootDark;
                half3 tipCol = lerp(i.ground.rgb, _TipColor.rgb, _TipAmount);
                half3 albedo = NatSaturate(lerp(rootCol, tipCol, pow(saturate(t), 1.2h)), _StyleSaturation);
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(i.positionWS);
                half lit; Light light;
                half3 c = NatToon(albedo, i.positionWS, normalize(i.normalWS), v, suv,
                                  _StyleEdge, _StyleSoft, _StyleShadowSharp, _StyleShadowColor, _StyleRimColor, t, 1.0h, lit, light);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformWorldToHClip(BuildBlade(v).positionWS);
            }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V2F Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Blade b = BuildBlade(v);
                V2F o;
                o.positionCS = TransformWorldToHClip(b.positionWS);
                o.normalWS = b.normalWS;
                return o;
            }
            half4 Frag(V2F i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
