// MapGround 재질 값 — MapSoftInput.hlsl의 UnityPerMaterial CBUFFER 안으로 들어간다 (MAP_GROUND일 때만)
float _GroundTile;      // 땅 그림 한 장이 덮는 유닛
float _PathTile;        // 길
float _EdgeTile;        // 길 테두리
float _NoiseTile;       // 경계 흔들기 잡음 한 장의 유닛
float _MacroTile;       // 큰 얼룩 한 장의 유닛
float _MaskRange;       // 마스크가 담는 거리 범위 (±유닛). WorldSurfaceMask.Range와 같아야 한다
float _EdgeNoise;       // 경계를 흔드는 폭 (유닛). 0 = 반듯한 경계
float _Soft;            // 경계를 흐리는 폭 (유닛)
float _WearWidth;       // 길 바깥 땅이 닳아 보이는 폭 (유닛)
half  _WearStrength;
half4 _WearColor;
half  _MacroStrength;   // 큰 얼룩 세기 (반복 무늬 숨기기)
half4 _LineColor;       // 선 1 — 포장 경계에서 _LineOffset 안쪽 (연석 등). a = 세기
float _LineWidth;
float _LineOffset;
half4 _Line2Color;      // 선 2
float _Line2Width;
float _Line2Offset;
float _Line2OnPath;    // 1 = 선 2를 차도 경계에 (밀레니엄: 차도 옆 시안 선)
