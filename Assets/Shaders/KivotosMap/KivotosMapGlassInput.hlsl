#ifndef KIVOTOS_MAP_GLASS_INPUT_INCLUDED
#define KIVOTOS_MAP_GLASS_INPUT_INCLUDED

// Kivotos/MapGlass 입력 — 패스 4개가 같은 CBUFFER(SRP Batcher).
// URP 공용 패스가 찾는 _BaseMap_ST · _BaseColor · _Cutoff 는 그대로 둔다(유리에선 _BaseColor = 유리 겉면 색).
// 쉽게 말하면: 유리 한 장의 값 목록 = 겉(반사 · 색) + 속(가짜 방) + 블라인드 + 창살.
// 면 정보(정점 색): R · G = 유리 면 가로 · 세로 ÷ 16 m · B = 면마다 다른 난수 — 변환기(LookDevRealBuildings)가 넣음.
//  정점 색이 없는 메시(흰색)면 면 = 16 m 짜리 하나로 봄.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor;            // 유리 겉면 색(어두울수록 반사가 도드라짐)
half _Cutoff;
half _Metallic;              // 코팅 유리(밀레니엄 파란 유리)는 조금 올림
half _Smoothness;
half4 _GlassTint;            // 유리를 지나 보이는 방 색에 곱(색유리)
float4 _RoomSize;            // xy = 방 너비 · 높이(m) · zw = 방 격자 시작 위치(m)
float _RoomDepth;            // 방 깊이(m)
half4 _WallColor;
half4 _FloorColor;
half4 _CeilColor;
half4 _FurnitureColor;       // 칸막이 · 책상 높이의 가짜 가구 면
half _FurnitureChance;
half _InteriorLight;         // 불 꺼진 방 밝기(창으로 들어온 낮빛)
half4 _LitColor;             // 불 켠 방에 더해지는 빛(HDR)
half _LitChance;             // 불 켠 방 비율
half4 _BlindColor;
half _BlindChance;           // 블라인드 내린 방 비율
float _BlindSlat;            // 블라인드 날 간격(m)
half4 _MullionColor;         // 테두리 · 창살 색
float4 _Pane;                // x · y = 판 한 칸 목표 크기(m, 0 = 나누지 않음) · z = 바깥 테두리 두께(m) · w = 창살 두께(m)
half _MullionMetal;          // 테두리 · 창살 금속성
float4 _Spandrel;            // x = 면 아래 불투명 띠 높이(m) · y = 면 위 불투명 띠 높이(m) — 커튼월 층 사이 판
half4 _SpandrelColor;
half _Dirt;                  // 얼룩(매끈함 흔들림)
half _Broken;                // 깨진 판 비율(파괴된 도시) — 판마다: 빠짐(반사 없음, 방이 그대로) · 금 감(뿌옇게)
half _SandWall;
half _SandTop;
CBUFFER_END

#endif
