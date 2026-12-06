using System.Collections.Generic;
using UnityEngine;

// 파괴된 도시 랜드마크 4종 (12-07) — bld_ruin_mark.py L1 ~ L4 · 시트 = trim_ruin_mark_raw(19띠)
//  · 유저 결정: 톤 = 폐허 + AI 침식 · 침식 색 = 차가운 청록(시안) · 침식 모양 = 각진 결정 · 본관 자리 = AI 본체 데이터센터(검은 무광 패널)
//    · 랜드마크 = 기울어진 고층 타워 · 방어선 전진 기지 · 버려진 지하철 입구 · 일반 10종 = 기존 RealStreet_Ruin 그대로
//  · 세트 = RealStreet_RuinMark (4100, 0, −1400): 바닥 · 소품 = 파괴된 도시 거리(RuinGround · RuinProps)와 같음
//  · 재질: 폐허 쪽(콘크리트 · 금속 · 천)은 사진 재질 + 그을음(Grimy), AI 쪽(빛 줄 · 결정)만 빛나는 단색(Emissive) — '새것'은 AI 뿐이라는 대비
//    · 오피스 창은 파괴된 도시 거리의 깨진 유리 재질을 그대로 씀
//  · 지하철 입구는 계단이 땅 아래 6 m 까지 내려감 → 자리가 정해진 뒤 그 발자국만큼 바닥을 비우고(GroundHole), 건물이 만든 데크가 바닥을 대신함
//  쉽게 말하면: 그을린 회색 폐허 위에 검은 상자와 시안 결정만 또렷하게 빛나도록 재료를 나눠 칠한 세트
public static partial class LookDevRealStreet
{
    const string RuinMarkDir = "Assets/Map/World/Trim/RuinMark";

    static Setup RuinMarkSetup()
    {
        Setup ruin = RuinSetup();   // 바닥 · 소품 · 꾸밈 규칙 · 깨진 유리 재질을 같이 씀
        LookDevRealDressing.Style style = ruin.Style;
        style.AcHeights = new float[0];   // 창 없는 본체 · 컨테이너에 실외기 · 간판이 붙지 않게
        style.WallParts = false;
        return new Setup
        {
            Def = RuinMarkRegion(ruin.Def.Slots["office"]), Palette = ruin.Palette, Dir = RuinMarkDir, Gap = 8f, Seed = 101,
            Repeat = false, RowEnd = 130f, GroundHole = "ruin_L4_subway_entrance",
            // 앞줄 = 본체(냉각탑 · 앞마당 포함 약 97 m) + 지하철 입구 / 건너편 = 기울어진 타워 + 전진 기지
            Front = new[] { "ruin_L1_ai_datacenter", "ruin_L4_subway_entrance" },
            Far = new[] { "ruin_L2_tilted_tower", "ruin_L3_outpost" },
            Style = style,
        };
    }

    static LookDevRealBuildings.Region RuinMarkRegion(Material brokenOffice)
    {
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "dmet", LookDevRealMaterials.Photo("RuinM_DarkMetal", "green_metal_rust", new Color32(48, 42, 38, 255), 0.6f) },
            { "alu", Metal(LookDevRealMaterials.Photo("RuinM_Alu", "metal_plate_02", new Color32(120, 120, 116, 255), 0.6f)) },
            { "conc", Grimy(LookDevRealMaterials.Photo("RuinM_Conc", "concrete_floor_01", new Color32(132, 126, 116, 255), 1f)) },
            { "bpanel", LookDevRealMaterials.Photo("RuinM_BlackPanel", "metal_plate_02", new Color32(30, 32, 36, 255), 0.15f, 0.2f) },   // 검은 무광 패널(본체)
            { "glow", LookDevRealMaterials.Emissive("RuinM_Glow", new Color(0.3f, 0.85f, 0.95f), new Color(0.25f, 1.6f, 2.2f)) },
            { "rack", LookDevRealMaterials.Photo("RuinM_Rack", "painted_metal_shutter", new Color32(38, 40, 44, 255), 0.3f) },
            { "cable", LookDevRealMaterials.Photo("RuinM_Cable", "green_metal_rust", new Color32(22, 22, 24, 255), 0.2f, 0.2f) },
            { "crystal", LookDevRealMaterials.Emissive("RuinM_Crystal", new Color(0.55f, 0.95f, 1f), new Color(0.3f, 1.3f, 1.7f)) },
            { "office", brokenOffice },
            { "rawc", Grimy(LookDevRealMaterials.Photo("RuinM_RawConcrete", "concrete_panels", new Color32(128, 122, 112, 255), 1f)) },
            { "cont", LookDevRealMaterials.Photo("RuinM_Container", "corrugated_iron_02", new Color32(140, 76, 46, 255), 0.6f, 0.6f) },
            { "cont2", LookDevRealMaterials.Photo("RuinM_Container2", "corrugated_iron_02", new Color32(76, 98, 118, 255), 0.6f, 0.6f) },
            { "sand", LookDevRealMaterials.Photo("RuinM_Sandbag", "denim_fabric_04", new Color32(150, 134, 100, 255), 0.3f) },
            { "tent", LookDevRealMaterials.Photo("RuinM_Tent", "denim_fabric_04", new Color32(92, 96, 70, 255), 0.3f) },
            { "stile", Grimy(LookDevRealMaterials.Photo("RuinM_SubwayTile", "rectangular_facade_tiles", new Color32(196, 194, 186, 255), 0.6f)) },
            { "ssign", LookDevRealMaterials.Photo("RuinM_SubwaySign", "black_painted_planks", new Color32(40, 84, 140, 255), 0.4f) },
            { "haz", LookDevRealMaterials.Photo("RuinM_Hazard", "painted_metal_shutter", new Color32(196, 160, 40, 255), 0.5f) },
            { "steel", LookDevRealMaterials.Photo("RuinM_Steel", "metal_plate_02", new Color32(92, 94, 92, 255), 0.6f) },
            { "deck", LookDevRealMaterials.Photo("RuinM_Deck", "square_concrete_pavers", new Color32(120, 112, 100, 255), 0f) },   // = 거리 보도(Ruin_Walk)와 같은 색
        };

        // 부서진 면 · 한 겹 유리 · 결정 사이로 안이 보임 → 전부 양면(파괴된 도시 거리와 같음)
        foreach(Material m in slots.Values)
        {
            m.SetFloat("_Cull", 0f);
        }

        return new LookDevRealBuildings.Region
        {
            Name = "RuinMark",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_ruin_mark_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "진한 금속", "dmet" }, { "알루미늄", "alu" }, { "콘크리트 창턱", "conc" }, { "검은 패널", "bpanel" }, { "시안 빛 줄", "glow" },
                { "서버 랙", "rack" }, { "케이블", "cable" }, { "시안 결정", "crystal" }, { "오피스 창", "office" }, { "노출 콘크리트", "rawc" },
                { "컨테이너", "cont" }, { "컨테이너 2", "cont2" }, { "모래주머니", "sand" }, { "천막", "tent" }, { "지하철 타일", "stile" },
                { "지하철 표지", "ssign" }, { "경고 노랑", "haz" }, { "철판", "steel" }, { "바닥판", "deck" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "office" },
            FrontSlots = new HashSet<string>(),   // 네 채 모두 rkit 정면(Blender −y) = 가져오면 +z → 정면 찾기 없이 FrontFallback
            FrontFallback = Vector3.forward,
        };
    }

    // 놓인 건물 하나의 발자국(세트 좌표 x · z) — 바닥 구멍
    static Rect Footprint(Transform set, string name)
    {
        foreach((GameObject go, bool _, LookDevRealBuildings.Collapse _) in _placed)
        {
            if(go.name != name)
            {
                continue;
            }

            Bounds b = go.GetComponent<MeshRenderer>().bounds;
            Vector3 lo = set.InverseTransformPoint(b.min);
            Vector3 hi = set.InverseTransformPoint(b.max);
            return Rect.MinMaxRect(Mathf.Min(lo.x, hi.x), Mathf.Min(lo.z, hi.z), Mathf.Max(lo.x, hi.x), Mathf.Max(lo.z, hi.z));
        }

        return default;
    }
}
