using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 서울 모티브 시가지 11종 (12-07) — bld_seoul.py(sekit) · 시트 = trim_seoul_raw(재료 띠 19 + 간판 칸 40)
//  · 유저 피드백: "도시는 너무 철판 위주 → 서울 빌딩 · 아파트 모티브" · 아파트 = 현대식 흰색 + 웜그레이 · 간판 빽빽 · 가짜 한글 상호 · 편의점 = 엔젤 24
//  · 기존 시가지 10종(city_*)은 아비도스 · 파괴된 도시가 계속 쓰므로 그대로, 시가지 동네 씬(Real_City)의 일반 건물만 이 11종으로 바꿈
//  · 재질: 벽 · 바닥 = 사진 재질, 창 = 유리(MapGlass), 간판 = 시트 그림 자체(KeepUvSlots — 변환기가 원래 UV 를 그대로 둠)
//    · 간판은 낮에도 살짝 빛남(서울 간판 = 안에 형광등 든 아크릴 상자)
//  쉽게 말하면: 서울 거리 건물을 사진 재료로 칠하고, 간판만은 우리가 그린 글자 그림을 그대로 붙인 세트
public static partial class LookDevRealStreet
{
    const string SeoulDir = "Assets/Map/World/Trim/Seoul";
    const string SeoulSignSheet = "docs/08_Field/Concept/WorldArt/trim_seoul_raw_albedo.png";
    const string SeoulSignTex = SeoulDir + "/seoul_sign_sheet.png";

    static readonly string[] SeoulTypes =
    {
        "seoul_11_angel24", "seoul_05_small_bldg_4f", "seoul_10_villa_4f", "seoul_04_neighborhood_5f", "seoul_03_complex_mall_3f",
        "seoul_06_corner_bldg_6f", "seoul_07_officetel_15f", "seoul_09_glass_office_12f", "seoul_02_apt_slab_18f", "seoul_01_apt_tower_25f",
        "seoul_08_mixed_tower_30f",
    };

    static Setup SeoulSetup()
    {
        Setup city = CitySetup();
        return new Setup
        {
            Def = SeoulRegion(), Palette = city.Palette, Dir = SeoulDir, Gap = 1.0f, Seed = 83,
            // 간판 · 실외기는 건물에 이미 있음 → 벽 꾸밈(간판 · 실외기 · 계량기)은 끄고 물자국 · 맨홀만
            Style = new LookDevRealDressing.Style
            {
                AcHeights = new float[0], WallParts = false, Downpipes = false, Manholes = new[] { -6f, 30f }, ManholeZ = 7.5f,
                Stains = 4, Spots = 2, Oil = 2, LeakChance = 0.08f,
            },
        };
    }

    static LookDevRealBuildings.Region SeoulRegion()
    {
        Color aluC = new Color(0.8f, 0.81f, 0.82f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "dmet", LookDevRealMaterials.Photo("Seoul_DarkMetal", "green_metal_rust", new Color32(44, 45, 48, 255), 0.2f) },
            { "alu", Metal(LookDevRealMaterials.Photo("Seoul_Alu", "metal_plate_02", new Color32(196, 198, 200, 255), 0.2f)) },
            { "sill", LookDevRealMaterials.Photo("Seoul_Sill", "concrete_floor_01", new Color32(206, 204, 198, 255), 0.3f) },
            { "white", Faint(LookDevRealMaterials.Photo("Seoul_White", "white_plaster_02", new Color32(232, 230, 225, 255), 0.25f)) },
            { "wgrey", LookDevRealMaterials.Photo("Seoul_WarmGrey", "large_grey_tiles", new Color32(156, 148, 138, 255), 0.25f) },
            { "beige", LookDevRealMaterials.Photo("Seoul_Beige", "rectangular_facade_tiles", new Color32(212, 198, 172, 255), 0.3f) },
            { "brick", LookDevRealMaterials.Photo("Seoul_Brick", "red_brick_03", new Color32(140, 74, 56, 255), 0.3f) },
            { "conc", LookDevRealMaterials.Photo("Seoul_Concrete", "concrete_panels", new Color32(164, 162, 156, 255), 0.4f) },
            { "granite", LookDevRealMaterials.Photo("Seoul_Granite", "large_grey_tiles", new Color32(52, 52, 54, 255), 0.1f) },
            { "roofg", LookDevRealMaterials.Photo("Seoul_RoofGreen", "concrete_floor_01", new Color32(82, 140, 96, 255), 0f) },   // 서울 옥상 녹색 우레탄
            { "louver", LookDevRealMaterials.Photo("Seoul_Louver", "painted_metal_shutter", new Color32(214, 214, 210, 255), 0.2f) },
            { "awning", LookDevRealMaterials.Photo("Seoul_Awning", "denim_fabric_04", new Color32(52, 94, 146, 255), 0f) },
            { "shutter", LookDevRealMaterials.Photo("Seoul_Shutter", "painted_metal_shutter", new Color32(178, 180, 178, 255), 0.3f) },
            { "sframe", LookDevRealMaterials.Photo("Seoul_SignFrame", "painted_metal_shutter", new Color32(240, 240, 238, 255), 0f) },
            { "wood", LookDevRealMaterials.Photo("Seoul_Wood", "brown_planks_03", new Color32(140, 98, 66, 255), 0f) },
            { "sign", SeoulSignMaterial() },
            { "rail", LookDevRealMaterials.Glass("Seoul_RailGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.06f, 0.09f, 0.1f));
                    m.SetFloat("_InteriorLight", 0.45f);
                    m.SetFloat("_LitChance", 0f);
                    m.SetFloat("_BlindChance", 0f);
                    m.SetFloat("_FurnitureChance", 0f);
                    m.SetFloat("_RoomDepth", 1.5f);
                    m.SetVector("_Pane", new Vector4(1.2f, 0f, 0.03f, 0.03f));
                    m.SetColor("_MullionColor", aluC);
                }) },
            { "apt", LookDevRealMaterials.Glass("Seoul_AptWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.05f, 0.055f));
                    m.SetFloat("_Dirt", 0.08f);
                    m.SetVector("_RoomSize", new Vector4(4.6f, 2.9f, 0f, -0.45f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetColor("_WallColor", new Color(0.86f, 0.84f, 0.8f));
                    m.SetColor("_FloorColor", new Color(0.55f, 0.44f, 0.34f));
                    m.SetColor("_BlindColor", new Color(0.92f, 0.9f, 0.86f));   // 거실 커튼
                    m.SetFloat("_BlindChance", 0.4f);
                    m.SetFloat("_BlindSlat", 0.4f);
                    m.SetFloat("_LitChance", 0.2f);
                    m.SetColor("_LitColor", new Color(0.6f, 0.52f, 0.4f));
                    m.SetFloat("_InteriorLight", 0.45f);
                    m.SetFloat("_FurnitureChance", 0.7f);
                    m.SetVector("_Pane", new Vector4(1.15f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", aluC);
                }) },
            { "offg", LookDevRealMaterials.Glass("Seoul_OfficeGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.065f, 0.06f));    // 녹회색(밀레니엄 파랑과 구분)
                    m.SetFloat("_Metallic", 0.2f);
                    m.SetColor("_GlassTint", new Color(0.72f, 0.82f, 0.78f));
                    m.SetFloat("_Dirt", 0.12f);
                    m.SetVector("_RoomSize", new Vector4(4f, 3.3f, 0f, -0.8f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetFloat("_BlindChance", 0.5f);
                    m.SetColor("_BlindColor", new Color(0.86f, 0.86f, 0.84f));
                    m.SetFloat("_LitChance", 0.3f);
                    m.SetFloat("_InteriorLight", 0.45f);
                    m.SetColor("_LitColor", new Color(0.66f, 0.68f, 0.66f));
                    m.SetVector("_Pane", new Vector4(1.2f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", aluC);
                }) },
            { "shopw", LookDevRealMaterials.Glass("Seoul_ShopWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.04f));
                    m.SetFloat("_Dirt", 0.1f);
                    m.SetVector("_RoomSize", new Vector4(5f, 3.2f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_LitChance", 0.9f);
                    m.SetFloat("_InteriorLight", 0.5f);
                    m.SetColor("_LitColor", new Color(0.62f, 0.62f, 0.58f));      // 가게 = 흰 형광등
                    m.SetColor("_WallColor", new Color(0.86f, 0.86f, 0.84f));
                    m.SetColor("_FloorColor", new Color(0.62f, 0.6f, 0.56f));
                    m.SetColor("_FurnitureColor", new Color(0.5f, 0.5f, 0.5f));
                    m.SetFloat("_FurnitureChance", 0.9f);
                    m.SetFloat("_BlindChance", 0f);
                    m.SetVector("_Pane", new Vector4(1.4f, 0f, 0.06f, 0.05f));
                    m.SetColor("_MullionColor", new Color(0.18f, 0.18f, 0.19f));
                }) },
        };

        return new LookDevRealBuildings.Region
        {
            Name = "Seoul",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_seoul_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "진한 금속", "dmet" }, { "알루미늄", "alu" }, { "창턱 · 보", "sill" }, { "흰 도장 벽", "white" }, { "웜그레이 석재", "wgrey" },
                { "베이지 타일", "beige" }, { "붉은 벽돌", "brick" }, { "노출 콘크리트", "conc" }, { "검은 화강석", "granite" },
                { "유리 난간", "rail" }, { "아파트 창", "apt" }, { "오피스 유리", "offg" }, { "쇼윈도", "shopw" },
                { "옥상 방수 바닥", "roofg" }, { "실외기 루버", "louver" }, { "차양 천", "awning" }, { "셔터", "shutter" },
                { "흰 간판 테", "sframe" }, { "목재 루버", "wood" }, { "가로 간판", "sign" }, { "세로 간판", "sign" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "rail", "apt", "offg", "shopw" },
            KeepUvSlots = new HashSet<string> { "sign" },
            FrontSlots = new HashSet<string>(),   // 11종 모두 정면 = Blender −y → 가져오면 +z
            FrontFallback = Vector3.forward,
        };
    }

    // 간판 재질: 시트 그림(4096) 그대로 · UV = 시트 좌표(0 ~ 1) → 칸 크기 1 = 시트 한 장 · 살짝 빛남
    static Material SeoulSignMaterial()
    {
        if(System.IO.File.Exists(SeoulSignTex) == false || System.IO.File.GetLastWriteTimeUtc(SeoulSignSheet) > System.IO.File.GetLastWriteTimeUtc(SeoulSignTex))
        {
            System.IO.File.Copy(SeoulSignSheet, SeoulSignTex, true);
            AssetDatabase.ImportAsset(SeoulSignTex, ImportAssetOptions.ForceSynchronousImport);
        }

        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(SeoulSignTex);
        if(ti.maxTextureSize != 4096 || ti.wrapMode != TextureWrapMode.Clamp || ti.anisoLevel != 8)
        {
            ti.maxTextureSize = 4096;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.anisoLevel = 8;
            ti.SaveAndReimport();
        }

        Material m = LookDevRealMaterials.Custom("Seoul_Sign", SeoulSignTex, SeoulSignTex, SeoulSignTex, 1f, Color.white);   // 노멀 · 마스크는 아래에서 비움
        m.DisableKeyword("_NORMALMAP");
        m.SetTexture("_BumpMap", null);
        m.SetTexture("_MaskMap", null);
        m.SetFloat("_OcclusionStrength", 0f);
        m.SetFloat("_Smoothness", 0.55f);
        m.SetFloat("_UseEmission", 1f);
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SeoulSignTex));
        m.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
        m.SetFloat("_Cull", 0f);   // 세로 돌출 간판은 얇은 판 — 양면
        return m;
    }
}
