#ifndef KIVOTOS_BUILDING_SURFACE_INCLUDED
#define KIVOTOS_BUILDING_SURFACE_INCLUDED

// Kivotos/Building 표면 — 두 단계.
//  1) 재질: 색 = 바탕색 × lerp(1, 사진 밝기 / 사진 평균, 명암 세기)  (Blender와 같은 식, 사진은 '결'만 빌림)
//  2) 노후화: 멀리서도 재질이 읽히게 하는 '큰 변화' 네 가지
//     ① 큰 얼룩   — 월드 좌표 노이즈로 2~8m 덩어리 밝기 · 색 흔들림(같은 회벽도 면마다 조금씩 다름)
//     ② 바닥 때   — 땅에서 올라오는 흙 · 물 튄 자국
//     ③ 빗물 자국 — 세로로 긴 노이즈. 처마 밑(마스크 G)일수록 진함
//     ④ 구석 때   — 마스크 R(가까운 AO): 창틀 둘레 · 각목 사이 · 모서리
//  3) 유리(_Glass): 하늘 반사 + 실내 깊이(BuildingGlass.hlsl, 사실풍만)
//  4) 모래(_SandAmount): 아비도스 — 위 면에 쌓이고 벽 아래에서 차오름(세기 · 색은 BuildingLook)
//  5) 폭심(_RuinAmount): 파괴된 도시 — 폭심까지 거리로 바램 · 그을음 · 불탄 자국 · 재(가까움) ↔ 옅은 먼지(멀리)
//  쉽게 말하면: 가까이서는 사진 결이, 멀리서는 얼룩 · 때 덩어리가 '이건 오래된 회벽'이라고 말해 준다.

struct BuildingSurfaceInput
{
    float2 uv;           // UV0 = 월드 m / 타일
    float2 uv2;          // UV2 = 건물 마스크
    float3 positionWS;
    half3 normalWS;      // 정점 노멀
    float groundY;       // 물체 원점 높이(피벗 = 바닥)
    float2 screenUV;     // 화면 UV — 유리가 실제 반사 프로브를 찾을 때(Forward+ 프로브 목록)
};

float BuildingHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

// 3D 값 노이즈(0~1) — 격자 점마다 난수, 사이는 부드럽게 보간
float BuildingNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float x00 = lerp(BuildingHash(i), BuildingHash(i + float3(1, 0, 0)), f.x);
    float x10 = lerp(BuildingHash(i + float3(0, 1, 0)), BuildingHash(i + float3(1, 1, 0)), f.x);
    float x01 = lerp(BuildingHash(i + float3(0, 0, 1)), BuildingHash(i + float3(1, 0, 1)), f.x);
    float x11 = lerp(BuildingHash(i + float3(0, 1, 1)), BuildingHash(i + float3(1, 1, 1)), f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

#if !defined(BUILDING_PAINT)
#include "BuildingGlass.hlsl"
#endif

void InitializeBuildingSurface(BuildingSurfaceInput i, out SurfaceData s)
{
    s = (SurfaceData)0;
    half detailMul = 1.0h;
    half normalMul = 1.0h;
#if defined(BUILDING_PAINT)
    detailMul = _PaintTexDetail;
    normalMul = _PaintNormalScale;
#endif
    // ── 1) 재질 ──
    half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
    half lum = dot(tex, half3(0.2126h, 0.7152h, 0.0722h)) / max(_TexMean, 0.02h);
    s.albedo = _BaseColor.rgb * lerp(1.0h, lum, saturate(_TexDetail * detailMul));
    s.alpha = 1.0h;
#if defined(_ALPHATEST_ON)
    // 덩굴 카드 등: 사진의 알파로 잘라낸다(그림자 · 깊이 패스도 같은 _Cutoff)
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
#endif
    half rough = lerp(_Roughness, SAMPLE_TEXTURE2D(_RoughMap, sampler_RoughMap, i.uv).r, _RoughMapWeight);
    s.smoothness = 1.0h - rough;
    s.metallic = _Metallic;
    s.specular = half3(0, 0, 0);
#if defined(_NORMALMAP)
    s.normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * normalMul);
#else
    s.normalTS = half3(0, 0, 1);
#endif
    if (_Glass > 0.5h) { s.smoothness = 0.96h; s.metallic = 0.0h; }

    // ── 2) 노후화 ──
    half4 mask = half4(1, 1, 1, 1);
    if (_UseMask > 0.5h) mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv2);
    half aoNear = mask.r;
    half aoWide = mask.g;
    float3 p = i.positionWS;
    half w = _Weather;
    float macroSize = max(_BWMacroSize, 0.1);

    // ① 큰 얼룩: 큰 덩어리 + 중간 덩어리 섞기 → 밝기, 별도 노이즈 → 색(따뜻 ↔ 차가움)
    half macro = (half)(BuildingNoise(p / macroSize) * 0.65 + BuildingNoise(p / (macroSize * 0.35) + 19.7) * 0.35) - 0.5h;
    half hue = (half)BuildingNoise(p / (macroSize * 1.7) + 41.3) - 0.5h;
    s.albedo *= 1.0h + macro * 2.0h * _BWMacroStrength * w;
    s.albedo *= 1.0h + hue * _BWMacroHue * w * half3(1.0h, 0.25h, -0.8h);

    // ② 바닥 때(벽에만)
    half vertical = 1.0h - abs(i.normalWS.y);
    half h01 = saturate((half)((p.y - i.groundY) / max(_BWGrimeHeight, 0.01)));
    half ground = (1.0h - h01) * (1.0h - h01);

    // ③ 빗물 자국: 벽을 따라가는 좌표(x 또는 z)는 촘촘히, 높이는 길게 늘인 노이즈
    float streakSize = max(_BWStreakSize, 0.05);
    float col = (abs(i.normalWS.x) > abs(i.normalWS.z) ? p.z : p.x) / streakSize;
    half sn = (half)(BuildingNoise(float3(col, p.y / (streakSize * 12.0), 3.1)) * 0.7 + BuildingNoise(float3(col * 2.3, p.y / (streakSize * 5.0), 7.7)) * 0.3);
    half streak = smoothstep(0.5h, 0.85h, sn) * vertical;
    half shelter = 1.0h - aoWide;                 // 0 = 비 맞는 곳, 1 = 처마 밑 · 안쪽

    // ④ 구석 때 + 처마 밑 때를 합쳐 '때 양' 하나로
    half dirt = ground * _BWGrimeStrength
              + streak * _BWStreakStrength * (0.4h + 0.6h * shelter)
              + (1.0h - aoNear) * _BWCavityDirt
              + shelter * _BWShelterDirt * vertical;
    dirt = saturate(dirt) * w;
    s.albedo = lerp(s.albedo, s.albedo * _BWGrimeColor.rgb, dirt);
    s.smoothness *= 1.0h - dirt * 0.5h;           // 때 = 거칠어짐
    s.occlusion = lerp(1.0h, aoNear * lerp(1.0h, aoWide, 0.5h), saturate(_BWAOStrength * _AOStrength));
#if !defined(BUILDING_PAINT)
    // ── 3) 유리(사실풍만): 하늘 반사 + 실내 — BuildingGlass.hlsl ──
    if (_Glass > 0.5h) ApplyBuildingGlass(s, i.positionWS, i.normalWS, aoWide, i.screenUV);
#endif
    // ── 4) 모래(아비도스): 위를 향한 면에 쌓임 + 벽 아래에서 물결 모양으로 차오름 + 오목한 구석에 고임 ──
    if (_SandAmount > 0.001h)
    {
        half up = i.normalWS.y;
        float sandNoise = max(_BWSandNoise, 0.1);
        half n1 = (half)BuildingNoise(p / sandNoise + 71.3);
        half n2 = (half)BuildingNoise(p / (sandNoise * 0.3) + 13.7);
        half patch = n1 * 0.7h + n2 * 0.3h;
        half top = smoothstep(0.35h, 0.8h, up) * smoothstep(0.35h, 0.6h, patch + _BWSandCover - 0.5h);
        half driftH = (half)_BWSandHeight * (0.35h + 1.3h * n1);                  // 높이가 들쭉날쭉한 모래 선
        half drift = 1.0h - smoothstep(driftH * 0.6h, driftH, (half)(p.y - i.groundY));
        half corner = (1.0h - aoNear) * smoothstep(0.0h, 0.5h, up) * 0.8h;       // 구석 · 홈에 고인 모래
        half sand = saturate(max(max(top, drift), corner)) * _SandAmount;
        half3 sandCol = _BWSandColor.rgb * (0.88h + 0.24h * n2);
        s.albedo = lerp(s.albedo, sandCol, sand);
        s.metallic = lerp(s.metallic, 0.0h, sand);
        s.smoothness = lerp(s.smoothness, 0.12h, sand);
        s.normalTS = normalize(lerp(s.normalTS, half3(0, 0, 1), sand));
        s.occlusion = lerp(s.occlusion, 1.0h, sand * 0.5h);
        s.emission *= 1.0h - sand;                                                  // 유리를 덮으면 반사 · 실내도 가림
    }
    // ── 5) 폭심(파괴된 도시): near = 1 폭심 ~ 0 반지름 끝. 가까울수록 '불 + 재', 멀수록 '먼지만 옅게' ──
    //  균열 · 박락 · 철근은 텍스처(위치와 무관), 여기서는 폭심 거리로 달라지는 것만 칠한다.
    //  ① 바램: 폭심 쪽일수록 색이 빠지고 밝아짐(열 · 먼지)
    //  ② 그을음 세 가지(모두 near로 커짐): 폭심을 '바라보는' 면(폭풍 열) · 불탄 얼룩(면 방향 무관) · 땅에서 타오른 불길 자국(벽 아래)
    //  ③ 덮임: 위 면 · 구석에 쌓인 재(가까움, 넓고 진하게) ↔ 먼지(멀리, 좁고 옅게) + 전체에 얇은 먼지 막
    if (_RuinAmount > 0.001h)
    {
        float3 toBlast = _BWBlastPos.xyz - p;
        half near = 1.0h - saturate((half)(length(toBlast.xz) / max(_BWBlastPos.w, 1.0)));
        float ruinNoise = max(_BWRuinNoise, 0.1);
        half n1 = (half)BuildingNoise(p / ruinNoise + 5.3);
        half n2 = (half)BuildingNoise(p / (ruinNoise * 0.27) + 27.1);
        half n3 = (half)BuildingNoise(p / (ruinNoise * 2.5) + 63.7);
        half amt = _RuinAmount;
        half up = i.normalWS.y;

        half grey = dot(s.albedo, half3(0.2126h, 0.7152h, 0.0722h));
        s.albedo = lerp(s.albedo, grey.xxx * 1.1h, saturate(near * _BWBleach) * amt);

        half facing = saturate(dot(i.normalWS, (half3)normalize(toBlast)));
        half sootFace = facing * near * near * _BWSootStrength * (0.55h + 0.9h * n1);
        half charPatch = smoothstep(0.62h - 0.3h * near, 0.78h - 0.25h * near, n3 * 0.75h + n2 * 0.25h);   // 가까울수록 넓게
        half burnH = (half)_BWBurnHeight * near * (0.4h + 1.2h * n1);
        half rise = (1.0h - smoothstep(burnH * 0.3h, burnH + 0.01h, (half)(p.y - i.groundY))) * (1.0h - abs(up));
        half soot = saturate(sootFace + (charPatch + rise) * near * _BWBurn) * amt;
        s.albedo = lerp(s.albedo, s.albedo * _BWSootColor.rgb, soot);
        s.smoothness *= 1.0h - soot * 0.5h;
        s.emission *= 1.0h - soot * 0.85h;

        half patch = n1 * 0.7h + n2 * 0.3h;
        half coverAmt = lerp(_BWFarCover, 1.0h, near) * _BWTopCover;                  // 먼 쪽 = 좁게
        half top = smoothstep(0.35h, 0.8h, up) * smoothstep(0.35h, 0.6h, patch + coverAmt - 0.5h);
        half corner = (1.0h - aoNear) * smoothstep(0.0h, 0.5h, up) * 0.7h * coverAmt;
        half cover = saturate(max(top, corner)) * lerp(0.45h, 1.0h, near) * amt;      // 먼 쪽 = 옅게
        half3 coverCol = lerp(_BWDustColor.rgb, _BWAshColor.rgb, smoothstep(0.2h, 0.7h, near)) * (0.85h + 0.3h * n2);
        s.albedo = lerp(s.albedo, coverCol, cover);
        s.metallic = lerp(s.metallic, 0.0h, cover);
        s.smoothness = lerp(s.smoothness, 0.08h, cover);
        s.normalTS = normalize(lerp(s.normalTS, half3(0, 0, 1), cover * 0.7h));
        s.emission *= 1.0h - cover;

        half veil = saturate(_BWVeil * lerp(0.35h, 1.0h, near) * (0.7h + 0.6h * n2)) * amt;
        s.albedo = lerp(s.albedo, coverCol, veil);
        s.smoothness *= 1.0h - veil * 0.6h;
        s.emission *= 1.0h - veil * 0.5h;
    }
}

#endif
