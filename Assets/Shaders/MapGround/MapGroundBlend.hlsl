#ifndef MAP_GROUND_BLEND_INCLUDED
#define MAP_GROUND_BLEND_INCLUDED

// 바닥 섞기 — 칸 데이터를 사각형으로 붙이지 않고, "길 경계까지의 거리"로 잘라 그린다.
//
//  _SurfaceMask (조각마다 하나, WorldSurfaceMask.Build가 만든다)
//    R = 걷는 길(Road 칸) 경계까지 부호 있는 거리 · G = 포장(Road + Sidewalk 칸) 경계까지 거리
//    안쪽이 음수. 0.5 = 경계, 값 = 0.5 + d / (2 · _MaskRange)
//  거리 마스크는 텍셀 사이를 선형 보간해도 경계가 곧게 · 둥글게 이어진다 → 칸 계단이 안 보인다.
//  경계에 잡음을 더해 흔들면 자연스러운 길(아비도스 · 게헨나), 0이면 반듯한 길(밀레니엄).
//
//  세 그림(땅 · 테두리 · 길)은 월드 좌표로 깐다 → 조각 경계를 넘어도 끊기지 않는다.

TEXTURE2D(_GroundTex);   SAMPLER(sampler_GroundTex);
TEXTURE2D(_PathTex);     SAMPLER(sampler_PathTex);
TEXTURE2D(_EdgeTex);     SAMPLER(sampler_EdgeTex);
TEXTURE2D(_NoiseTex);    SAMPLER(sampler_NoiseTex);
TEXTURE2D(_SurfaceMask); SAMPLER(sampler_SurfaceMask);

// 경계 하나를 0~1로: 안쪽(d < 0) = 1. 화면 픽셀 크기보다 좁게 흐리지 않는다(계단 방지)
half Inside(float d, float soft)
{
    float aa = max(soft, fwidth(d));
    return 1.0h - smoothstep(-aa, aa, d);
}

// 폭 width인 선: 거리 d가 0 근처
half Line(float d, float width)
{
    float aa = max(fwidth(d), 0.005);
    return 1.0h - smoothstep(width * 0.5, width * 0.5 + aa, abs(d));
}

half3 GroundAlbedo(float2 uv, float3 positionWS)
{
    float2 w = positionWS.xz;
    half4 m = SAMPLE_TEXTURE2D(_SurfaceMask, sampler_SurfaceMask, uv);
    float dPath = (m.r - 0.5) * 2.0 * _MaskRange;
    float dPave = (m.g - 0.5) * 2.0 * _MaskRange;

    half wob = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, w / _NoiseTile).r - 0.5h) * 2.0h * _EdgeNoise;
    half macro = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, w / _MacroTile).g - 0.5h;

    half3 ground = SAMPLE_TEXTURE2D(_GroundTex, sampler_GroundTex, w / _GroundTile).rgb;
    half3 edge = SAMPLE_TEXTURE2D(_EdgeTex, sampler_EdgeTex, w / _EdgeTile).rgb;
    half3 path = SAMPLE_TEXTURE2D(_PathTex, sampler_PathTex, w / _PathTile).rgb;

    // 1. 길 바깥 땅이 길 쪽으로 갈수록 닳아 보이게 (발자국 · 먼지)
    half wear = (1.0h - smoothstep(0.0, max(_WearWidth, 1e-3), dPave + wob)) * _WearStrength;
    ground = lerp(ground, ground * _WearColor.rgb, wear);

    // 2. 땅 → 테두리 → 길 순서로 덮는다
    half3 c = lerp(ground, edge, Inside(dPave + wob * 0.7, _Soft));
    c = lerp(c, path, Inside(dPath + wob, _Soft));

    // 3. 선 (연석 · 색 줄) — 포장 경계에서 안쪽으로 Offset 만큼
    c = lerp(c, _LineColor.rgb, Line(dPave + _LineOffset, _LineWidth) * _LineColor.a);
    c = lerp(c, _Line2Color.rgb, Line(lerp(dPave, dPath, _Line2OnPath) + _Line2Offset, _Line2Width) * _Line2Color.a);

    // 4. 큰 얼룩 — 8유닛마다 반복되는 무늬가 줄지어 보이지 않게
    c *= 1.0h + macro * 2.0h * _MacroStrength;
    return c;
}

#endif
