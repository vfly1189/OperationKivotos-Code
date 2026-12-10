#ifndef KIVOTOS_BUILDING_PAINT_LIGHTING_INCLUDED
#define KIVOTOS_BUILDING_PAINT_LIGHTING_INCLUDED

// Kivotos/BuildingPaint 빛 계산 — 게임 화풍(원신풍 · 붕괴3rd풍). 12-08 그림풍 시험본 + 12-09 세 톤 · 채도 · 만화식 하이라이트 · 유리 빛줄기.
//  명암은 넓고 부드러운 두 톤, 그림자는 회색 대신 보라빛, 위 면은 하늘빛 · 아래 면은 어둡게,
//  높이 그라데이션 · 빛 받는 모서리 번짐 · 유리는 하늘을 그려 넣음. 값은 재질 속성(_Paint*).
// 쉽게 말하면: 같은 건물을 사진기 대신 배경 화가가 그리는 방식.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half4 BuildingShade(InputData inputData, SurfaceData s, float groundY)
{
    Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
    half3 n = inputData.normalWS;
    half3 v = inputData.viewDirectionWS;

    // 1) 명암: N·L을 0~1로 감싸고(wrap) 경계를 부드럽게 → 붓으로 칠한 두 톤
    half wrap = dot(n, mainLight.direction) * 0.5h + 0.5h;
    half ramp = smoothstep(_PaintShadeEdge - _PaintShadeSoft, _PaintShadeEdge + _PaintShadeSoft, wrap);
    //    세 톤: 경계를 하나 더(밝은 쪽으로 0.22) → 그림자 · 중간 · 밝음
    half ramp2 = smoothstep(_PaintShadeEdge + 0.22h - _PaintShadeSoft, _PaintShadeEdge + 0.22h + _PaintShadeSoft, wrap);
    ramp = lerp(ramp, ramp * 0.55h + ramp2 * 0.45h, _PaintMidTone);
    half lit = ramp * mainLight.shadowAttenuation;

    // 0) 채도: 칠한 그림처럼 색을 조금 더 진하게
    half luma = dot(s.albedo, half3(0.2126h, 0.7152h, 0.0722h));
    s.albedo = max(lerp(luma.xxx, s.albedo, _PaintSaturation), 0.0h);

    // 2) 구석 어둠(SSAO + 마스크 AO) — 그림자 쪽에서 진하게
    half ao = s.occlusion;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    ao *= aoFactor.indirectAmbientOcclusion;
#endif

    // 3) 밝은 면 = 해 색, 그림자 면 = 보라빛 곱색. 둘 다 하늘 환경광(SH)을 조금 받음
    half3 sky = max(SampleSH(n), 0.0h) * _PaintAmbient;
    half3 shadeCol = s.albedo * (_PaintShadowColor.rgb + sky) * lerp(0.55h, 1.0h, ao);
    half3 litCol = s.albedo * (mainLight.color * _PaintLightBoost + sky * 0.5h);
    half3 c = lerp(shadeCol, litCol, lit);

    // 4) 방향별 색: 위 면은 하늘빛, 아래 면(처마 밑)은 어둡게
    c += s.albedo * _PaintSkyColor.rgb * saturate(n.y) * _PaintSkyAmount;
    c *= 1.0h - saturate(-n.y) * _PaintUnderside;

    // 5) 높이 그라데이션(공기 원근)
    half h = saturate((inputData.positionWS.y - groundY) / max(_PaintGradHeight, 0.01));
    c *= lerp(_PaintGradBottom.rgb, _PaintGradTop.rgb, h);

    // 6) 빛 받는 모서리 번짐
    half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
    c += _PaintRimColor.rgb * fres * lit * _PaintRim;

    // 6-2) 만화식 하이라이트: 반사점을 경계가 끊기는 한 덩어리로(빛 받는 쪽만)
    half3 hdir = SafeNormalize(mainLight.direction + v);
    half nh = saturate(dot(n, hdir));
    half specEdge = 1.0h - 0.25h * _PaintSpecSize * _PaintSpecSize;
    half spec = smoothstep(specEdge - 0.004h, specEdge + 0.004h, nh) * lit * _PaintSpec;
    c += _PaintSpecColor.rgb * mainLight.color * spec * (0.3h + 0.7h * (1.0h - s.albedo * 0.5h));

    // 7) 유리: 하늘(위) ~ 거리(아래) 그라데이션을 그려 넣음 + 사선 빛줄기 + 층 줄
    if (_Glass > 0.5h)
    {
        half3 r = reflect(-v, n);
        half3 refl = lerp(_PaintGlassBottom.rgb, _PaintGlassTop.rgb, saturate(r.y * 0.8h + 0.45h));
        half f = 0.35h + 0.65h * pow(1.0h - saturate(dot(n, v)), 3.0h);
        half3 body = s.albedo * (0.4h + 0.6h * lit);
        float3 p = inputData.positionWS;
        // 층 줄: 층 높이(4 m = 2.67유닛)마다 아래쪽이 어두운 띠 — 실내 바닥 · 천장이 비치는 느낌
        half fl = frac((half)((p.y - groundY) / 2.6667));
        body *= 1.0h - _PaintGlassFloor * smoothstep(0.75h, 1.0h, fl) * 0.6h;
        c = lerp(body, refl, f);
        // 사선 빛줄기: 벽을 따라가는 좌표 + 높이로 기울인 띠(굵은 줄 + 가는 줄)
        half along = (half)(abs(n.x) > abs(n.z) ? p.z : p.x);
        half t = frac((half)((along + p.y * 0.7) / max(_PaintGlassStripeSize, 0.1)));
        half band = smoothstep(0.00h, 0.03h, t) * (1.0h - smoothstep(0.10h, 0.13h, t))
                  + 0.5h * smoothstep(0.20h, 0.215h, t) * (1.0h - smoothstep(0.235h, 0.25h, t));
        c += _PaintGlassTop.rgb * band * _PaintGlassStripe * (0.4h + 0.6h * lit);
        c += _PaintSpecColor.rgb * mainLight.color * spec * 1.5h;   // 유리 반사점은 더 세게
    }

    // 8) 추가 광원 — 단순 램버트
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light addLight = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
        c += s.albedo * addLight.color * addLight.distanceAttenuation * addLight.shadowAttenuation * saturate(dot(n, addLight.direction));
    LIGHT_LOOP_END
#endif
    return half4(c, 1.0h);
}

#endif
