#ifndef KIVOTOS_MAP_FORWARD_PASS_INCLUDED
#define KIVOTOS_MAP_FORWARD_PASS_INCLUDED

// Kivotos/Map ForwardLit — URP LitForwardPass.hlsl(Unity 6000.3, URP 17)와 같은 뼈대.
// 다른 점: 표면을 InitializeKivotosMapSurface 로 만든다(월드 위치 · 정점 색 · 물체 원점 높이가 필요해 항상 넘김).
// 빛 계산은 URP UniversalFragmentPBR 그대로 — 그림자 · SSAO · 반사 프로브 · 추가 광원 · 데칼 · 안개가 URP Lit 과 똑같이 동작한다.

#include "KivotosMapCommon.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
// 표면 함수 InitializeKivotosSurface 는 .shader 가 이 파일보다 먼저 include 한 Surface 파일에 있다
//  (Kivotos/Map → KivotosMapSurface.hlsl · Kivotos/MapGlass → KivotosMapGlassSurface.hlsl)

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 texcoord : TEXCOORD0;          // 실제 m
    float2 staticLightmapUV : TEXCOORD1;
    float2 dynamicLightmapUV : TEXCOORD2;
    half4 color : COLOR;                  // R = 때 칠한 곳(_GRIME_VERTEX 켠 재질만)
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;          // xyz 탄젠트 · w 부호
    half4 color : TEXCOORD4;
    half fogFactor : TEXCOORD5;
    float groundY : TEXCOORD6;            // 물체 원점 높이(피벗 = 바닥)
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
#ifdef DYNAMICLIGHTMAP_ON
    float2 dynamicLightmapUV : TEXCOORD9;
#endif
#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD10;
#endif
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeKivotosInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    float sgn = input.tangentWS.w;
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
    inputData.tangentToWorld = tangentToWorld;
    inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
    inputData.viewDirectionWS = viewDirWS;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
#if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = input.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = input.staticLightmapUV;
    #else
    inputData.vertexSH = input.vertexSH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = input.probeOcclusion;
    #endif
#endif
}

// URP LitForwardPass.InitializeBakedGIData 와 같음(라이트맵 · 프로브 볼륨 · SH 중 켜진 것)
void InitializeKivotosBakedGI(Varyings input, inout InputData inputData)
{
#if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
#elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS, inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
#else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
#endif
}

Varyings KivotosMapVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.uv = input.texcoord;
    output.positionWS = vertexInput.positionWS;
    output.normalWS = normalInput.normalWS;
    output.tangentWS = half4(normalInput.tangentWS.xyz, input.tangentOS.w * GetOddNegativeScale());
    output.color = input.color;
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

void KivotosMapFragment(Varyings input, FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC, out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    KivotosSurfaceInput surfaceInput;
    surfaceInput.uvMeters = input.uv;
    surfaceInput.positionWS = input.positionWS;
    surfaceInput.normalWS = input.normalWS;
    surfaceInput.tangentWS = input.tangentWS;
    surfaceInput.color = input.color;
    surfaceInput.groundY = input.groundY;
    SurfaceData surfaceData;
    InitializeKivotosSurface(surfaceInput, surfaceData);
    // 뒷면 = 건물 안쪽(양면 재질만 그려짐 — 무너진 건물 구멍 너머). 안은 빛이 덜 듦 → 어둡게 · 반사 · 발광 없음, 노멀은 안쪽으로
    if (IS_FRONT_VFACE(isFrontFace, true, false) == false)
    {
        surfaceData.albedo *= 0.28h;
        surfaceData.smoothness = 0.1h;
        surfaceData.metallic = 0.0h;
        surfaceData.emission = half3(0, 0, 0);
        input.normalWS = -input.normalWS;
    }
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    InputData inputData;
    InitializeKivotosInputData(input, surfaceData.normalTS, inputData);
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);   // URP 데칼(물자국 · 얼룩)이 표면 위에 얹힘
#endif
    InitializeKivotosBakedGI(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
#if defined(_PAINT)
    // 그림자 쪽 색조 — 해를 등진 면 · 그림자 진 곳을 회색 대신 보라빛으로(밝기는 유지, 채도는 조금 올림)
    //  색은 캐릭터 CharToon 과 같은 공용 그림자 색을 따라가서, 캐릭터와 건물 그림자가 같은 색으로 묶인다
    {
        Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
        half lit = saturate(dot(inputData.normalWS, mainLight.direction)) * mainLight.shadowAttenuation;
        half shade = (1.0h - smoothstep(0.0h, 0.35h, lit)) * _PaintShadowAmount;
        half3 tint = lerp(_PaintShadowTint.rgb, _LookShadowTint.rgb, _LookShadowTint.a * _PaintFollowLook);
        tint /= max(dot(tint, half3(0.2126h, 0.7152h, 0.0722h)), 0.01h);
        half3 shadowed = max(KivotosSaturation(color.rgb, _PaintShadowSaturation), 0.0h) * tint;
        color.rgb = lerp(color.rgb, shadowed, shade);
    }
#endif
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = 1.0h;
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
