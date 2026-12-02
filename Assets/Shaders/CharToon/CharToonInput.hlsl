#ifndef CHAR_TOON_INPUT_INCLUDED
#define CHAR_TOON_INPUT_INCLUDED

// CharToon 입력 — 모든 패스(Forward · Outline · ShadowCaster · DepthOnly · DepthNormals)가 같은 CBUFFER를 써야 SRP Batcher가 묶는다.
// URP 패스 파일(ShadowCasterPass 등)이 _BaseMap · _BaseColor · _Cutoff 이름을 쓰므로 그대로 둔다.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

// 블루 아카이브 마스크: G = 그림자 경향 (0.5 = 중립, 높으면 잘 밝아지고 낮으면 잘 어두워짐)
TEXTURE2D(_MaskMap);    SAMPLER(sampler_MaskMap);
// 입 모양 아틀라스 (8×8). MouthController가 _MouthOffset으로 칸을 고른다
TEXTURE2D(_MouthTex);   SAMPLER(sampler_MouthTex);

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;
half _Cutoff;

// 명암 (셀)
half _CelMidPoint;
half _CelSoftness;
half _MaskShadowStrength;
half _ReceiveShadowAmount;
half _ReceiveShadowPosOffset;

// 그림자 색
half4 _ShadowTint;
half _ShadowSaturation;
half _LookTintBlend;    // 공용 그림자 색(_LookShadowTint)을 얼마나 따를지. 1 = 공용, 0 = 이 재질 색 (머리는 0)

// 빛
half _MainLightMax;
half _AmbientStrength;
half _AdditionalLightStrength;
half _AdditionalLightMax;

// 깊이 림라이트
half4 _RimColor;
half _RimStrength;
half _RimWidth;
half _RimDepthThreshold;
half _RimLightDirMask;

// 외곽선
half4 _OutlineColor;
half _OutlineSaturation;
half _OutlineWidth;
half _OutlineUseVertexAlpha;
half _OutlineZOffset;
half _InnerLineWeight;  // 화면 공간 안쪽 선(CharLineFeature) 가중치. 얼굴 · 눈처럼 선이 생기면 안 되는 재질은 0

// 입 텍스처
half _UseMouthTex;
float4 _MouthTile;
float4 _MouthOffset;
float4 _MouthRegion;

// 머리 하이라이트 · 피부 그림자 · 명암 경계 띠
half4 _HairSpecColor;
half _HairSpecStrength;
half _HairSpecThreshold;
half _HairSpecSoftness;
half4 _SkinShadowTint;
half _SkinShadowAmount;
half4 _BorderColor;
half _BorderWidth;
half _BorderStrength;
CBUFFER_END

// 머리 스펙 텍스처 (블루 아카이브 *_Hair_Spec.png): A = 머리카락 결 마스크. RGB는 쓰지 않는다
TEXTURE2D(_HairSpecMap);    SAMPLER(sampler_HairSpecMap);

// 씬 전체 룩 조절 — LookSettings 컴포넌트가 넣는다 (맵 MapSoft와 같은 값).
//  _LookShadowTint: 공용 그림자 색, a = 섞는 비율 (컴포넌트가 없으면 0이라 재질 값)
//  나머지는 배율. 컴포넌트가 없으면 _LookActive = 0 → LookMul()이 1을 돌려줘 재질 값 그대로
half4 _LookShadowTint;
half _LookActive;
half4 _LookChar;        // x 채도 · y 그림자 채도 · z 머리 하이라이트 · w 림
half4 _LookCharLine;    // x 외곽선 굵기 · y 외곽선 밝기 · z 클로즈업 기준 거리(m) · w 클로즈업 최대 배율 (z · w는 배율 아닌 값, 컴포넌트가 없으면 1 · 1 → 효과 없음)
half4 _LookShadow;      // x 그림자 밝기
half4 _LookCharSkin;    // x 피부 노란기 빼기(0 = 그대로, 1 = 원작 캡처 피부색에 맞춘 값). 배율 아닌 값 — 컴포넌트가 없으면 0

half4 LookMul(half4 v) { return lerp(half4(1, 1, 1, 1), v, _LookActive); }

// 외곽선 부풀리기 — 클립 공간 위치를 노멀의 화면 방향으로 픽셀 단위만큼 민다.
//  외곽선 패스와 MotionVectors 패스가 같이 쓴다: 모션 벡터도 외곽선과 똑같이 부풀려야
//  몸 밖으로 튀어나온 선 부분까지 "이 캐릭터의 움직임"을 갖고, TAA가 선을 깜빡이지 않게 이어 붙인다.
//  normalDirCS: 노멀을 그 클립 공간의 VP 행렬로 투영한 xy
//  NDC 1픽셀 = 2 / 화면 크기, 클립 공간에서는 w를 곱해야 원근 나눗셈 뒤 같은 값이 된다
//  굵기는 "1080p 기준 픽셀" — 화면 높이 / 1080을 곱해 해상도가 바뀌어도 화면 대비 같은 굵기
//  클로즈업 보정: 카메라가 기준 거리(z)보다 가까우면 "기준 거리 / 깊이"만큼 굵게, 최대 w배(LookSettings 기본 1 = 끔).
//  positionCS.w = 원근 카메라의 뷰 깊이. 직교 카메라는 깊이가 의미 없으므로 보정하지 않는다
float4 CharOutlinePush(float4 positionCS, float2 normalDirCS, half vertexAlpha)
{
    half4 lineLook = LookMul(_LookCharLine);
    half closeUp = (unity_OrthoParams.w > 0.5) ? 1.0h : clamp(lineLook.z / max(positionCS.w, 0.01), 1.0, lineLook.w);
    half width = _OutlineWidth * lerp(1.0h, vertexAlpha, _OutlineUseVertexAlpha) * lineLook.x   // LookSettings 굵기 배율
               * (_ScreenParams.y / 1080.0) * closeUp;
    if (dot(normalDirCS, normalDirCS) > 1e-8)
        positionCS.xy += normalize(normalDirCS) * width * 2.0 / _ScreenParams.xy * positionCS.w;
    return positionCS;
}

// 채도 조절: 밝기(휘도)는 그대로 두고 회색과의 거리만 늘리거나 줄인다. 1 = 원본
half3 AdjustSaturation(half3 color, half saturation)
{
    half l = dot(color, half3(0.2126, 0.7152, 0.0722));
    return lerp(half3(l, l, l), color, saturation);
}

half3 GetShadowTint() { return lerp(_ShadowTint.rgb, _LookShadowTint.rgb, _LookShadowTint.a * _LookTintBlend); }

// 재질 색 + 입 텍스처 합성 (기존 SimpleURPToonLitOutlineExample과 같은 규칙)
half4 SampleCharAlbedo(float2 uv)
{
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
    if (_UseMouthTex > 0.5h &&
        uv.x >= _MouthRegion.x && uv.x <= _MouthRegion.z &&
        uv.y >= _MouthRegion.y && uv.y <= _MouthRegion.w)
    {
        float2 localUV = (uv - _MouthRegion.xy) / (_MouthRegion.zw - _MouthRegion.xy);
        float2 mouthUV = (localUV + _MouthOffset.xy) / _MouthTile.xy;
        half4 mouth = SAMPLE_TEXTURE2D(_MouthTex, sampler_MouthTex, mouthUV);
        c.rgb = lerp(c.rgb, mouth.rgb, mouth.a);
    }
    // 씬 전체 캐릭터 채도 (LookSettings) — 1이면 원본
    c.rgb = saturate(AdjustSaturation(c.rgb, LookMul(_LookChar).x));
    return c;
}

#endif
