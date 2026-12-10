// 잔디 바닥 (12-09, 젠레스 캠퍼스) — 풀잎(Kivotos/Grass) 아래 깔리는 땅. UV 없는 블록아웃 메시라 전부 월드 좌표로 칠한다
//  색 = NatGrassColor(풀잎 뿌리와 같은 식) × 사진 잔디 결(_DetailTex 밝기 ÷ 평균 → 1 근처에서 흔들림)
//  가장자리 = 잔디 마스크 G(번진 값)가 낮은 곳(길 · 물 옆)을 흙빛으로 살짝 → 밟혀서 닳은 테두리
//  명암 = 건물과 같은 셀 명암(위를 보는 법선)
// 쉽게 말하면: 풀밭 그림의 밑칠. 멀리서는 이 밑칠만 보이고, 가까이 오면 그 위로 풀잎이 솟는다.
Shader "Kivotos/GrassGround"
{
    Properties
    {
        [Header(Ground Color)]
        _GrassBase("Base", Color) = (0.1, 0.22, 0.045, 1)
        _GrassDark("Dark Patch", Color) = (0.06, 0.15, 0.04, 1)
        _GrassLight("Light Patch", Color) = (0.16, 0.30, 0.06, 1)
        _GrassDry("Dry Patch", Color) = (0.25, 0.26, 0.08, 1)
        _GrassPatch("Patch (scale, dark, light, dry)", Vector) = (0.05, 0.6, 0.5, 0.25)
        _GroundDark("Ground Under Blades", Range(0, 1)) = 0.85
        [Header(Detail)]
        [NoScaleOffset] _DetailTex("Detail (photo)", 2D) = "grey" {}
        _DetailMean("Detail Mean", Float) = 0.17
        _DetailTile("Detail Tile (1/world)", Float) = 0.4
        _DetailAmount("Detail Amount", Range(0, 1)) = 0.5
        [Header(Edge)]
        [NoScaleOffset] _MaskTex("Lawn Mask (R lawn, G blurred)", 2D) = "white" {}
        _MaskRect("Mask Rect (xMin, zMin, 1/w, 1/h)", Vector) = (0, 0, 0.001, 0.001)
        _EdgeColor("Edge Color (worn soil)", Color) = (0.22, 0.2, 0.1, 1)
        _EdgeAmount("Edge Amount", Range(0, 1)) = 0.45
        [Header(Toon)]
        _StyleEdge("Edge", Float) = 0.05
        _StyleSoft("Soft", Float) = 0.025
        _StyleShadowSharp("Shadow Sharp", Float) = 0.04
        _StyleShadowColor("Shade Color", Color) = (0.42, 0.5, 1, 0.45)
        _StyleRimColor("Rim Color", Color) = (0.9, 0.95, 1, 0.45)
        _StyleSaturation("Saturation", Float) = 1.2
        _ZBiasFactor("Z Bias Factor", Float) = 0
        _ZBiasUnits("Z Bias Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "NatureCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _GrassBase, _GrassDark, _GrassLight, _GrassDry; float4 _GrassPatch; half _GroundDark;
            float _DetailMean, _DetailTile; half _DetailAmount;
            float4 _MaskRect; half4 _EdgeColor; half _EdgeAmount;
            half _StyleEdge, _StyleSoft, _StyleShadowSharp; half4 _StyleShadowColor, _StyleRimColor; half _StyleSaturation;
            float _ZBiasFactor, _ZBiasUnits;
        CBUFFER_END
        TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
        TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
        struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Offset [_ZBiasFactor], [_ZBiasUnits]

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

            half4 Frag(Varyings i) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                half3 col = NatGrassColor(xz, _GrassBase.rgb, _GrassDark.rgb, _GrassLight.rgb, _GrassDry.rgb, (half4)_GrassPatch) * _GroundDark;
                half3 d = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, xz * _DetailTile).rgb;
                half lum = dot(d, half3(0.2126h, 0.7152h, 0.0722h)) / max(_DetailMean, 0.01h);
                col *= lerp(1.0h, clamp(lum, 0.4h, 1.8h), _DetailAmount);
                half2 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, (xz - _MaskRect.xy) * _MaskRect.zw).rg;
                half edge = 1.0h - smoothstep(0.45h, 0.9h, mask.g);
                edge *= smoothstep(0.35h, 0.6h, (half)NatNoise(xz * 1.3) + edge * 0.5h);   // 닳은 자리 경계를 들쭉날쭉하게
                col = lerp(col, _EdgeColor.rgb, edge * _EdgeAmount);
                col = NatSaturate(col, _StyleSaturation);

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(i.positionWS);
                half lit; Light light;
                half3 c = NatToon(col, i.positionWS, half3(0, 1, 0), v, suv,
                                  _StyleEdge, _StyleSoft, _StyleShadowSharp, _StyleShadowColor, _StyleRimColor, 0.0h, 1.0h, lit, light);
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
            Offset [_ZBiasFactor], [_ZBiasUnits]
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
            Offset [_ZBiasFactor], [_ZBiasUnits]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Frag() : SV_Target { return half4(0.0h, 1.0h, 0.0h, 0.0h); }
            ENDHLSL
        }
    }
}
