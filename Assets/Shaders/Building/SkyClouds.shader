// Kivotos/SkyClouds — 뭉게구름 하늘(스카이박스) (12-09, 건물 화풍 고퀄 LookDev)
//  하늘 = 지평선 → 꼭대기 그라데이션 + 해(원반 · 번짐) + 구름 한 층.
//  구름: 시선을 높은 평면에 투영한 좌표의 fbm 노이즈를 문턱(_CloudCover)으로 잘라 덩어리를 만들고,
//        해 쪽으로 조금 옮긴 곳의 밀도와 비교해 '해를 등진 쪽 = 그늘'을 칠한다(구름 자체 그림자).
//        가장자리(얇은 곳)가 해 근처에 있으면 은빛 테두리.
//  _CloudSoft를 작게 = 경계가 딱 떨어지는 애니 구름, 크게 = 사실적인 뭉게구름.
//  해 방향(_SunDir)은 에디터 도구가 넣는다(반사 프로브를 구울 때도 같은 하늘이 되게 — 조명 상수에 기대지 않음).
// 쉽게 말하면: 하늘색 둥근 천장에 구름 무늬를 그리고, 해 반대편 구름 아래쪽만 살짝 어둡게 칠한 것.
Shader "Kivotos/SkyClouds"
{
    Properties
    {
        _Zenith("Zenith", Color) = (0.16, 0.38, 0.82, 1)
        _Horizon("Horizon", Color) = (0.68, 0.80, 0.93, 1)
        _GroundColor("Ground", Color) = (0.35, 0.36, 0.38, 1)
        _HorizonSharp("Gradient Power", Range(0.1, 2)) = 0.5
        _SunDir("Sun Direction (to sun)", Vector) = (0.3, 0.7, -0.5, 0)
        _SunColor("Sun Color", Color) = (1, 0.95, 0.88, 1)
        _SunSize("Sun Radius (deg)", Range(0.1, 5)) = 0.8
        _SunGlow("Sun Glow", Range(0, 3)) = 0.6
        _CloudLit("Cloud Lit", Color) = (1, 0.99, 0.97, 1)
        _CloudShade("Cloud Shade", Color) = (0.62, 0.68, 0.78, 1)
        _CloudCover("Cloud Cover", Range(0, 1)) = 0.5
        _CloudSoft("Cloud Edge Softness", Range(0.005, 0.4)) = 0.15
        _CloudScale("Cloud Scale", Range(0.2, 4)) = 1
        _CloudSeed("Cloud Offset", Vector) = (0, 0, 0, 0)
        _Exposure("Exposure", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _GroundColor, _SunColor, _CloudLit, _CloudShade;
                float4 _SunDir, _CloudSeed;
                half _HorizonSharp, _SunSize, _SunGlow, _CloudCover, _CloudSoft, _CloudScale, _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings SkyVertex(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            float SkyHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float SkyNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(SkyHash(i), SkyHash(i + float2(1, 0)), f.x), lerp(SkyHash(i + float2(0, 1)), SkyHash(i + float2(1, 1)), f.x), f.y);
            }

            float SkyFbm(float2 p, int octaves)
            {
                float s = 0, a = 0.5;
                const float2x2 m = float2x2(1.6, 1.2, -1.2, 1.6);   // 옥타브마다 돌려서 격자 줄무늬 없앰
                for (int k = 0; k < octaves; k++) { s += a * SkyNoise(p); p = mul(m, p); a *= 0.5; }
                return s;
            }

            // 구름 밀도: 큰 덩어리(뭉게) − 잔 디테일(가장자리 침식)
            float CloudDensity(float2 uv)
            {
                float big = SkyFbm(uv * 0.55, 4);
                float detail = SkyFbm(uv * 2.4 + 7.1, 5);
                return big + (detail - 0.5) * 0.28;
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float3 sunDir = normalize(_SunDir.xyz);
                float up = d.y;
                float mu = dot(d, sunDir);

                // 하늘 그라데이션 + 땅
                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(up), _HorizonSharp));
                col = lerp(col, _GroundColor.rgb, smoothstep(0.0, 0.08, -up));

                // 해 번짐(넓은 것 + 좁은 것)
                half glow = pow(saturate(mu), 6.0) * 0.25 + pow(saturate(mu), 64.0) * 0.6;
                col += _SunColor.rgb * glow * _SunGlow;

                // 구름
                half cloud = 0;
                if (up > 0.0)
                {
                    float2 uv = d.xz / (up + 0.12) * _CloudScale + _CloudSeed.xy;
                    float t = lerp(0.78, 0.36, _CloudCover);                  // 문턱: 덮임이 클수록 낮게
                    float dens = CloudDensity(uv);
                    cloud = smoothstep(t, t + _CloudSoft, dens);
                    float2 toSun = normalize(sunDir.xz + 1e-4) * 0.18;
                    float dl = CloudDensity(uv + toSun);                      // 해 쪽 밀도가 높으면 = 이 점은 그늘
                    half occl = saturate((dl - t) / (_CloudSoft * 2.0 + 0.04));
                    half inner = saturate((dens - t) / (_CloudSoft * 4.0 + 0.08));
                    half3 cc = lerp(_CloudLit.rgb, _CloudShade.rgb, saturate(occl * 0.85 + inner * 0.25));
                    cc += _SunColor.rgb * pow(saturate(mu), 8.0) * (1.0 - inner) * 0.9;   // 은빛 테두리
                    cloud *= smoothstep(0.015, 0.2, up);                       // 지평선 쪽은 옅게(공기 원근)
                    col = lerp(col, cc, cloud);
                }

                // 해 원반(구름이 가림)
                half disk = smoothstep(cos(radians(_SunSize)), cos(radians(_SunSize * 0.85)), mu);
                col += _SunColor.rgb * disk * 30.0 * (1.0 - cloud);

                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
