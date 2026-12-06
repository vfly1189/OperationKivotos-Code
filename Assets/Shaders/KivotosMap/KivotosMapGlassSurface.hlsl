#ifndef KIVOTOS_MAP_GLASS_SURFACE_INCLUDED
#define KIVOTOS_MAP_GLASS_SURFACE_INCLUDED

// Kivotos/MapGlass 표면 — 유리 = 겉(URP PBR 반사) + 속(가짜 방, emission 으로 더함).
// 가짜 방 = 인테리어 매핑: 유리 뒤에 상자 모양 방이 있다고 치고, 눈에서 나온 시선이 방의 어느 벽 · 바닥 · 천장에 처음 닿는지 계산.
// 쉽게 말하면: 건물 안을 모델링하지 않고, 유리 한 장에 '그 안이 보이는 척'을 계산으로 그린다. 각도를 바꾸면 방 안 원근이 맞게 움직인다.

#include "KivotosMapCommon.hlsl"

// 방 하나 안: 시선이 처음 닿는 면의 색. local = 방 칸 안 위치(0~1) · d = 탄젠트 공간 시선(눈 → 유리, z < 0 = 안쪽)
// rnd = 방마다 다른 난수 4개(x 불 · y 가구 · z 가구 깊이 · w 벽 톤)
half3 KivotosRoom(float2 local, float3 d, float4 rnd, half lit)
{
    float2 size = max(_RoomSize.xy, 0.1);
    float depth = max(_RoomDepth, 0.1);
    float3 o = float3(local * size, 0);               // 유리 위 출발점(m)
    d.z = min(d.z, -1e-4);                            // 뒤쪽에서 본 면도 안쪽으로
    float3 inv = 1.0 / (d + (d >= 0 ? 1e-5 : -1e-5)); // 0 나누기 방지

    // 방 상자(x 0~W · y 0~H · z −D~0)의 세 축 벽까지 거리 → 가장 가까운 면이 '처음 닿는 면'
    float tx = ((d.x > 0 ? size.x : 0) - o.x) * inv.x;
    float ty = ((d.y > 0 ? size.y : 0) - o.y) * inv.y;
    float tz = -depth * inv.z;
    float t = min(min(tx, ty), tz);
    float3 h = o + d * t;

    half3 wallTone = lerp(0.85h, 1.1h, rnd.w);
    half3 col;
    if (t == tz)       col = _WallColor.rgb * wallTone;           // 안쪽 벽
    else if (t == tx)  col = _WallColor.rgb * wallTone * 0.82h;   // 옆 벽(조금 어둡게)
    else if (d.y < 0)  col = _FloorColor.rgb;                     // 바닥
    else
    {
        col = _CeilColor.rgb;                                     // 천장 — 불 켠 방은 조명 패널
        float2 p = frac(h.xz / 1.2 + 0.5);
        half panel = step(0.3, p.x) * step(p.x, 0.7) * step(0.35, p.y) * step(p.y, 0.65);
        col += panel * lit * 3.0h;
    }

    // 가구 면 — 방 중간 깊이에 책상 · 칸막이 높이(1.1 m)의 판 하나. 방마다 있을지 · 어디까지 · 얼마나 깊이 다름
    if (rnd.y < _FurnitureChance)
    {
        float zf = -depth * lerp(0.25, 0.6, rnd.z);
        float tf = zf * inv.z;
        float3 hf = o + d * tf;
        float x0 = size.x * 0.08;
        float x1 = size.x * lerp(0.45, 0.92, rnd.y / max(_FurnitureChance, 0.01));
        if (tf < t && hf.y < 1.1 && hf.x > x0 && hf.x < x1)
        {
            col = _FurnitureColor.rgb * lerp(0.8h, 1.0h, saturate(hf.y / 1.1));
            h = hf;
        }
    }

    // 깊을수록 어둡게 — 창에서 멀어질수록 낮빛이 덜 닿음
    half fall = lerp(1.0h, 0.45h, saturate(-h.z / depth));
    half3 light = _InteriorLight * fall + lit * _LitColor.rgb;
    return col * light;
}

void InitializeKivotosSurface(KivotosSurfaceInput i, out SurfaceData surface)
{
    surface = (SurfaceData)0;
    float2 uv = i.uvMeters;                                          // 면 왼쪽 아래 = 0 (m)
    float2 face = max(i.color.rg * 16.0, 0.05);                      // 면 크기(m)

    // 1) 방 칸 — 유리 UV(m)를 방 크기로 나눠 몇 번째 방인지 · 방 안 어디인지
    float2 roomUV = (uv - _RoomSize.zw) / max(_RoomSize.xy, 0.1);
    float2 cell = floor(roomUV);
    float2 local = frac(roomUV);
    float3 objPos = GetObjectToWorldMatrix()._m03_m13_m23;           // 건물마다 · 면마다 다른 난수
    float3 seed = float3(cell, dot(objPos, float3(0.37, 0.11, 0.71)) + i.color.b * 97.0);
    float4 rnd = float4(KivotosHash31(seed + 7.1), KivotosHash31(seed + 13.7), KivotosHash31(seed + 29.3), KivotosHash31(seed + 41.9));
    half lit = step(rnd.x, _LitChance);

    // 2) 시선을 탄젠트 공간으로(u = 탄젠트 · v = 바이탄젠트 · 노멀 = 유리 밖)
    float3 n = normalize(i.normalWS);
    float3 tng = normalize(i.tangentWS.xyz);
    float3 btn = i.tangentWS.w * cross(n, tng);
    float3 viewWS = i.positionWS - GetCameraPositionWS();            // 눈 → 유리
    float3 d = float3(dot(viewWS, tng), dot(viewWS, btn), dot(viewWS, n));
    half3 interior = KivotosRoom(local, d, rnd, lit);

    // 3) 블라인드 — 방마다 면 위에서 내려온 길이가 다름. 유리 바로 뒤 면이라 시차 없음
    half drop = rnd.w < _BlindChance ? lerp(0.15h, 0.8h, frac(rnd.w * 7.31)) : 0.0h;
    half blind = step(face.y * (1.0 - drop), uv.y);
    half slat = 0.82h + 0.18h * smoothstep(0.0, 0.25, frac(uv.y / max(_BlindSlat, 0.005)));
    half3 blindAlbedo = _BlindColor.rgb * slat;

    // 4) 테두리 · 창살 — 면 가장자리에서 테두리 두께, 판 경계에서 창살 두께. 판 수 = 면 크기 ÷ 목표 판 크기(반올림)
    float2 edge = min(uv, face - uv);                                // 면 가장자리까지 거리(m)
    half frame = step(min(edge.x, edge.y), _Pane.z);
    float2 count = _Pane.xy > 0 ? max(1.0, round(face / max(_Pane.xy, 0.01))) : 1.0;
    float2 paneSize = face / count;
    float2 pane = abs(frac(uv / paneSize + 0.5) - 0.5) * paneSize;   // 가장 가까운 판 경계까지 거리(m)
    half bar = max(count.x > 1 ? step(pane.x, _Pane.w * 0.5) : 0, count.y > 1 ? step(pane.y, _Pane.w * 0.5) : 0);
    half mullion = max(frame, bar);

    // 5) 스팬드럴 — 커튼월 층 사이 불투명 판(면 아래 · 위 띠)
    half spandrel = max(step(uv.y, _Spandrel.x), step(face.y - _Spandrel.y, uv.y));

    // 6) 겉 반사 vs 속 — 정면일수록 속이 잘 보이고, 비스듬할수록 반사(프레넬)
    half NdotV = saturate(dot(n, -normalize(viewWS)));
    half fresnel = 0.04h + 0.96h * pow(1.0h - NdotV, 5.0h);
    half see = (1.0h - fresnel) * (1.0h - blind) * (1.0h - mullion) * (1.0h - spandrel);

    // 7) 깨진 판(파괴된 도시) — 판마다 난수: _Broken 비율은 유리가 빠짐(겉 반사 없음 → 방이 그대로 · 테두리만 남음),
    //    그다음 _Broken 비율은 금 간 유리(뿌옇고 거칠게). 창살 · 스팬드럴 자리는 그대로
    float2 paneId = floor(uv / paneSize);
    half paneRnd = KivotosHash31(float3(paneId, seed.z * 1.7 + cell.x * 3.1 + cell.y * 5.3) + 61.0);
    half gone = step(paneRnd, _Broken) * (1.0h - mullion) * (1.0h - spandrel);
    half cracked = step(_Broken, paneRnd) * step(paneRnd, _Broken * 2.0) * (1.0h - mullion) * (1.0h - spandrel);
    see = lerp(see, (1.0h - blind) * (1.0h - mullion) * (1.0h - spandrel), gone);

    half dirt = KivotosBlotch(i.positionWS, 1.5);
    half3 albedo = lerp(_BaseColor.rgb, blindAlbedo, blind);
    albedo = lerp(albedo, _SpandrelColor.rgb, spandrel);
    albedo = lerp(albedo, _MullionColor.rgb, mullion);
    half smoothness = lerp(_Smoothness, 0.35h, blind * (1.0h - spandrel));
    smoothness = lerp(smoothness, 0.55h, mullion) * (1.0h - _Dirt * dirt);
    half metallic = lerp(lerp(_Metallic, 0.0h, blind * (1.0h - spandrel)), _MullionMetal, mullion);

    // 빠진 판 = 겉면 없음(검고 거침) · 금 간 판 = 뿌옇게(밝고 거침)
    albedo = lerp(albedo, half3(0.02h, 0.02h, 0.02h), gone);
    albedo = lerp(albedo, albedo + 0.12h, cracked);
    smoothness = lerp(smoothness, 0.05h, gone);
    smoothness = lerp(smoothness, 0.45h, cracked);
    metallic = lerp(metallic, 0.0h, gone);
    see *= lerp(1.0h, 0.55h, cracked);

    // 모래 덮임(아비도스 쇼윈도 아래쪽) — 덮인 곳은 속이 안 보임
    half sand = KivotosSandAmount(i.positionWS, i.groundY, n, _SandWall, _SandTop);
    albedo = lerp(albedo, KivotosSandAlbedo(i.positionWS, n), sand);
    smoothness = lerp(smoothness, 0.15h, sand);
    metallic = lerp(metallic, 0.0h, sand);
    see *= 1.0h - sand;

    surface.albedo = saturate(KivotosSaturation(albedo, KivotosLookMul(_LookMap).x));
    surface.alpha = 1.0h;
    surface.metallic = metallic;
    surface.specular = half3(0, 0, 0);
    surface.smoothness = saturate(smoothness);
    surface.occlusion = 1.0h;
    surface.normalTS = half3(0, 0, 1);
    // 방 속 = emission. 블라인드는 불 켠 방이면 뒤에서 살짝 비침
    half3 blindGlow = blind * (1.0h - mullion) * (1.0h - spandrel) * lit * _BlindColor.rgb * _LitColor.rgb * 0.35h;
    surface.emission = interior * _GlassTint.rgb * see + blindGlow * (1.0h - sand);
}

#endif
