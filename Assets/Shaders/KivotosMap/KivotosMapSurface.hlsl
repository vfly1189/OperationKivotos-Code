#ifndef KIVOTOS_MAP_SURFACE_INCLUDED
#define KIVOTOS_MAP_SURFACE_INCLUDED

// Kivotos/Map 표면 만들기 — 빛 계산 '앞단'. 여기서 만든 SurfaceData 를 URP UniversalFragmentPBR 에 그대로 넘긴다.
// 순서: 사진 재질(색 · 노멀 · 마스크) → 디테일 노멀(작은 반복 깨기) → 월드 얼룩(큰 반복 깨기) → 때 → 지역 채도
// 쉽게 말하면: 빛은 URP 가 계산하고, 우리는 '어떤 재료가 어떤 상태로 놓여 있나'만 정한다.

#include "KivotosMapCommon.hlsl"

// uvMeters = 메시 UV0(실제 m) · normalWS = 정점 노멀(모래가 위를 보는 면에 쌓이는지) · vertexColor.r = 때 칠한 곳 · groundY = 물체 원점 높이(피벗 = 바닥 규칙)
void InitializeKivotosMapSurface(float2 uvMeters, float3 positionWS, half3 normalWS, half4 vertexColor, float groundY, out SurfaceData surface)
{
    surface = (SurfaceData)0;
    float2 uv = uvMeters / max(_TileSize, 0.001) * _BaseMap_ST.xy + _BaseMap_ST.zw;

    // 1) 사진 재질
    half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
    // 사진 무늬 세기 — 가장 작은 밉(1 × 1) = 사진 평균색. 평균 쪽으로 당기면 얼룩 · 무늬만 옅어지고 평균색(= 목표색)은 그대로
    half3 albedoMean = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(0.5, 0.5), 12).rgb * _BaseColor.rgb;
    albedo.rgb = max(lerp(albedoMean, albedo.rgb, _AlbedoContrast), 0.0h);
    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
    half metallic = mask.r * _Metallic;
    half occlusion = lerp(1.0h, mask.g, _OcclusionStrength);
    half detailMask = mask.b;
    half smoothness = mask.a * _Smoothness;

#if defined(_NORMALMAP)
    half3 normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
#else
    half3 normalTS = half3(0, 0, 1);
#endif

    // 2) 디테일 노멀 — 사진 재질보다 훨씬 작은 주기(_DetailTileSize m)의 잔결. 마스크 B 로 어디에 얹을지
#if defined(_DETAIL_NORMAL)
    half3 detailTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvMeters / max(_DetailTileSize, 0.001)), _DetailNormalScale * detailMask);
    normalTS = normalize(BlendNormalRNM(normalTS, detailTS));
#endif

    // 3) 월드 얼룩 — 몇 m 단위로 밝기 · 매끈함을 살짝 흔들어, 같은 사진 무늬가 바둑판처럼 반복돼 보이는 것을 깬다
    float blotch = KivotosBlotch(positionWS, _BlotchSize);
    albedo.rgb *= 1.0 + (blotch - 0.5) * 2.0 * _BlotchStrength;
    smoothness *= 1.0 + (blotch - 0.5) * _BlotchStrength;

    // 4) 때 — 바닥에서 위로 옅어지는 오염(빗물 튐 · 흙) + 정점 색 R 로 칠한 곳(처마 밑 · 모서리 물자국)
    float height = positionWS.y - groundY;
    half grime = saturate(1.0 - height / max(_GrimeHeight, 0.01));
    grime = grime * grime * _GrimeStrength;   // 바닥 바로 위가 가장 진함
#if defined(_GRIME_VERTEX)
    grime += vertexColor.r * _GrimeVertexStrength;
#endif
    grime = saturate(grime * (0.55 + 0.9 * KivotosBlotch(positionWS + 41.0, _BlotchSize * 0.35)));   // 고르게 칠한 띠가 아니라 얼룩지게
    albedo.rgb = lerp(albedo.rgb, albedo.rgb * _GrimeColor.rgb, grime);
    smoothness *= lerp(1.0h, _GrimeSmoothness, grime);

    // 5) 모래 덮임(아비도스 — 전역값이 켜진 지역만). 덮인 곳 = 모래 색 · 모래 물결 노멀 · 거칠고 금속 아님
    half sand = KivotosSandAmount(positionWS, groundY, normalWS, _SandWall, _SandTop);
    albedo.rgb = lerp(albedo.rgb, KivotosSandAlbedo(positionWS, normalWS), sand);
    normalTS = normalize(lerp(normalTS, KivotosSandNormalTS(positionWS, normalWS), sand));
    smoothness = lerp(smoothness, 0.15h, sand);
    metallic = lerp(metallic, 0.0h, sand);
    occlusion = lerp(occlusion, 1.0h, sand);

    // 5.5) 그린 듯한 색 변화(_PAINT) — 애니 배경처럼 한 면 안에서도 색이 흐르게
    //  · 높이 그라데이션: 바닥 쪽 어둡고 붉은 보라 → 위쪽 밝고 하늘빛 (빛이 위에서 오고 땅에서 반사가 적은 느낌)
    //  · 색 번짐: 몇 유닛 덩어리로 따뜻함 · 차가움이 번갈아 (물감이 고르게 안 칠해진 느낌)
    //  · 위를 보는 면은 하늘빛 더하기, 아래를 보는 면(처마 밑)은 어둡게 → 면 경계가 또렷
#if defined(_PAINT)
    {
        half hN = saturate(height / max(_PaintHeight, 0.01));
        albedo.rgb *= lerp(_PaintBottom.rgb, _PaintTop.rgb, smoothstep(0.0h, 1.0h, hN));
        half wash = (half)KivotosBlotch(positionWS + 7.3, _PaintWashSize) - 0.5h;
        albedo.rgb *= 1.0h + wash * 2.0h * _PaintWashStrength * half3(1.0h, 0.25h, -0.9h);
        albedo.rgb *= 1.0h + _PaintSky * saturate(normalWS.y) * half3(0.55h, 0.8h, 1.2h);
        albedo.rgb *= 1.0h - _PaintUnderside * saturate(-normalWS.y);
        // 세로로 길쭉한 노이즈(폭 _PaintStreakSize, 높이 8배) → 위에서 흘러내린 듯한 붓 자국. 가로 처마는 길이 따라 밝기 · 색이 흔들림
        float sw = max(_PaintStreakSize, 0.01);
        half streak = (half)KivotosValueNoise(float3(positionWS.x / sw, positionWS.y / (sw * 8.0), positionWS.z / sw)) - 0.5h;
        albedo.rgb *= 1.0h + streak * 2.0h * _PaintStreak * half3(1.0h, 0.9h, 0.75h);
    }
#endif

    // 6) 지역 채도(RegionLook → LookSettings 전역값, 맵만)
    albedo.rgb = KivotosSaturation(albedo.rgb, KivotosLookMul(_LookMap).x);

    surface.albedo = saturate(albedo.rgb);
    surface.alpha = 1.0h;
    surface.metallic = saturate(metallic);
    surface.specular = half3(0, 0, 0);
    surface.smoothness = saturate(smoothness);
    surface.occlusion = occlusion;
    surface.normalTS = normalTS;
#if defined(_EMISSION)
    surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb * _EmissionColor.rgb;
#else
    surface.emission = half3(0, 0, 0);
#endif
}

// ForwardPass 가 부르는 이름(셰이더마다 표면 함수만 바꿔 끼움)
void InitializeKivotosSurface(KivotosSurfaceInput i, out SurfaceData surface)
{
    InitializeKivotosMapSurface(i.uvMeters, i.positionWS, normalize(i.normalWS), i.color, i.groundY, surface);
}

#endif
