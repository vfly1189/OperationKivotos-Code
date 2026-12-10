#ifndef KIVOTOS_MAP_INPUT_INCLUDED
#define KIVOTOS_MAP_INPUT_INCLUDED

// Kivotos/Map 입력 — 모든 패스(Forward · ShadowCaster · DepthOnly · DepthNormals)가 같은 CBUFFER 를 써야 SRP Batcher 가 묶는다.
// URP 공용 패스 파일(ShadowCasterPass · DepthOnlyPass · DepthNormalsPass)이 _BaseMap · _BaseColor · _Cutoff 이름을 쓰므로 그대로 둔다.
// 쉽게 말하면: 재질 값 목록. 모든 패스가 같은 목록을 봐야 GPU 가 같은 셰이더 재질을 한 번에 묶어 그린다.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;            // 색 보정 곱(도구 LookDevRealismTest.CalibrationTint 가 사진 평균 → 재질 종류 목표색으로 계산)
half _AlbedoContrast;        // 사진 무늬 세기(1 = 그대로 · 0 = 평균색 한 색) — 깨끗한 지역(밀레니엄)은 얼룩을 줄임
half _Cutoff;
float _TileSize;             // 사진 재질 한 장의 실제 크기(m). 메시 UV0 = 실제 m 이므로 UV0 / _TileSize = 재질 UV
half _BumpScale;
half _Metallic;              // 마스크 R × 이 값
half _Smoothness;            // 마스크 A × 이 값
half _OcclusionStrength;     // 마스크 G(AO)를 얼마나 쓸지
float _DetailTileSize;       // 디테일 노멀 한 장의 실제 크기(m)
half _DetailNormalScale;
float _BlotchSize;           // 월드 얼룩 한 덩어리 크기(m)
half _BlotchStrength;        // 얼룩 밝기 흔들림 ±
half4 _GrimeColor;           // 때 색(알베도에 곱함)
float _GrimeHeight;          // 바닥에서 이 높이(m)까지 때가 옅어짐
half _GrimeStrength;
half _GrimeVertexStrength;   // 정점 색 R 로 칠한 곳(처마 밑 · 모서리) 때 세기
half _GrimeSmoothness;       // 때 묻은 곳 매끈함 배율(때 = 거칠어짐)
half4 _EmissionColor;
half _SandWall;              // 모래 덮임 받기 — 벽(바닥에서 올라오는 모래) · 0 = 안 받음(바닥 판)
half _SandTop;               // 모래 덮임 받기 — 위를 보는 면
float _PaintHeight;          // 그린 듯한 색 변화(_PAINT): 바닥 → 이 높이까지 아래색 → 위색 그라데이션
half4 _PaintBottom;
half4 _PaintTop;
float _PaintWashSize;        // 따뜻함 · 차가움이 번지는 덩어리 크기
half _PaintWashStrength;
half _PaintSky;              // 위를 보는 면(지붕 · 창턱)에 하늘빛 더하기
half _PaintUnderside;        // 아래를 보는 면(처마 밑 · 발코니 밑) 어둡게
half _PaintStreak;           // 세로 줄무늬(물감 붓 자국 · 빗물 자국) 세기 — 가로로 긴 처마 · 몰딩도 길이 따라 색이 흔들리게
float _PaintStreakSize;      // 줄 하나 폭
half4 _PaintShadowTint;      // 그림자 쪽 색조(밝기는 그대로 두고 색만 — 캐릭터 CharToon 그림자 색과 같은 값)
half _PaintShadowSaturation;
half _PaintShadowAmount;
half _PaintFollowLook;       // 공용 그림자 색(_LookShadowTint)을 얼마나 따를지
CBUFFER_END

TEXTURE2D(_MaskMap);            SAMPLER(sampler_MaskMap);            // R 금속 · G AO · B 디테일 마스크 · A 매끈함
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);
// _BaseMap · _BumpMap · _EmissionMap 선언은 URP SurfaceInput.hlsl 에 있음

#endif
