using System.Collections.Generic;
using UnityEngine;

// 밀레니엄 상가 · 주거 + 랜드마크 (12-07) — bld_mil3.py 16 ~ 21 · L1 ~ L5, 재질은 기존 밀레니엄 거리와 같은 띠표 · 사진 재질
//  · 유저 결정: 기존 오피스 10종에 상가 · 주거를 더함 · 화풍 = 흰 뼈대 + 파란 유리 그대로 · 본관 = 지역에서 가장 높은 중앙 타워(170 m)
//    · 랜드마크 = 본관 · 격자 돔 연구시설 · 흰 첨탑 광장 · 대형 스크린 광장 · 엔지니어부 격납고
//  · RealStreet_MillenniumTown (2900, 0, −1400) = 새 상가 · 주거 6종 + 기존 오피스 몇 채
//  · RealStreet_MillenniumMark (3200, 0, −1400) = 랜드마크 5종(줄이 길어 RowEnd 를 늘림)
//  · 정면: 기존 밀레니엄 띠표는 로비 판유리로 정면을 찾는데, 로비는 건물을 한 바퀴 둘러 방향이 상쇄됨
//    → 이 두 세트는 스크린 간판(길 쪽에만 붙임)으로 찾고, 없으면 FrontFallback(+z = Blender −y 정면)
//  쉽게 말하면: 같은 재료 견본표를 쓰되, '어느 쪽이 길인가'는 간판 방향으로 정하는 것
public static partial class LookDevRealStreet
{
    static LookDevRealBuildings.Region MillenniumAddRegion(string name)
    {
        LookDevRealBuildings.Region def = MillenniumRegion();
        def.Name = name;   // 메시 저장 폴더를 세트마다 따로(같은 이름 메시 덮어쓰기 방지)
        def.FrontSlots = new HashSet<string> { "screen" };
        def.FrontFallback = Vector3.forward;
        return def;
    }

    static Setup MillenniumTownSetup()
    {
        return new Setup
        {
            Def = MillenniumAddRegion("MillenniumTown"), Palette = MillenniumPalette(), Dir = "Assets/Map/World/Trim/MillenniumV3", Gap = 4f, Seed = 61,
            Front = new[] { "mil3_20_corner_cafe", "mil3_19_shop_row", "mil3_21_mixed_use", "mil3_17_residence_tower" },
            Far = new[] { "mil3_16_student_dorm", "mil3_18_terrace_housing", "mil3_03_office_m", "mil3_04_office_low" },
            Style = LookDevRealDressing.Millennium,
        };
    }

    static Setup MillenniumMarkSetup()
    {
        return new Setup
        {
            Def = MillenniumAddRegion("MillenniumMark"), Palette = MillenniumPalette(), Dir = "Assets/Map/World/Trim/MillenniumV3", Gap = 8f, Seed = 71,
            Repeat = false, RowEnd = 140f,
            Front = new[] { "mil3_L1_main_tower", "mil3_L3_spire_plaza", "mil3_L5_hangar" },
            Far = new[] { "mil3_L2_dome_lab", "mil3_L4_screen_plaza" },
            Style = LookDevRealDressing.Millennium,
        };
    }
}
