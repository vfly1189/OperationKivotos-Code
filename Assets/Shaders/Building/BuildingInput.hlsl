#ifndef KIVOTOS_BUILDING_INPUT_INCLUDED
#define KIVOTOS_BUILDING_INPUT_INCLUDED

// Kivotos/Building(사실풍) · Kivotos/BuildingPaint(그림풍, 보관) 공용 입력.
//  재질 값(CBUFFER) = Blender hlib.py MATS 표 그대로 + 건물 마스크(UV2). 모든 패스가 같은 CBUFFER → SRP Batcher.
//  그림풍 셰이더는 BUILDING_PAINT를 정의하고 들어와 자기 값(_Paint*)을 CBUFFER 끝에 더한다.
//  노후화 세기(_BW*)는 전역 값 — BuildingLook이 장면 하나에 한 번 넣는다(재질 40개를 일일이 만지지 않게).
// 쉽게 말하면: 재질 값 = '이 벽이 무엇인지', 전역 노후화 값 = '이 동네가 얼마나 낡았는지'.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;        // 바탕색(Blender tint)
half _TexMean;           // 사진 평균 밝기 — 사진 밝기 / 평균 ≈ 1 → 바탕색이 평균색이 됨
half _TexDetail;         // 사진 명암을 얼마나 살릴지(Blender var). 0 = 단색
half _BumpScale;
half _Roughness;         // 거칠기(거칠기 맵이 없을 때)
half _RoughMapWeight;    // 1 = 거칠기 맵 사용
half _Metallic;
half _Glass;             // 1 = 유리
half _UseMask;           // 1 = 건물 마스크(UV2) 있음
half _Weather;           // 노후화를 받는 정도(회벽 1 · 창틀 0.7 · 유리 · 금속은 낮게)
half _AOStrength;        // 마스크 AO를 환경광에 얼마나 쓸지
half _Cutoff;
half _GlassF0;           // 유리: 정면 반사율(실제 0.04, 밀레니엄 0.3쯤)
half _GlassReflect;      // 유리: 하늘 반사 밝기
half _GlassSheen;        // 유리: 애니식 광택(빛줄기 · 해 쪽 번짐) 세기 — 밀레니엄 · 샬레 1, 나머지 0
half _GlassReflTint;     // 유리: 비친 하늘을 유리 색으로 물들이는 정도(기본 0.35, 밀레니엄 · 샬레 0.75 = 더 푸르게)
half _Interior;          // 유리: 1 = 실내(인테리어 매핑) 보임
float4 _RoomSize;        // 유리: 방 가로 · 층 높이 · 깊이 · 유리판 폭(게임 m)
half4 _InteriorTint;     // 유리: 실내 조명 색
half _InteriorLight;     // 유리: 실내 밝기
half _PaneWarp;          // 유리: 판마다 기울기(반사 얼룩)
half _SandAmount;        // 모래를 받는 정도(아비도스 건물 1 · 나머지 0)
half _RuinAmount;        // 폭심 층을 받는 정도(파괴된 도시 건물 1 · 나머지 0)
half _WorldUV;           // 월드 좌표 UV(12-09): 0 = 메시 UV0 · >0 = 면 방향별 월드 평면 투영 × 이 값(1 / 타일, 유닛) — UV 없는 블록아웃 바닥 · 나무용
half _GlassProbe;        // 유리: 가짜 하늘 대신 실제 반사 프로브(주변 건물 · 구름)를 비추는 정도(12-09, 0 = 예전 그대로)
half _Stylize;           // 애니 PBR(12-09): 0 = 사실 PBR 그대로 · 1 = 명암 · 그림자를 계단으로(BuildingLighting.hlsl)
half _StyleEdge;         // 명암 경계(N·L, −1~1)
half _StyleSoft;         // 명암 경계 폭
half _StyleShadowSharp;  // 그림자 경계 폭(0.5 = 원래 부드러움, 0.02 = 칼같이)
half4 _StyleShadowColor; // 그림자 쪽에 더하는 색(rgb) · 세기(a) — 회색 대신 보라 · 하늘빛 그림자
half4 _StyleRimColor;    // 테두리 빛 색(rgb) · 세기(a)
half _StyleSpecToon;     // 반사점을 경계 있는 덩어리로(0 = PBR 그대로)
half _StyleSaturation;   // 바탕색 채도 배율(1 = 그대로)
#ifdef BUILDING_PAINT
half _PaintTexDetail;    // 사진 명암 배율(그림풍은 은은하게)
half _PaintNormalScale;
half4 _PaintShadowColor; // 그림자 쪽 곱색(보라빛)
half _PaintShadeEdge;    // 명암 경계(감싼 N·L)
half _PaintShadeSoft;
half _PaintLightBoost;
half _PaintAmbient;
half4 _PaintSkyColor;    // 위 면 하늘빛
half _PaintSkyAmount;
half _PaintUnderside;    // 처마 밑 어둡게
float _PaintGradHeight;
half4 _PaintGradBottom;
half4 _PaintGradTop;
half4 _PaintRimColor;
half _PaintRim;
half4 _PaintGlassTop;
half4 _PaintGlassBottom;
half _PaintMidTone;      // 명암 가운데 톤(0 = 두 톤, 1 = 세 톤) — 원신풍
half _PaintSaturation;   // 바탕색 채도 배율(1 = 그대로)
half _PaintSpec;         // 만화식 하이라이트 세기(경계가 딱 끊기는 반사점) — 붕괴3rd풍
half _PaintSpecSize;     // 하이라이트 크기(0 작게 ~ 1 크게)
half4 _PaintSpecColor;
half _PaintGlassStripe;  // 유리 사선 빛줄기 세기
float _PaintGlassStripeSize; // 빛줄기 간격(유닛)
half _PaintGlassFloor;   // 유리 층마다 어두운 줄(실내 바닥이 비치는 느낌)
#endif
CBUFFER_END

TEXTURE2D(_RoughMap); SAMPLER(sampler_RoughMap);
TEXTURE2D(_MaskMap);  SAMPLER(sampler_MaskMap);     // UV2: R = 가까운 AO(0.5m), G = 넓은 AO(4m, 비 안 맞는 곳)
// _BaseMap · _BumpMap 선언은 URP SurfaceInput.hlsl

// ── 노후화 전역 값(BuildingLook이 넣음). 컴포넌트가 없으면 0 → 노후화 없음 ──
float _BWMacroSize;      // 큰 얼룩 덩어리 크기(m)
half _BWMacroStrength;   // 큰 얼룩 밝기 흔들림
half _BWMacroHue;        // 큰 얼룩 색 흔들림(따뜻함 ↔ 차가움)
half4 _BWGrimeColor;     // 때 색(곱)
float _BWGrimeHeight;    // 바닥 때가 올라오는 높이(m)
half _BWGrimeStrength;
half _BWStreakStrength;  // 빗물 자국 세기
float _BWStreakSize;     // 빗물 줄 폭(m)
half _BWCavityDirt;      // 구석(가까운 AO) 때
half _BWShelterDirt;     // 처마 밑(넓은 AO) 때
half _BWAOStrength;      // 마스크 AO 전체 배율

// ── 모래 전역 값(BuildingLook이 넣음). 재질 _SandAmount가 0이면 영향 없음 ──
half4 _BWSandColor;      // 모래 색
half _BWSandCover;       // 위를 향한 면(창턱 · 띠 · 지붕)에 쌓이는 정도(0~1)
float _BWSandHeight;     // 벽 아래에서 차오르는 모래 높이(m)
float _BWSandNoise;      // 모래 얼룩 덩어리 크기(m)

// ── 폭심 전역 값(BuildingLook이 넣음). 재질 _RuinAmount가 0이면 영향 없음 ──
//  폭심에서 가까울수록 = 바램 · 그을음 · 불탄 자국 · 재, 멀수록 = 옅은 먼지만. 거리 기준은 수평 거리.
float4 _BWBlastPos;      // xyz = 폭심 월드 위치, w = 영향 반지름(m) — 반지름 밖은 '가장 먼 쪽'(먼지만)
half4 _BWAshColor;       // 폭심 쪽 재 색(위 면 · 구석 · 먼지 막)
half4 _BWDustColor;      // 먼 쪽 먼지 색
half4 _BWSootColor;      // 그을음 색(곱)
half _BWBleach;          // 폭심 쪽 색 바램(0~1)
half _BWSootStrength;    // 폭심을 향한 면 그을음 세기
half _BWBurn;            // 불탄 얼룩 · 벽 아래 불길 자국 세기
float _BWBurnHeight;     // 폭심 바로 옆에서 불길 자국이 올라가는 높이(m) — 멀수록 낮아짐
half _BWTopCover;        // 위 면 덮임(재 · 먼지) 정도
half _BWFarCover;        // 먼 쪽 덮임 비율(0~1, 폭심 쪽 = 1)
half _BWVeil;            // 전체에 얇게 앉은 먼지 막
float _BWRuinNoise;      // 얼룩 덩어리 크기(m)

#endif
