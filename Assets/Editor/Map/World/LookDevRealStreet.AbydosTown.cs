using System.Collections.Generic;
using UnityEngine;

// 아비도스 주택가 — 일본 소도시 일반 건물(akit.py · bld_abydos.py) → 사진 재질 (12-07)
//  · 유저 결정: 원작처럼 일본 소도시 · 기와 청회색 위주(일부 갈색) · 벽은 모르타르 기본, 오래된 집 목재 판벽, 창고 골함석
//  · 일반 10종 = 새로 7(Trim/AbydosTown) + 시가지 재사용 3(city_01 3층 · city_03 5층 · city_10 1층, 기존 아비도스 재질 그대로)
//  · 세트 = RealStreet_AbydosTown (2300, 0, −1400): 바닥 · 모래 언덕 · 전신주는 기존 아비도스 거리(모래에 잠긴 시가지)와 같음
//  · 띠표 = trim_abydos_town_raw.png.bands.txt(16띠) → 슬롯. 단색 슬롯 없이 전부 사진 재질(게헨나 단색 교체와 같은 원칙)
//  쉽게 말하면: 모래에 잠긴 같은 길에, 시가지 빌딩 대신 기와집 · 목욕탕 · 철도 시설을 섞어 세운 것
public static partial class LookDevRealStreet
{
    const string AbydosTownDir = "Assets/Map/World/Trim/AbydosTown";

    static Setup AbydosTownSetup()
    {
        Setup city = AbydosSetup();   // 재사용 3종의 재질 · 유리(쇼윈도 · 주택 창)를 같이 씀
        city.Def.Name = "AbydosTown";  // 메시 저장 폴더 — "Abydos" 그대로면 기존 아비도스 거리의 같은 이름 메시를 덮어씀
        LookDevRealBuildings.Region town = AbydosTownRegion(city.Def.Slots);
        Setup setup = new Setup
        {
            Def = town, Palette = AbydosPalette(), Dir = AbydosTownDir, Gap = 0.8f, Seed = 41,
            Source = name => name.StartsWith("city_") ? (city.Dir, city.Def) : (AbydosTownDir, town),
            // 앞줄 = 상점가(상가주택 · 목욕탕 · 가게) + 주택 / 건너편 = 철길 쪽(창고 · 신호소 · 급수탑 · 건널목) + 주택
            Front = new[] { "abydos_04_shophouse_2f", "city_01_shophouse_3f", "abydos_01_house_1f", "abydos_05_bathhouse", "city_10_store_1f", "abydos_02_house_2f", "abydos_03_apartment_wood", "city_03_neighborhood_5f" },
            Far = new[] { "abydos_09_warehouse", "abydos_10a_signal_box", "abydos_10b_water_tower", "abydos_02_house_2f", "city_01_shophouse_3f", "abydos_01_house_1f", "abydos_03_apartment_wood", "abydos_10c_crossing" },
            Style = new LookDevRealDressing.Style
            {
                AcHeights = new[] { 0.9f, 3.9f }, SignY = 3.0f, SignW = 0.2f, SignH = 1.2f, SignModern = false, SignOnGlass = false,
                Downpipes = true, Manholes = new[] { -6f }, ManholeZ = 7.5f, Stains = 8, Spots = 3, Oil = 3, LeakChance = 0.25f, SandPatches = 26,
            },
        };
        // 건물마다 돌려 쓰기 — 모르타르(베이지 · 크림 · 바랜 회색) · 차양(바랜 파랑 · 주황 · 초록) · 간판(파랑 · 크림 · 빨강)
        setup.Variants["mortar"] = new[]
        {
            town.Slots["mortar"],
            LookDevRealMaterials.Photo("AbyT_MortarCream", "white_plaster_02", new Color32(222, 214, 194, 255), 0.4f),
            LookDevRealMaterials.Photo("AbyT_MortarGrey", "white_plaster_02", new Color32(192, 188, 178, 255), 0.5f),
        };
        setup.Variants["t_awning"] = new[]
        {
            town.Slots["t_awning"],
            LookDevRealMaterials.Photo("AbyT_AwningOrange", "denim_fabric_04", new Color32(168, 108, 72, 255), 0f),
            LookDevRealMaterials.Photo("AbyT_AwningGreen", "denim_fabric_04", new Color32(96, 124, 96, 255), 0f),
        };
        setup.Variants["t_sign"] = new[]
        {
            town.Slots["t_sign"],
            LookDevRealMaterials.Photo("AbyT_SignCream", "black_painted_planks", new Color32(206, 196, 172, 255), 0.3f),
            LookDevRealMaterials.Photo("AbyT_SignRed", "black_painted_planks", new Color32(150, 62, 52, 255), 0.3f),
        };
        foreach(KeyValuePair<string, Material[]> v in city.Variants)
        {
            setup.Variants[v.Key] = v.Value;   // 시가지 재사용 건물의 외벽 타일 색 돌려 쓰기
        }

        return setup;
    }

    // 아비도스 랜드마크 5종(bld_abydos.py L1 ~ L5) — 같은 띠표 · 같은 바닥. 세트 = RealStreet_AbydosMark (2600, 0, −1400)
    //  앞줄 = 본관(벽돌 담장까지 16 m 앞마당) · 역(뒤에 승강장 · 선로 · 육교) / 건너편 = 유적 · 축제 광장 · 아케이드 (줄 길이 약 100 m 에 맞춤)
    static Setup AbydosMarkSetup()
    {
        Setup setup = AbydosTownSetup();
        setup.Source = null;
        setup.Gap = 6f;
        setup.Repeat = false;
        setup.Seed = 51;
        setup.Front = new[] { "abydos_L1_school_main", "abydos_L2_station" };
        setup.Far = new[] { "abydos_L4_ruins", "abydos_L5_festival", "abydos_L3_arcade" };
        return setup;
    }

    // 슬롯 이름 앞 t_ = 시가지 띠표와 이름이 겹치는 것(셔터 · 차양 · 간판)을 따로 돌려 쓰려고 구분
    static LookDevRealBuildings.Region AbydosTownRegion(Dictionary<string, Material> city)
    {
        Material mortar = LookDevRealMaterials.Photo("AbyT_Mortar", "white_plaster_02", new Color32(214, 200, 176, 255), 0.4f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", mortar },
            { "metal", LookDevRealMaterials.Photo("AbyT_DarkMetal", "green_metal_rust", new Color32(50, 48, 46, 255), 0.3f) },
            { "sash", Metal(LookDevRealMaterials.Photo("AbyT_Sash", "metal_plate_02", new Color32(176, 178, 176, 255), 0.3f)) },
            { "eave", LookDevRealMaterials.Photo("AbyT_Eave", "fine_grained_wood", new Color32(98, 74, 54, 255), 0.4f) },
            { "sill", LookDevRealMaterials.Photo("AbyT_Sill", "concrete_floor_01", new Color32(178, 172, 160, 255)) },
            { "t_shutter", LookDevRealMaterials.Photo("AbyT_Shutter", "painted_metal_shutter", new Color32(168, 164, 154, 255)) },
            { "t_awning", LookDevRealMaterials.Photo("AbyT_Awning", "denim_fabric_04", new Color32(92, 118, 136, 255), 0f) },   // 바랜 파랑 천
            { "t_sign", LookDevRealMaterials.Photo("AbyT_Sign", "black_painted_planks", new Color32(60, 96, 132, 255), 0.3f) },
            { "shop", city["shop"] },
            { "res", city["res"] },
            { "kawara", LookDevRealMaterials.Photo("AbyT_Kawara", "grey_roof_tiles_02", new Color32(88, 96, 106, 255), 0.3f) },        // 청회색 기와
            { "kawara_brown", LookDevRealMaterials.Photo("AbyT_KawaraBrown", "grey_roof_tiles_02", new Color32(116, 86, 66, 255), 0.3f) },
            { "siding", LookDevRealMaterials.Photo("AbyT_Siding", "weathered_plank_siding", new Color32(96, 76, 58, 255), 0.4f) },     // 짙은 갈색 판벽
            { "corr", LookDevRealMaterials.Photo("AbyT_Corrugated", "corrugated_iron_02", new Color32(146, 142, 134, 255), 0.4f, 0.6f) },   // 녹 색은 반만 옮김
            { "block", LookDevRealMaterials.Photo("AbyT_Block", "concrete_block_wall", new Color32(172, 168, 158, 255), 0.5f) },
            { "hedge", LookDevRealMaterials.Photo("AbyT_Hedge", "forest_leaves_02", new Color32(70, 88, 48, 255), 0.2f) },   // 햇볕에 조금 바랜 초록
            { "mortar", mortar },
            // 랜드마크 띠(12-07): 본관 크림 외벽 · 교문 벽돌 · 유적 사암(돌 블록 사진 = 쌓은 돌 느낌) · 홍백막 · 아케이드 지붕 · 시계판
            { "brick", LookDevRealMaterials.Photo("AbyT_Brick", "red_brick_03", new Color32(146, 72, 56, 255), 0.4f) },
            { "sand", LookDevRealMaterials.Photo("AbyT_Sandstone", "stone_brick_wall_001", new Color32(196, 168, 124, 255), 0.5f) },
            { "cream", LookDevRealMaterials.Photo("AbyT_Cream", "white_plaster_02", new Color32(228, 216, 188, 255), 0.4f) },
            { "fest_r", LookDevRealMaterials.Photo("AbyT_FestRed", "denim_fabric_04", new Color32(176, 44, 42, 255), 0f) },
            { "fest_w", LookDevRealMaterials.Photo("AbyT_FestWhite", "denim_fabric_04", new Color32(230, 226, 216, 255), 0f) },
            { "arc", LookDevRealMaterials.Photo("AbyT_ArcadeRoof", "corrugated_iron_02", new Color32(196, 202, 194, 255), 0.3f, 0.3f) },
            { "clock", LookDevRealMaterials.Photo("AbyT_Clock", "white_plaster_02", new Color32(238, 236, 228, 255), 0f) },
        };
        return new LookDevRealBuildings.Region
        {
            Name = "AbydosTown",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_abydos_town_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "진한 금속", "metal" }, { "알루미늄 새시", "sash" }, { "목재 처마판", "eave" }, { "콘크리트 창턱", "sill" },
                { "셔터", "t_shutter" }, { "차양", "t_awning" }, { "간판", "t_sign" }, { "쇼윈도", "shop" }, { "주택 창", "res" },
                { "청회색 기와", "kawara" }, { "갈색 기와", "kawara_brown" }, { "목재 판벽", "siding" }, { "골함석", "corr" },
                { "블록 담", "block" }, { "생울타리", "hedge" }, { "모르타르 벽", "mortar" },
                { "붉은 벽돌", "brick" }, { "사암", "sand" }, { "크림 외벽", "cream" }, { "축제 천 빨강", "fest_r" }, { "흰 천", "fest_w" },
                { "아케이드 지붕", "arc" }, { "시계판", "clock" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "shop", "res" },
            // 쇼윈도는 빼고 셔터 · 차양 · 간판만 — 단층 주택은 옆 툇마루 유리문(쇼윈도 칸)이 커서 정면을 옆으로 잘못 잡음
            FrontSlots = new HashSet<string> { "t_shutter", "t_awning", "t_sign" },
            FrontFallback = Vector3.forward,   // 주택 · 신호소 · 급수탑 등 — akit 정면(Blender −y) = 가져오면 +z (상가주택 쇼윈도 정면과 같음 확인)
        };
    }
}
