#ifndef KIVOTOS_BUILDING_FORWARD_PASS_INCLUDED
#define KIVOTOS_BUILDING_FORWARD_PASS_INCLUDED

// Kivotos/Building · BuildingPaint 공용 ForwardLit — 뼈대는 URP LitForwardPass(Unity 6000.3, URP 17)와 같다.
//  표면(BuildingSurface.hlsl) → 빛 계산 BuildingShade(). BuildingShade는 .shader가 이 파일보다 먼저 include한
//  BuildingLighting.hlsl(사실풍) 또는 BuildingPaintLighting.hlsl(그림풍)에 있다.
// 쉽게 말하면: 촬영장(이 파일)은 하나, 조명 담당(Lighting 파일)만 셰이더마다 바뀐다.

#include "BuildingSurface.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 texcoord : TEXCOORD0;          // Blender에서 '월드 m / 타일 크기'로 구운 UV — 그대로 쓰면 됨
    float2 staticLightmapUV : TEXCOORD1;  // UV2 = 건물 마스크 UV(라이트맵을 구우면 같은 UV를 씀)
    float2 dynamicLightmapUV : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 uv : TEXCOORD0;                // xy = UV0(재질), zw = UV2(마스크)
    float3 positionWS : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;
    half fogFactor : TEXCOORD4;
    float groundY : TEXCOORD5;            // 물체 원점 높이(피벗 = 바닥) — 높이 그라데이션 기준
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
#ifdef DYNAMICLIGHTMAP_ON
    float2 dynamicLightmapUV : TEXCOORD7;
#endif
#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD8;
#endif
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeBuildingInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif
    float sgn = input.tangentWS.w;
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
    inputData.tangentToWorld = tangentToWorld;
    inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

#if defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
#else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#endif
}

Varyings BuildingVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.uv = float4(TRANSFORM_TEX(input.texcoord, _BaseMap), input.staticLightmapUV);
    output.positionWS = vertexInput.positionWS;
    output.normalWS = normalInput.normalWS;
    output.tangentWS = half4(normalInput.tangentWS.xyz, input.tangentOS.w * GetOddNegativeScale());
    if (_WorldUV > 0.0h)
    {
        // 월드 평면 투영: 면이 가장 많이 향한 축의 평면에 붙인다(위 = xz, 동서 벽 = zy, 남북 벽 = xy).
        //  접선도 같은 축으로 다시 만들어 노멀 맵이 투영과 맞게(메시에 UV · 접선이 없어도 됨)
        float3 n = output.normalWS;
        float3 an = abs(n);
        float3 p = vertexInput.positionWS;
        float3 T, B;
        float2 w;
        if (an.y >= an.x && an.y >= an.z) { w = p.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); }
        else if (an.x >= an.z)           { w = p.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); }
        else                             { w = p.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
        T = normalize(T - n * dot(n, T));
        output.tangentWS = half4(T, dot(cross(n, T), B) >= 0.0 ? 1.0 : -1.0);
        output.uv.xy = w * _WorldUV;
    }
    output.groundY = TransformObjectToWorld(float3(0, 0, 0)).y;
#if !defined(_FOG_FRAGMENT)
    output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
#endif
    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
    output.positionCS = vertexInput.positionCS;
    return output;
}

void BuildingFragment(Varyings input, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    BuildingSurfaceInput surfaceInput;
    surfaceInput.uv = input.uv.xy;
    surfaceInput.uv2 = input.uv.zw;
    surfaceInput.positionWS = input.positionWS;
    surfaceInput.normalWS = input.normalWS;
    surfaceInput.groundY = input.groundY;
    surfaceInput.screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    SurfaceData surfaceData;
    InitializeBuildingSurface(surfaceInput, surfaceData);
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    InputData inputData;
    InitializeBuildingInputData(input, surfaceData.normalTS, inputData);
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif
    half4 color = BuildingShade(inputData, surfaceData, input.groundY);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = 1.0h;
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
