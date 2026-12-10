#ifndef KIVOTOS_MAP_COMMON_INCLUDED
#define KIVOTOS_MAP_COMMON_INCLUDED

// Kivotos 맵 셰이더 공용 — 표면 함수가 받는 입력 묶음.
// Kivotos/Map(사진 재질)과 Kivotos/MapGlass(유리)가 같은 ForwardPass 를 쓰고, 표면 만들기 함수만 다르다.
// 쉽게 말하면: 촬영장(빛 계산)은 하나, 소품 담당(표면 함수)만 셰이더마다 바뀜.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct KivotosSurfaceInput
{
    float2 uvMeters;      // 메시 UV0 = 실제 m
    float3 positionWS;
    half3 normalWS;       // 정점 노멀(월드)
    half4 tangentWS;      // xyz 탄젠트 · w 부호
    half4 color;          // 정점 색
    float groundY;        // 물체 원점 높이(피벗 = 바닥)
};


// 지역 색 — LookSettings 가 넣는 전역값(MapSoft 와 같은 이름). 맵 재질만 읽으므로 캐릭터 색은 안 바뀐다.
//  _LookActive = 0(컴포넌트 없음)이면 LookMul()이 1 → 재질 값 그대로
half _LookActive;
half4 _LookMap;   // x 채도
half4 _LookShadowTint;   // 공용 그림자 색(캐릭터 CharToon 과 같은 값), a = 섞는 비율 — 그린 듯한 색 변화(_PAINT)가 따름

half4 KivotosLookMul(half4 v) { return lerp(half4(1, 1, 1, 1), v, _LookActive); }

half3 KivotosSaturation(half3 color, half saturation)
{
    half l = dot(color, half3(0.2126, 0.7152, 0.0722));
    return lerp(half3(l, l, l), color, saturation);
}

// ── 값 노이즈(3D) — 월드 얼룩 · 때 흔들림용. 텍스처 없이 좌표로 계산 ──
float KivotosHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float KivotosValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);   // 부드러운 보간(격자 경계가 안 보이게)
    float n000 = KivotosHash31(i);
    float n100 = KivotosHash31(i + float3(1, 0, 0));
    float n010 = KivotosHash31(i + float3(0, 1, 0));
    float n110 = KivotosHash31(i + float3(1, 1, 0));
    float n001 = KivotosHash31(i + float3(0, 0, 1));
    float n101 = KivotosHash31(i + float3(1, 0, 1));
    float n011 = KivotosHash31(i + float3(0, 1, 1));
    float n111 = KivotosHash31(i + float3(1, 1, 1));
    float x00 = lerp(n000, n100, f.x);
    float x10 = lerp(n010, n110, f.x);
    float x01 = lerp(n001, n101, f.x);
    float x11 = lerp(n011, n111, f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

// 두 옥타브(큰 덩어리 65 % + 그 2.7 배 작은 덩어리 35 %) → 0 ~ 1
float KivotosBlotch(float3 positionWS, float size)
{
    float3 p = positionWS / max(size, 0.01);
    return KivotosValueNoise(p) * 0.65 + KivotosValueNoise(p * 2.7 + 17.0) * 0.35;
}

// ── 모래 덮임(아비도스) — KivotosSandArea 컴포넌트가 넣는 전역값. 꺼져 있으면(_KivotosSandOn = 0) 아무 일 없음 ──
//  벽 모래 = 물체 바닥(groundY)에서 '모래 높이 ± 흔들림'까지 아래쪽이 모래에 묻힌 것처럼
//  윗면 모래 = 위를 보는 면(창턱 · 처마 · 지붕 · 길)에 얼룩지게 쌓인 모래. 문턱이 낮을수록 넓게 덮임
//  재질마다 _SandWall · _SandTop 으로 받을지 정함(바닥 판은 벽 모래 0 — 원점이 바닥이 아니라서)
//  쉽게 말하면: 모래 언덕 메시가 벽에 닿는 선을 부드럽게 이어 주고, 턱마다 모래가 내려앉은 느낌을 칠한다
half _KivotosSandOn;
float4 _KivotosSand;          // x = 벽 모래 높이 · y = 흔들림 · z = 윗면 덮임 문턱(0~1) · w = 얼룩 크기 (x · y · w 는 월드 단위)
float4 _KivotosSandTex;       // x = 모래 사진 한 장 크기(월드 단위) · y = 노멀 세기
half4 _KivotosSandColor;      // 모래 사진에 곱하는 색
float4 _KivotosSandBounds;    // 모래 지역 범위(월드 xz 최소 · 최대) — 같은 장면의 다른 지역엔 안 덮이게
TEXTURE2D(_KivotosSandMap);     SAMPLER(sampler_KivotosSandMap);
TEXTURE2D(_KivotosSandNormal);  SAMPLER(sampler_KivotosSandNormal);

half KivotosSandAmount(float3 positionWS, float groundY, half3 normalWS, half wallWeight, half topWeight)
{
    if (_KivotosSandOn < 0.5
        || any(positionWS.xz < _KivotosSandBounds.xy) || any(positionWS.xz > _KivotosSandBounds.zw))
    {
        return 0.0h;
    }

    float size = max(_KivotosSand.w, 0.01);
    float n = KivotosBlotch(positionWS, size);
    float height = positionWS.y - groundY;
    // 벽: 높이가 흔들리는 선 아래로 15 cm 남짓 부드럽게 넘어감
    float sandLine = _KivotosSand.x + (n - 0.5) * 2.0 * _KivotosSand.y;
    half wall = saturate((sandLine - height) / max(_KivotosSand.y * 0.35, 0.02)) * wallWeight;
    // 윗면: 위를 볼수록 + 얼룩이 문턱을 넘는 곳만
    half up = saturate((normalWS.y - 0.55) / 0.35);
    half fine = KivotosBlotch(positionWS * 3.1 + 7.0, size);
    half top = up * smoothstep(_KivotosSand.z, _KivotosSand.z + 0.18, n * 0.7 + fine * 0.3) * topWeight;
    return saturate(max(wall, top));
}

// 모래 사진 — 위를 보는 면은 xz(위에서 내려다본 결), 세운 면은 그 면 방향 투영(xy · zy) → 벽에서 결이 세로로 늘어나지 않음
float2 KivotosSandUV(float3 positionWS, half3 normalWS, out half topWeight)
{
    topWeight = saturate((abs(normalWS.y) - 0.35) / 0.3);
    float2 side = abs(normalWS.x) > abs(normalWS.z) ? positionWS.zy : positionWS.xy;
    return topWeight > 0.5 ? positionWS.xz : side;
}

half3 KivotosSandAlbedo(float3 positionWS, half3 normalWS)
{
    half topWeight;
    float2 uv = KivotosSandUV(positionWS, normalWS, topWeight) / max(_KivotosSandTex.x, 0.01);
    return SAMPLE_TEXTURE2D(_KivotosSandMap, sampler_KivotosSandMap, uv).rgb * _KivotosSandColor.rgb;
}

half3 KivotosSandNormalTS(float3 positionWS, half3 normalWS)
{
    half topWeight;
    float2 uv = KivotosSandUV(positionWS, normalWS, topWeight) / max(_KivotosSandTex.x, 0.01);
    return UnpackNormalScale(SAMPLE_TEXTURE2D(_KivotosSandNormal, sampler_KivotosSandNormal, uv), _KivotosSandTex.y);
}

#endif
