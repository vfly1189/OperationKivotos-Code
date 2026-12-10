// 물 (12-09, 젠레스 캠퍼스 수로 · 연못) — 투명 대신 '화면 뒤를 읽어서 물색을 입히는' 방식(불투명 텍스처 + 깊이 텍스처)
//  ① 깊이: 물면과 바닥(둑 · 바닥판) 사이 거리 → 얕은 색 ↔ 깊은 색. 얕은 곳은 바닥이 비침
//  ② 굴절: 물결 법선만큼 뒤 화면을 살짝 비틀어 읽음 → 바닥 무늬가 일렁임
//  ③ 물결: 월드 노이즈 두 겹이 서로 다른 방향으로 흐름 → 높이 차로 법선
//  ④ 반사: 반사 프로브(하늘 · 건물) × 프레넬(비스듬할수록 거울). 해 반사점은 계단(셀)으로 반짝임
//  ⑤ 물가 거품: 바닥이 물면 가까운 곳(둑 바로 앞)에 흰 띠 + 노이즈로 끊긴 가장자리 + 천천히 밀려오는 줄
// 쉽게 말하면: 물 밑 사진을 일렁이게 비틀고, 깊을수록 파란 셀로판을 겹쳐 붙인 뒤, 가장자리에 흰 거품 선을 그린 것.
Shader "Kivotos/Water"
{
    Properties
    {
        _ShallowColor("Shallow (tint of bottom)", Color) = (0.55, 0.85, 0.85, 1)
        _DeepColor("Deep", Color) = (0.03, 0.18, 0.28, 1)
        _DepthMax("Depth Max (world)", Float) = 0.8
        _Refraction("Refraction (screen)", Float) = 0.02
        [Header(Ripples)]
        _RippleScale("Ripple Scale (1/world)", Float) = 1.2
        _RippleSpeed("Ripple Speed", Float) = 0.35
        _RippleStrength("Ripple Strength", Float) = 0.35
        [Header(Reflection)]
        _ReflectStrength("Reflect Strength", Range(0, 1)) = 0.8
        _FresnelPower("Fresnel Power", Float) = 4
        _SpecColor2("Sun Glint", Color) = (1, 1, 0.95, 1)
        _SpecSize("Glint Size", Range(0.9, 0.9999)) = 0.993
        [Header(Foam)]
        _FoamColor("Foam", Color) = (0.95, 0.98, 1, 1)
        _FoamDepth("Foam Depth (world)", Float) = 0.12
        _FoamLines("Foam Lines", Float) = 3
        [Header(Toon)]
        _StyleEdge("Edge", Float) = 0.05
        _StyleSoft("Soft", Float) = 0.025
        _StyleShadowSharp("Shadow Sharp", Float) = 0.04
        _StyleShadowColor("Shade Color", Color) = (0.42, 0.5, 1, 0.45)
        _StyleRimColor("Rim Color", Color) = (0.9, 0.95, 1, 0.45)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Blend One Zero

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "NatureCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor; float _DepthMax, _Refraction;
                float _RippleScale, _RippleSpeed, _RippleStrength;
                half _ReflectStrength, _FresnelPower; half4 _SpecColor2; half _SpecSize;
                half4 _FoamColor; float _FoamDepth, _FoamLines;
                half _StyleEdge, _StyleSoft, _StyleShadowSharp; half4 _StyleShadowColor, _StyleRimColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float RippleHeight(float2 xz)
            {
                float t = _Time.y * _RippleSpeed;
                float2 p = xz * _RippleScale;
                return NatFbm(p + float2(t, t * 0.6)) + NatFbm(p * 1.7 + float2(-t * 0.8, t * 1.1) + 13.0) * 0.6;
            }

            // 화면 위치의 물 밑 거리(시선 방향 거리 → 대략 수직 깊이)
            float WaterDepth(float2 suv, float surfaceEye)
            {
                float raw = SampleSceneDepth(suv);
                return LinearEyeDepth(raw, _ZBufferParams) - surfaceEye;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                // ③ 물결 법선
                const float e = 0.05;
                float h0 = RippleHeight(p.xz);
                float hx = RippleHeight(p.xz + float2(e, 0));
                float hz = RippleHeight(p.xz + float2(0, e));
                half3 n = (half3)normalize(float3(-(hx - h0) / e * _RippleStrength * 0.1, 1.0, -(hz - h0) / e * _RippleStrength * 0.1));

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float surfaceEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(p);

                // ①② 깊이 · 굴절 — 비튼 자리가 물 위(물보다 앞)면 비틀지 않은 자리로
                float depth0 = WaterDepth(suv, surfaceEye);
                float2 ruv = suv + n.xz * _Refraction * saturate(depth0 * 4.0);
                float depth = WaterDepth(ruv, surfaceEye);
                if (depth < 0.0) { ruv = suv; depth = depth0; }
                depth = max(depth, 0.0);
                float viewDown = saturate(v.y * 1.2 + 0.15);                    // 비스듬히 보면 깊이가 길게 잡힘 → 보정
                float d01 = saturate(depth * viewDown / _DepthMax);
                half3 bottom = SampleSceneColor(ruv) * _ShallowColor.rgb;
                half3 water = lerp(bottom, _DeepColor.rgb, pow(d01, 0.6h));

                // ④ 반사 · 반사점
                half lit; Light light;
                half3 dummy = NatToon(half3(1, 1, 1), p, n, v, suv, _StyleEdge, _StyleSoft, _StyleShadowSharp, _StyleShadowColor, _StyleRimColor, 0.0h, 1.0h, lit, light);
                half3 R = reflect(-v, n);
                half3 env = GlossyEnvironmentReflection(R, p, 0.04h, 1.0h, suv);
                half fres = 0.02h + 0.98h * pow(1.0h - saturate(dot(n, v)), _FresnelPower);
                water = lerp(water, env, fres * _ReflectStrength);
                half glint = smoothstep(_SpecSize, _SpecSize + (1.0h - _SpecSize) * 0.3h, saturate(dot(R, light.direction)));
                water += _SpecColor2.rgb * glint * light.color * light.shadowAttenuation;

                // ⑤ 물가 거품: 얕은 띠 + 밀려오는 줄 + 노이즈로 끊김, 해 명암 적용
                float foamBand = 1.0 - saturate(depth0 / _FoamDepth);
                float lines = frac(depth0 / _FoamDepth * 0.5 * _FoamLines - _Time.y * 0.25);
                float noise = NatNoise(p.xz * 6.0 + _Time.y * 0.3);
                half foam = step(0.55h, foamBand + noise * 0.35h) + step(0.92h, lines) * step(0.4h, foamBand) * step(0.45h, noise);
                foam = saturate(foam);
                half3 foamLit = _FoamColor.rgb * (SampleSH(half3(0, 1, 0)) + light.color * lerp(0.55h, 1.0h, lit));
                water = lerp(water, foamLit, foam);

                return half4(MixFog(water, i.fog), 1.0h);
            }
            ENDHLSL
        }
    }
}
