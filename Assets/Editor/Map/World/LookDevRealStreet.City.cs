using System.Collections.Generic;
using UnityEngine;

// 시가지 사진 재질 거리 + 랜드마크 (12-07)
//  · 유저 결정: 일반 10종 = 기존 city_01 ~ 10(형태 그대로) + 사진 재질만 · 톤 = 깔끔한 도쿄 현대(베이지 · 회색 타일, 흰 창틀, 파랑 포인트)
//    · 랜드마크 = 샬레(9층 흰 오피스 + SCHALE 간판, 본관 자리) · 중앙역(역 빌딩 + 고가 선로) · 연방학생회 타워(228 m) · 백화점
//  · 같은 시가지 띠표(CityRegion)를 아비도스(바랜 색) · 파괴된 도시(그을린 색)도 쓰므로, 여기서는 재질만 '깨끗한 쪽'으로 새로 고름
//  · RealStreet_City (3500, 0, −1400) = 일반(앞 저층 · 건너편 고층) · RealStreet_CityMark (3800, 0, −1400) = 랜드마크
//  쉽게 말하면: 같은 건물 모양을 세 번째로 칠하는데, 이번엔 막 청소한 도쿄 거리처럼
public static partial class LookDevRealStreet
{
    static Setup CitySetup()
    {
        Dictionary<string, Material> slots = CityCleanSlots();
        Setup setup = new Setup
        {
            Def = CityRegion("City", slots), Palette = MillenniumPalette(), Dir = "Assets/Map/World/Trim/City", Gap = 0.6f, Seed = 81,
            Front = CityLow, Far = CityHigh,
            Style = new LookDevRealDressing.Style
            {
                AcHeights = new[] { 4.9f, 8.0f, 11.1f }, SignY = 4.4f, SignW = 0.25f, SignH = 2.2f, SignModern = true, SignOnGlass = false,
                Downpipes = true, Manholes = new[] { -6f, 30f }, ManholeZ = 7.5f, Stains = 4, Spots = 2, Oil = 2, LeakChance = 0.12f,
            },
        };
        // 외벽 타일 색 돌려 쓰기(도쿄 맨션 · 상가 빌딩 흔한 세 색): 베이지 · 밝은 회색 · 따뜻한 흰색
        setup.Variants["tile"] = new[]
        {
            slots["tile"],
            LookDevRealMaterials.Photo("City_TileGrey", "rectangular_facade_tiles", new Color32(186, 186, 182, 255), 0.3f),
            LookDevRealMaterials.Photo("City_TileWhite", "rectangular_facade_tiles", new Color32(214, 210, 200, 255), 0.3f),
        };
        setup.Variants["awning"] = new[]
        {
            slots["awning"],
            LookDevRealMaterials.Photo("City_AwningGreen", "denim_fabric_04", new Color32(58, 110, 84, 255), 0f),
            LookDevRealMaterials.Photo("City_AwningRed", "denim_fabric_04", new Color32(150, 52, 48, 255), 0f),
        };
        return setup;
    }

    static Setup CityMarkSetup()
    {
        Setup setup = CitySetup();
        setup.Def.Name = "CityMark";   // 메시 저장 폴더를 따로(같은 이름 덮어쓰기 방지)
        setup.Def.FrontFallback = Vector3.forward;
        setup.Gap = 8f;
        setup.Repeat = false;
        setup.RowEnd = 130f;
        setup.Seed = 91;
        setup.Front = new[] { "city_L1_schale", "city_L2_central_station" };
        setup.Far = new[] { "city_L3_federal_tower", "city_L4_department_store" };
        return setup;
    }

    // 깨끗한 도쿄 톤 재질(시가지 띠표 16띠 → 슬롯). 단색 슬롯 없이 전부 사진 재질
    static Dictionary<string, Material> CityCleanSlots()
    {
        Color alu = new Color(0.78f, 0.79f, 0.8f);
        Material tile = LookDevRealMaterials.Photo("City_Tile", "rectangular_facade_tiles", new Color32(204, 192, 170, 255), 0.3f);
        return new Dictionary<string, Material>
        {
            { "default", tile },
            { "accent", LookDevRealMaterials.Photo("City_AccentBlue", "metal_plate_02", new Color32(58, 110, 170, 255), 0.2f) },
            { "dark_metal", LookDevRealMaterials.Photo("City_DarkMetal", "green_metal_rust", new Color32(42, 43, 46, 255), 0.2f) },
            { "alu", Metal(LookDevRealMaterials.Photo("City_Alu", "metal_plate_02", new Color32(190, 192, 194, 255), 0.2f)) },
            { "pipe", LookDevRealMaterials.Photo("City_Pipe", "metal_plate_02", new Color32(176, 176, 172, 255), 0.3f) },
            { "louver", LookDevRealMaterials.Photo("City_Louver", "painted_metal_shutter", new Color32(160, 162, 160, 255), 0.3f) },
            { "cornice", LookDevRealMaterials.Photo("City_Cornice", "concrete_floor_01", new Color32(204, 202, 196, 255), 0.3f) },
            { "sill", LookDevRealMaterials.Photo("City_Sill", "concrete_floor_01", new Color32(196, 194, 188, 255), 0.3f) },
            { "shutter", LookDevRealMaterials.Photo("City_Shutter", "painted_metal_shutter", new Color32(184, 184, 180, 255), 0.3f) },
            { "awning", LookDevRealMaterials.Photo("City_Awning", "denim_fabric_04", new Color32(52, 94, 146, 255), 0f) },
            { "sign", LookDevRealMaterials.Photo("City_Sign", "black_painted_planks", new Color32(44, 92, 160, 255), 0.2f) },
            { "shop", LookDevRealMaterials.Glass("City_ShopWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.04f));
                    m.SetFloat("_Dirt", 0.15f);
                    m.SetVector("_RoomSize", new Vector4(5f, 3.6f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_LitChance", 0.8f);
                    m.SetFloat("_InteriorLight", 0.4f);
                    m.SetColor("_LitColor", new Color(0.5f, 0.46f, 0.38f));
                    m.SetColor("_WallColor", new Color(0.78f, 0.76f, 0.72f));
                    m.SetColor("_FloorColor", new Color(0.5f, 0.46f, 0.4f));
                    m.SetColor("_FurnitureColor", new Color(0.36f, 0.34f, 0.32f));
                    m.SetFloat("_FurnitureChance", 0.85f);
                    m.SetFloat("_BlindChance", 0.05f);
                    m.SetVector("_Pane", new Vector4(1.0f, 0f, 0.06f, 0.05f));
                    m.SetColor("_MullionColor", new Color(0.2f, 0.2f, 0.21f));
                }) },
            { "res", LookDevRealMaterials.Glass("City_ResWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.045f, 0.05f));
                    m.SetFloat("_Dirt", 0.15f);
                    m.SetVector("_RoomSize", new Vector4(3.5f, 2.8f, 0f, -0.9f));
                    m.SetFloat("_RoomDepth", 4f);
                    m.SetColor("_WallColor", new Color(0.84f, 0.8f, 0.72f));
                    m.SetColor("_FloorColor", new Color(0.46f, 0.38f, 0.3f));
                    m.SetColor("_BlindColor", new Color(0.9f, 0.88f, 0.82f));
                    m.SetFloat("_BlindChance", 0.5f);
                    m.SetFloat("_BlindSlat", 0.35f);
                    m.SetFloat("_LitChance", 0.15f);
                    m.SetColor("_LitColor", new Color(0.55f, 0.46f, 0.32f));
                    m.SetFloat("_InteriorLight", 0.42f);
                    m.SetVector("_Pane", new Vector4(0.95f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", alu);
                }) },
            { "office", LookDevRealMaterials.Glass("City_OfficeWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.055f));
                    m.SetFloat("_Dirt", 0.1f);
                    m.SetVector("_RoomSize", new Vector4(4f, 3.1f, 0f, -0.8f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetFloat("_BlindChance", 0.45f);
                    m.SetColor("_BlindColor", new Color(0.86f, 0.86f, 0.84f));
                    m.SetFloat("_LitChance", 0.2f);
                    m.SetFloat("_InteriorLight", 0.45f);
                    m.SetColor("_LitColor", new Color(0.62f, 0.62f, 0.58f));
                    m.SetVector("_Pane", new Vector4(0.9f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", alu);
                }) },
            { "panel", LookDevRealMaterials.Photo("City_Panel", "concrete_panels", new Color32(206, 204, 198, 255), 0.3f) },   // 흰 콘크리트 판(샬레 · 연방 타워)
            { "mosaic", SmallTiles(LookDevRealMaterials.Photo("City_Mosaic", "large_grey_tiles", new Color32(150, 150, 148, 255), 0.3f)) },
            { "tile", tile },
        };
    }
}
