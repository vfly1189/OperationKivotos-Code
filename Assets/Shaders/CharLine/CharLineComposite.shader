// 화면 공간 안쪽 선 — CharLineFeature가 후처리 직전에 화면 전체에 한 번 그린다.
//  입력: _CharLineTex (CharToon의 CharLineNormals 패스 결과: RG 노멀 · B 가중치 · A 뷰 깊이), _SceneDepthTex (카메라 깊이)
//  캐릭터 픽셀마다 상하좌우 이웃과 비교해
//   - 노멀이 크게 꺾이면 선 (붙어 있는 부위: 허벅지끼리 · 팔과 몸통)
//   - 이웃이 꽤 멀면 선 (겹침: 팔이 몸 앞을 지남)
//  이웃이 캐릭터 밖이면 건너뛴다 — 바깥 실루엣은 반전 메시 외곽선이 맡는다(MSAA로 매끈).
//  선은 "앞쪽 면" 한쪽에만 긋는다(이웃이 나보다 멀 때만) → 굵기가 두 배로 되지 않는다.
//  색은 곱하기 블렌드(Blend DstColor Zero): 그 자리 화면 색 × 선 색 → 피부 위는 진한 살색, 옷 위는 진한 옷색.
Shader "Hidden/OperationKivotos/CharLineComposite"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CharLineComposite"
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            TEXTURE2D_X(_CharLineTex);
            TEXTURE2D_X_FLOAT(_SceneDepthTex);
            float4 _CharLineSize;   // xy = 텍스처 크기(px) · zw = 미사용

            // LookSettings가 넣는 전역값. 컴포넌트가 없으면(_LookActive = 0) 아래 기본값
            half _LookActive;
            float4 _LookCharInner;       // x 선 굵기(1080p 기준 px) · y 노멀 문턱(1 − cos) · z 깊이 문턱(거리 대비 비율) · w 세기
            float4 _LookCharInnerColor;  // rgb 곱할 색
            float4 _LookCharLine;        // y = 외곽선 밝기 배율 — 안쪽 선도 반전 메시 외곽선과 같은 밝기를 따른다(슬라이더 하나)

            static const float4 kDefaultInner = float4(1.0, 0.25, 0.03, 1.0);
            static const float3 kDefaultInnerColor = float3(0.133, 0.105, 0.148);   // (0.4, 0.36, 0.42)를 선형으로 — 반전 메시 외곽선 기본색과 같다

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 param = (_LookActive > 0.5) ? _LookCharInner : kDefaultInner;
                float3 lineColor = (_LookActive > 0.5) ? saturate(_LookCharInnerColor.rgb * _LookCharLine.y) : kDefaultInnerColor;

                int2 size = int2(_CharLineSize.xy);
                int2 p = int2(input.positionCS.xy);
                float4 c = LOAD_TEXTURE2D_X(_CharLineTex, p);
                if (c.a <= 0.0 || c.b <= 0.0)
                    return half4(1, 1, 1, 1);   // 캐릭터가 아니거나 선을 안 받는 재질(얼굴 · 눈)

                // 맵 물체에 가려진 캐릭터 부분에는 긋지 않는다 (캐릭터 버퍼에는 맵이 없으므로 카메라 깊이와 비교)
                float sceneEye = LinearEyeDepth(LOAD_TEXTURE2D_X(_SceneDepthTex, p).r, _ZBufferParams);
                if (c.a > sceneEye + 0.02 + c.a * 0.01)
                    return half4(1, 1, 1, 1);

                float3 n = UnpackNormalOctQuadEncode(c.rg);
                int r = max(1, (int)round(param.x * _CharLineSize.y / 1080.0));
                int2 dirs[4] = { int2(r, 0), int2(-r, 0), int2(0, r), int2(0, -r) };

                float edge = 0.0;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float4 q = LOAD_TEXTURE2D_X(_CharLineTex, clamp(p + dirs[i], int2(0, 0), size - 1));
                    if (q.a <= 0.0 || q.a < c.a)
                        continue;   // 캐릭터 밖(실루엣) 또는 이웃이 더 앞 → 선은 그쪽 면이 긋는다
                    float3 nq = UnpackNormalOctQuadEncode(q.rg);
                    float normalEdge = smoothstep(param.y, param.y * 1.5, 1.0 - dot(n, nq));
                    float depthEdge = step(param.z * c.a, q.a - c.a);
                    edge = max(edge, max(normalEdge, depthEdge));
                }

                edge *= c.b * param.w;
                return half4(lerp(float3(1, 1, 1), lineColor, edge), 1);
            }
            ENDHLSL
        }
    }
}
