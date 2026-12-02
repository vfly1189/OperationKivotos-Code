#ifndef CHAR_TOON_LINE_NORMALS_PASS_INCLUDED
#define CHAR_TOON_LINE_NORMALS_PASS_INCLUDED

// 안쪽 선용 캐릭터 버퍼 — CharLineFeature가 이 패스(LightMode CharLineNormals)가 있는 물체만 따로 그린다.
//  CharToon만 이 패스를 가지므로 "캐릭터만" 그려지고 맵은 자동으로 빠진다.
//  출력 (RGBA16F): RG = 뷰 공간 노멀(옥타 인코딩) · B = 이 재질의 안쪽 선 가중치 · A = 카메라 거리(뷰 깊이, m)
//  지워진 곳은 A = 0 → "캐릭터 없음"

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

struct LineNormalsAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 texcoord   : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct LineNormalsVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 normalVS   : TEXCOORD1;
    float  eyeDepth   : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

LineNormalsVaryings CharLineNormalsVertex(LineNormalsAttributes input)
{
    LineNormalsVaryings output = (LineNormalsVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 positionVS = TransformWorldToView(positionWS);
    output.positionCS = TransformWViewToHClip(positionVS);
    output.normalVS = TransformWorldToViewNormal(TransformObjectToWorldNormal(input.normalOS), false);
    output.eyeDepth = -positionVS.z;
    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
    return output;
}

float4 CharLineNormalsFragment(LineNormalsVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    // 알파 컷 재질(머리카락 끝 등)은 본 패스와 같은 자리를 잘라낸다
    Alpha(SampleCharAlbedo(input.uv).a, half4(1, 1, 1, 1), _Cutoff);

    // 양면 재질의 뒷면은 노멀을 뒤집는다 — 안 그러면 뒷면이 보이는 자리마다 가짜 선이 생긴다
    float3 normalVS = normalize(input.normalVS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
    return float4(PackNormalOctQuadEncode(normalVS), _InnerLineWeight, input.eyeDepth);
}

#endif
