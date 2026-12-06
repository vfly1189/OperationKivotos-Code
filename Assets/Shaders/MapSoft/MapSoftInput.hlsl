#ifndef MAP_SOFT_INPUT_INCLUDED
#define MAP_SOFT_INPUT_INCLUDED

// MapSoft 입력 — 모든 패스(Forward · ShadowCaster · DepthOnly · DepthNormals)가 같은 CBUFFER를 써야 SRP Batcher가 묶는다.
// URP 패스 파일(ShadowCasterPass 등)이 _BaseMap · _BaseColor · _Cutoff 이름을 쓰므로 그대로 둔다.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half _Cutoff;
half _BumpScale;   // 노멀맵 세기 (_NORMALMAP 켠 재질만 씀). 텍스처 _BumpMap 선언은 URP SurfaceInput.hlsl에 있음

// 재질 색 스타일 (빛 계산 전에 텍스처 색을 고친다)
half4 _AlbedoTint;
half _AlbedoGamma;
half _AlbedoSaturation;

// 명암 — 경계를 얼마나 뒤쪽까지 감쌀지 + 감싼 값을 넓게 한 번 끊기(반셀)
half _Wrap;
half _ShadeMidPoint;
half _ShadeSoftness;

// 그림자 — 해를 등진 면 · 받는 그림자 · SSAO를 하나의 "그림자 양"으로 합쳐 같은 색으로 칠한다
//  (툰이 아니라 명암이 연속이므로 두 색으로 나눌 필요가 없다)
half4 _ShadowColor;
half _ShadowSaturation;
half _ShadowBrightness;

// 명암 경계 띠 — 캐릭터(CharToon)와 같은 화풍
half4 _BorderColor;
half _BorderStrength;

half _MainLightMax;
half _AmbientStrength;
half _SSAODirectStrength;
half _AdditionalLightStrength;

// 유리 · 발광 마스크 (_GLASSMASK 켠 재질만 씀, 값 설명은 MapSoft.shader Properties)
half _GlassReflectMin;
half _GlassReflectMax;
half _GlassFresnelPower;
half4 _GlassSkyTop;
half4 _GlassSkyHorizon;
half4 _GlassGround;
half _GlassHeightRange;
half _GlassHeightBias;
half _GlassStreak;
half _GlassStreakPeriod;
half _GlassSpecular;
half _GlassGlintSize;
half _EmissionStrength;
#ifdef MAP_GROUND
#include "../MapGround/MapGroundFields.hlsl"   // 바닥 셰이더(MapGround)만 쓰는 값 — 같은 CBUFFER 안에 있어야 SRP Batcher가 묶는다
#endif
CBUFFER_END

TEXTURE2D(_MaskMap);
SAMPLER(sampler_MaskMap);

// 맵 그림자 색 — LookSettings가 넣는다. 캐릭터 그림자 색(_LookShadowTint)과 분리했다(2026-12-02, 실험 17):
//  같은 보라빛 공용색 · 밝기를 쓰면 캐릭터에 맞춘 연한 그림자가 맵에도 걸려, 그림자가 어두워지지 않고 색만 보라로 바뀌었다.
//  원작 맵 그림자는 진하고 거의 무채색 → 맵은 자기 색 하나(밝기 포함)로 정한다.
//  a = 1이면 사용. 컴포넌트가 없으면 0 → 재질 _ShadowColor × _ShadowBrightness
half4 _LookMapShadow;
//  나머지는 배율 (LookSettings). 컴포넌트가 없으면 _LookActive = 0 → LookMul()이 1 → 재질 값 그대로
half _LookActive;
half4 _LookMap;         // x 채도 · y 그림자 채도

half4 LookMul(half4 v) { return lerp(half4(1, 1, 1, 1), v, _LookActive); }

// 채도 조절: 밝기(휘도)는 그대로 두고 회색과의 거리만 늘리거나 줄인다. 1 = 원본
half3 AdjustSaturation(half3 color, half saturation)
{
    half l = dot(color, half3(0.2126, 0.7152, 0.0722));
    return lerp(half3(l, l, l), color, saturation);
}

// 재질 색 스타일 조정
//  1. 감마: 1보다 작으면 어두운 색이 크게 밝아지고 흰색은 그대로 (pow(1, g) = 1)
//  2. 채도: 1 = 원본
//  3. 색 기울이기: 곱하기, (1,1,1) = 원본
half3 StylizeAlbedo(half3 albedo)
{
    half3 a = PositivePow(max(albedo, half3(1e-4, 1e-4, 1e-4)), _AlbedoGamma);
    a = AdjustSaturation(a, _AlbedoSaturation * LookMul(_LookMap).x);
    return saturate(a * _AlbedoTint.rgb);
}

half3 GetShadowColor() { return lerp(_ShadowColor.rgb * _ShadowBrightness, _LookMapShadow.rgb, _LookMapShadow.a * _LookActive); }

#endif
