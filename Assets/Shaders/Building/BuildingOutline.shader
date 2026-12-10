// Kivotos/BuildingOutline — 건물 외곽선(뒤집은 껍데기) (12-09, 건물 화풍 비교 LookDev: 젠레스 존 제로풍)
//  같은 메시를 한 번 더 그리되 앞면을 버리고(Cull Front) 법선 방향으로 살짝 부풀린다 → 몸체 뒤로 테두리만 보임.
//  두께는 카메라 거리에 비례(= 화면에서 거의 같은 굵기), _MaxWidth로 상한.
//  상자 모서리에서 테두리가 갈라지지 않도록, 이 셰이더를 쓰는 메시는 같은 자리 꼭짓점의 법선을 평균낸 복사본을 쓴다(BuildingStyleLookDev).
//  쉽게 말하면: 건물을 살짝 크게 부풀린 검은 그림자 껍데기를 뒤에 하나 더 두는 것.
Shader "Kivotos/BuildingOutline"
{
    Properties
    {
        _OutlineColor("Outline Color", Color) = (0.08, 0.08, 0.12, 1)
        _OutlineWidth("Width per 10 units distance", Float) = 0.03
        _MaxWidth("Max Width (units)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float _MaxWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fog : TEXCOORD0;
            };

            Varyings OutlineVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float width = min(_OutlineWidth * distance(positionWS, _WorldSpaceCameraPos) * 0.1, _MaxWidth);
                output.positionCS = TransformWorldToHClip(positionWS + normalWS * width);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 OutlineFragment(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
