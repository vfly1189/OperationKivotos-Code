#ifndef KIVOTOS_BUILDING_GLASS_INCLUDED
#define KIVOTOS_BUILDING_GLASS_INCLUDED

// Kivotos/Building 유리(사실풍) — 12-08 밀레니엄 작업에서 추가.
//  유리 한 점의 색 = 실내(비쳐 보임) × (1 − 반사율) + 하늘 반사 × 반사율
//   ① 반사율: 프레넬(비스듬히 볼수록 거울). F0를 실제(0.04)보다 높게 잡아 정면에서도 하늘이 비친다(밀레니엄 느낌)
//   ② 하늘 반사: 반사 방향으로 가짜 하늘(위 파랑 → 지평선 밝음 → 먼 건물 띠 → 땅)을 그린다.
//      반사 프로브가 없어도 같은 하늘이 비치고, 유리판마다 살짝 기울여(판 흔들림) 커튼월 특유의 얼룩 반사를 만든다.
//   ③ 실내: 인테리어 매핑 — 유리 뒤에 '보이지 않는 방 상자'가 층마다 있다고 치고, 시선이 방 벽 · 바닥 · 천장 어디에
//      닿는지 계산해 그린다(메시 추가 없이 깊이가 생김). 방마다 난수로 불 켜짐 · 블라인드가 달라진다.
//  계산은 물체 좌표(건물 축)에서 한다 → 건물을 돌려 놓아도 방 격자가 건물을 따라 돈다.
//   ⑤ 실제 반사(_GlassProbe > 0, 12-09): 가짜 하늘 대신 구운 반사 프로브를 섞는다(옆 건물 · 진짜 구름이 비침).
//   ④ 광택(_GlassSheen > 0, 애니 배경식 — 12-08 밀레니엄 · 샬레): 해 쪽 면 하얀 번짐 + 해 반사 방향의 넓은 눈부심
//      + 유리판 위를 사선으로 지나가는 흰 빛줄기(굵은 줄 + 옆 가는 줄). 줄은 해 방향 · 월드 위치에 고정 —
//      카메라를 따라오지 않아서 걸어도 줄이 미끄러지지 않는다.
// 쉽게 말하면: 유리는 '하늘을 비추는 거울 + 뒤에 방이 있는 창' 두 장을 각도에 따라 섞은 것.
//
//  재질 값(CBUFFER): _GlassF0 · _GlassReflect · _GlassReflTint(반사 물들임) · _GlassSheen(광택) · _Interior · _RoomSize(가로, 층 높이, 깊이, 유리판 폭 — 게임 m)
//                    _InteriorTint · _InteriorLight · _PaneWarp
//  전역 값(BuildingLook): _BWSky* 하늘 색 · _BWCity* 먼 건물 띠 · _BWCloud* 구름 · _BWSheen* 광택

half4 _BWSkyZenith;      // 하늘 꼭대기 색
half4 _BWSkyHorizon;     // 지평선 색
half4 _BWSkyGround;      // 땅(아래로 반사될 때)
half4 _BWCityColor;      // 먼 건물 띠 색
half _BWCityHeight;      // 먼 건물 띠 높이(반사 방향 y, 0~0.3)
half4 _BWCloudColor;
half _BWCloudAmount;
half4 _BWSheenColor;     // 광택 색(rgb) · 세기(a)
float4 _BWSheenLine;     // x, y = 빛줄기 방향(벽 가로, 높이 — 단위 벡터) · z = 줄 간격(게임 m) · w = 줄이 있는 칸 비율(0~1)

// 광택 양(0~1): 해 쪽 번짐 + 해 반사 눈부심 + 사선 빛줄기
half BuildingGlassSheen(float3 positionWS, float3 N, float3 R)
{
    float3 L = _MainLightPosition.xyz;
    half facing = (half)saturate(dot(N, L) * 0.5 + 0.5);                 // 해 쪽 면 1 ~ 반대쪽 0(반쯤 남김)
    half glare = (half)pow(saturate(dot(R, L)), 6.0);                     // 해가 비쳐 보이는 방향 = 넓고 부드러운 눈부심
    float3 T = abs(N.y) < 0.95 ? normalize(cross(float3(0, 1, 0), N)) : float3(1, 0, 0);
    float sd = (dot(positionWS, T) * _BWSheenLine.x + positionWS.y * _BWSheenLine.y) / max(_BWSheenLine.z, 0.1);
    float cell = floor(sd); half fr = (half)frac(sd);
    half h1 = (half)BuildingHash(float3(cell, 4.1, 9.7));
    half h2 = (half)BuildingHash(float3(cell, 1.3, 2.9));
    half w = lerp(0.06h, 0.32h, h2);                                       // 굵은 줄 폭(칸 비율)
    half on = step(1.0h - (half)_BWSheenLine.w, h1);
    half wide = smoothstep(0.0h, w * 0.5h, fr) * (1.0h - smoothstep(w * 0.5h, w, fr));
    half thin = 1.0h - smoothstep(0.0h, 0.012h, abs(fr - (w + 0.05h)));  // 굵은 줄 옆 가는 줄
    half streak = on * max(wide * lerp(0.5h, 1.0h, h1), thin * 0.7h);
    return saturate(streak * (0.2h + 0.8h * facing) * 0.55h + glare * 0.7h + facing * facing * 0.12h);
}

// 반사 방향 R(월드) → 가짜 하늘 색
half3 BuildingFakeSky(float3 R)
{
    half up = (half)R.y;
    half3 sky = lerp(_BWSkyHorizon.rgb, _BWSkyZenith.rgb, (half)pow(saturate(up), 0.5));
    // 구름: 반사 방향을 하늘 평면에 투영한 좌표의 노이즈
    float2 cuv = R.xz / max(R.y + 0.2, 0.05);
    half cn = (half)(BuildingNoise(float3(cuv * 1.3, 0.0)) * 0.7 + BuildingNoise(float3(cuv * 3.7, 5.0)) * 0.3);
    half cloud = smoothstep(0.52h, 0.8h, cn) * saturate(up * 4.0h);
    sky = lerp(sky, _BWCloudColor.rgb, cloud * _BWCloudAmount);
    // 먼 건물 띠: 방위각을 잘게 나눠 칸마다 높이가 다른 각진 스카이라인
    float az = atan2(R.z, R.x) * 9.55;          // 한 바퀴 = 약 60칸
    float cell = floor(az);
    half hgt = _BWCityHeight * (half)(0.25 + 0.75 * BuildingHash(float3(cell, 3.3, 7.1)));
    half city = step(up, hgt) * step(-0.02h, up);
    half3 cityCol = _BWCityColor.rgb * (0.85h + 0.3h * (half)BuildingHash(float3(cell, 9.1, 2.2)));
    sky = lerp(sky, cityCol, city);
    // 땅
    sky = lerp(sky, _BWSkyGround.rgb, smoothstep(-0.02h, -0.2h, up));
    return sky;
}

// 인테리어 매핑. posOS · nOS · dirOS(시선이 유리 안으로 들어가는 방향) = 물체 좌표
half3 BuildingInterior(float3 posOS, float3 nOS, float3 dirOS)
{
    float3 an = abs(nOS);
    if (an.y > 0.5) return half3(0, 0, 0);       // 천창은 실내 없음
    bool faceX = an.x > an.z;
    float W = max(_RoomSize.x, 0.1), H = max(_RoomSize.y, 0.1), D = max(_RoomSize.z, 0.1);
    float3 room = faceX ? float3(D, H, W) : float3(W, H, D);
    float3 p = posOS / room - nOS * 0.002;        // 유리면 바로 안쪽 방 칸
    float3 id = floor(p);
    float3 f = p - id;                            // 방 안 위치(0~1)
    float3 rd = dirOS / room;
    rd = sign(rd) * max(abs(rd), 1e-4);
    float3 t = (step(0.0, rd) - f) / rd;          // 각 축 벽까지 거리
    float tmin = min(min(t.x, t.y), t.z);
    float3 hit = f + rd * tmin;

    float r0 = BuildingHash(id * 1.7 + 3.1);
    float r1 = BuildingHash(id * 2.3 + 11.7);
    // 블라인드: 방의 1/3쯤은 위에서부터 내려와 있음
    half blind = r1 < 0.35 ? (half)(r1 / 0.35 * 0.85) : 0.0h;
    if (f.y > 1.0 - blind) return _InteriorTint.rgb * 0.75h * (0.6h + 0.4h * _InteriorLight);

    half3 col;
    float along = faceX ? hit.z : hit.x;          // 창을 따라가는 방향 좌표
    float depth = faceX ? abs(hit.x - f.x) : abs(hit.z - f.z);   // 0 = 유리, 1 = 뒷벽
    if (tmin == t.y)
    {
        if (rd.y > 0) col = 0.82h + 0.6h * step(frac(along * 3.0 + 0.2), 0.12) * (half)step(0.35, r0);   // 천장 + 조명 줄
        else          col = 0.32h;                                                                      // 바닥
    }
    else if ((faceX && tmin == t.x) || (!faceX && tmin == t.z))
    {
        col = 0.62h;                                                                                    // 뒷벽
        half desk = step(hit.y, 0.32) * step(0.25, frac(along * 2.0 + r0));                            // 책상 · 칸막이 실루엣
        col = lerp(col, 0.22h, desk);
    }
    else col = 0.5h;                                                                                    // 옆벽
    half lit = r0 > 0.35 ? 1.0h : 0.35h;          // 불 꺼진 방
    col *= lerp(1.0h, 0.5h, (half)saturate(depth));
    return col * _InteriorTint.rgb * lit * _InteriorLight;
}

// 표면에 유리 적용: 알베도는 거의 0, 색은 전부 '발광'으로(빛 계산과 별개로 비침 · 반사를 그대로 보여 줌)
void ApplyBuildingGlass(inout SurfaceData s, float3 positionWS, half3 normalWS, half aoWide, float2 screenUV)
{
    float3 V = GetWorldSpaceNormalizeViewDir(positionWS);
    float3 N = normalize((float3)normalWS);
    float3 posOS = TransformWorldToObject(positionWS);
    float3 nOS = normalize(TransformWorldToObjectDir(N));

    // 판 흔들림: 유리판(가로 _RoomSize.w × 층 높이)마다 노멀을 조금씩 기울임
    float paneW = max(_RoomSize.w, 0.1), paneH = max(_RoomSize.y, 0.1);
    float3 paneId = floor(float3(posOS.x / paneW, posOS.y / paneH, posOS.z / paneW) - nOS * 0.01);
    float2 wob = (float2(BuildingHash(paneId + 0.37), BuildingHash(paneId + 17.3)) - 0.5) * _PaneWarp;
    float3 T = normalize(cross(abs(N.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), N));
    float3 B = cross(N, T);
    float3 Nw = normalize(N + T * wob.x + B * wob.y);

    float3 R = reflect(-V, Nw);
    half NdotV = (half)saturate(dot(Nw, V));
    half F = lerp(_GlassF0, 1.0h, pow(1.0h - NdotV, 5.0h));
    half3 tint = _BaseColor.rgb;
    half3 tintN = tint / max(max(tint.r, max(tint.g, tint.b)), 0.01h);        // 색만(밝기 1)

    half3 sky = BuildingFakeSky(R);
    // ⑤ 실제 반사(_GlassProbe, 12-09): 구운 반사 프로브 = 진짜 하늘 · 구름 · 옆 건물. 판 흔들림 R을 그대로 써서 얼룩도 유지
    if (_GlassProbe > 0.001h) sky = lerp(sky, GlossyEnvironmentReflection((half3)R, positionWS, 0.03h, 1.0h, screenUV), _GlassProbe);
    half3 refl = sky * lerp(1.0h, tintN, _GlassReflTint) * _GlassReflect;
    refl *= lerp(1.0h, aoWide, 0.5h);             // 처마 · 돌출부 밑은 하늘이 덜 비침
    half3 inside = half3(0, 0, 0);
    if (_Interior > 0.5h) inside = BuildingInterior(posOS, nOS, TransformWorldToObjectDir(-V)) * tint;

    s.albedo = tint * 0.04h;
    s.metallic = 0.0h;
    s.smoothness = 0.97h;
    s.occlusion = 0.15h;                          // URP 환경 반사는 거의 끄고(이중 반사 방지) 해 하이라이트만 남김
    s.emission += inside * (1.0h - F) + refl * F;
    if (_GlassSheen > 0.001h)
    {
        half sheen = BuildingGlassSheen(positionWS, Nw, R) * _GlassSheen * _BWSheenColor.a;
        s.emission = lerp(s.emission, _BWSheenColor.rgb, saturate(sheen));
    }
}

#endif
