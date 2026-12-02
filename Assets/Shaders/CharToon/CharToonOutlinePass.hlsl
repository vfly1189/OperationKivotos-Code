#ifndef CHAR_TOON_OUTLINE_PASS_INCLUDED
#define CHAR_TOON_OUTLINE_PASS_INCLUDED

// 외곽선 — 반전 메시(inverted hull)
//  메시를 노멀 방향으로 살짝 부풀린 뒤 뒷면만 그린다(Cull Front). 앞면에 가려지지 않은 테두리만 남는다.
//  부풀리는 양을 클립 공간에서 픽셀 단위로 정해서, 카메라 거리와 상관없이 화면에서 같은 굵기가 된다.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct OutlineAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    half4  color      : COLOR;      // a = 부위별 굵기 (모델에 들어 있는 값)
    float2 texcoord   : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    half   fogFactor  : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings CharToonOutlineVertex(OutlineAttributes input)
{
    OutlineVaryings output = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

    // 1. 뷰 공간에서 카메라 반대쪽으로 살짝 민다 — 몸 안쪽(팔이 몸 앞을 지날 때 등)에 선이 덜 생긴다
    float3 positionVS = TransformWorldToView(positionWS);
    positionVS.z -= _OutlineZOffset;
    float4 positionCS = TransformWViewToHClip(positionVS);

    // 2. 노멀을 화면 방향으로 투영해 그 방향으로 픽셀 단위만큼 민다 (CharOutlinePush — CharToonInput.hlsl)
    positionCS = CharOutlinePush(positionCS, mul((float3x3)UNITY_MATRIX_VP, normalWS).xy, input.color.a);

    output.positionCS = positionCS;
    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    output.fogFactor = ComputeFogFactor(positionCS.z);
    return output;
}

half4 CharToonOutlineFragment(OutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 baseSample = SampleCharAlbedo(input.uv);
    half alpha = Alpha(baseSample.a, half4(1, 1, 1, 1), _Cutoff);

    // 선 색 = 그 자리 재질 색을 진하게(채도↑) · 어둡게(색 곱하기). 회색 선보다 덜 튀고 색과 어울린다
    half3 color = saturate(AdjustSaturation(baseSample.rgb, _OutlineSaturation)) * _OutlineColor.rgb * LookMul(_LookCharLine).y; // LookSettings 밝기 배율
    color = MixFog(color, input.fogFactor);
    return half4(color, alpha);
}

#endif
