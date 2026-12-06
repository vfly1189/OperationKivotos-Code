using System.Collections.Generic;
using UnityEngine;

// 게헨나 학원 학교 7채(Trim/School, skit.py) → 사진 재질 (12-07)
//  · 형태는 그대로(유저 결정): 본관 = 흰 석조 바로크 + 청회색 지붕(나무위키 캠퍼스 톤), 나머지 6채 = 붉은 벽돌
//  · 띠표 = trim_school_raw.png.bands.txt(16띠) → 슬롯. 단색 슬롯 없이 전부 사진 재질(게헨나 단색 교체와 같은 원칙)
//  · 세트 = RealStreet_School (2000, 0, −1400): 앞줄 본관 한 채 · 건너편 줄 나머지(줄이 찰 때까지), 바닥 · 소품은 게헨나와 같음
//  쉽게 말하면: 게헨나 거리와 같은 재료 견본표로 학교 건물들을 다시 칠한 것
public static partial class LookDevRealStreet
{
    static Setup SchoolSetup()
    {
        return new Setup
        {
            Def = SchoolRegion(), Palette = GehennaPalette(), Dir = "Assets/Map/World/Trim/School", Gap = 6f, Repeat = false,
            Front = new[] { "school_07_main" },
            Far = new[] { "school_02_chapel", "school_04_hall", "school_01_dorm", "school_03_tower", "school_05_cafe", "school_06_stand" },
            Style = LookDevRealDressing.School, Seed = 31,
        };
    }

    static LookDevRealBuildings.Region SchoolRegion()
    {
        Color black = new Color(0.07f, 0.07f, 0.075f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", WhiteStone },
            { "gold", Metal(LookDevRealMaterials.Photo("Sch_Gold", "metal_plate_02", new Color32(186, 146, 76, 255), 0.3f, 1f)) },
            { "iron", LookDevRealMaterials.Photo("Sch_Iron", "green_metal_rust", new Color32(30, 31, 33, 255), 0.3f, 1f) },
            { "timber", LookDevRealMaterials.Photo("Sch_Timber", "black_painted_planks", new Color32(40, 38, 38, 255), 0.3f, 1f) },
            { "red_paint", LookDevRealMaterials.Photo("Sch_RedPaint", "white_plaster_02", new Color32(150, 48, 44, 255), 0.3f, 1f) },
            { "cornice_white", LookDevRealMaterials.Photo("Sch_CorniceWhite", "white_plaster_02", new Color32(226, 222, 212, 255), 0.4f, 1f) },
            { "cornice_dark", LookDevRealMaterials.Photo("Sch_CorniceDark", "concrete_floor_01", new Color32(92, 90, 88, 255), 0.4f, 1f) },
            { "lintel", LookDevRealMaterials.Photo("Sch_Lintel", "red_brick_03", new Color32(128, 62, 50, 255), 0.5f, 1f) },
            { "stone_dark", LookDevRealMaterials.Photo("Sch_StoneDark", "stone_brick_wall_001", new Color32(96, 94, 92, 255), 0.5f, 1f) },
            { "stone_white", WhiteStone },
            { "slate", LookDevRealMaterials.Photo("Sch_Slate", "roof_slates_03", new Color32(82, 90, 104, 255), 0.2f, 1f) },   // 청회색
            { "awning", LookDevRealMaterials.Photo("Sch_Awning", "denim_fabric_04", new Color32(150, 40, 40, 255), 0f, 1f) },
            { "seat", LookDevRealMaterials.Photo("Sch_Seat", "painted_metal_shutter", new Color32(140, 40, 38, 255), 0.3f, 1f) },
            { "brick", LookDevRealMaterials.Photo("Sch_Brick", "red_brick_03", new Color32(132, 66, 54, 255), 0.5f, 1f) },
            { "window", LookDevRealMaterials.Glass("Sch_Window", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.045f));
                    m.SetVector("_RoomSize", new Vector4(3.5f, 3f, 0f, -0.9f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetColor("_WallColor", new Color(0.82f, 0.78f, 0.7f));
                    m.SetColor("_FloorColor", new Color(0.38f, 0.26f, 0.18f));
                    m.SetColor("_BlindColor", new Color(0.8f, 0.74f, 0.64f));
                    m.SetFloat("_BlindChance", 0.45f);
                    m.SetFloat("_BlindSlat", 0.12f);
                    m.SetColor("_LitColor", new Color(0.65f, 0.52f, 0.34f));
                    m.SetVector("_Pane", new Vector4(0.6f, 0.8f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", black);
                    m.SetFloat("_MullionMetal", 0.4f);
                }) },
            { "curtain", LookDevRealMaterials.Glass("Sch_Curtain", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.05f, 0.06f));
                    m.SetVector("_RoomSize", new Vector4(4f, 4.2f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_BlindChance", 0.3f);
                    m.SetVector("_Pane", new Vector4(0.5f, 0f, 0.04f, 0.04f));
                    m.SetColor("_MullionColor", black);
                    m.SetFloat("_MullionMetal", 0.5f);
                }) },
            { "shop", LookDevRealMaterials.Glass("Sch_ShopWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.04f));
                    m.SetVector("_RoomSize", new Vector4(5f, 3.4f, 0f, -0.3f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_LitChance", 0.85f);
                    m.SetFloat("_InteriorLight", 0.32f);
                    m.SetColor("_LitColor", new Color(0.42f, 0.34f, 0.22f));
                    m.SetColor("_GlassTint", new Color(0.85f, 0.88f, 0.88f));
                    m.SetColor("_WallColor", new Color(0.6f, 0.53f, 0.45f));
                    m.SetColor("_FloorColor", new Color(0.3f, 0.22f, 0.16f));
                    m.SetColor("_FurnitureColor", new Color(0.26f, 0.17f, 0.12f));
                    m.SetFloat("_FurnitureChance", 0.9f);
                    m.SetFloat("_BlindChance", 0f);
                    m.SetVector("_Pane", new Vector4(1f, 0f, 0.06f, 0.05f));
                    m.SetColor("_MullionColor", black);
                }) },
        };
        return new LookDevRealBuildings.Region
        {
            Name = "School",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_school_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "금색 장식", "gold" }, { "검정 철물", "iron" }, { "검정 각재", "timber" }, { "붉은 도장", "red_paint" },
                { "흰 처마 몰딩 (덴틸)", "cornice_white" }, { "회흑 몰딩", "cornice_dark" }, { "세운 벽돌 (인방)", "lintel" },
                { "회흑 마름돌", "stone_dark" }, { "흰 마름돌", "stone_white" }, { "검정 슬레이트", "slate" },
                { "창 유리", "window" }, { "커튼월 유리", "curtain" }, { "쇼윈도 유리", "shop" }, { "차양 천", "awning" },
                { "관중석 좌석 줄", "seat" }, { "붉은 벽돌", "brick" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "window", "curtain", "shop" },
            FrontSlots = new HashSet<string> { "shop", "awning" },   // 매점만 있음 — 나머지는 FrontFallback
            FrontFallback = Vector3.forward,
        };
    }

    // 본관 흰 마름돌(나무위키 캠퍼스의 흰 석조) — 회색 마름돌 사진을 밝게 옮김
    static Material WhiteStone => LookDevRealMaterials.Photo("Sch_StoneWhite", "stone_brick_wall_001", new Color32(222, 218, 208, 255), 0.5f, 1f);
}
