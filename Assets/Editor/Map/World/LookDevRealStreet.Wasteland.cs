using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 사실풍 거리 — 아비도스 · 파괴된 도시 (12-06)
//  둘 다 시가지 건물(Trim/City, 시가지 트림 띠) 형태를 빌리고 재질 · 꾸밈만 다르게
//  · 아비도스 = 모래에 잠긴 시가지: 햇볕에 바랜 재질 + 모래 언덕 메시(벽 쪽으로 쌓이고 길을 끊는 큰 둔덕)
//      + 모래 덮임 셰이더(KivotosSandArea: 벽 아래 · 턱 위 모래) + 전신주 · 전선 · 묻힌 차
//  · 파괴된 도시 = 같은 건물을 무너뜨림(위쪽 삼각형을 들쭉날쭉한 선으로 지움) + 깨진 유리 + 그을음 · 금 · 탄 자국
//      + 잔해 더미 · 불탄 차 · 방호벽 · 기울어진 타워
//  쉽게 말하면: 같은 시가지 건물을, 한쪽은 모래에 파묻고 한쪽은 부숴서 두 지역을 만든다
public static partial class LookDevRealStreet
{
    // 시가지 트림 띠(trim_city_raw.png.bands.txt) → 슬롯. 두 지역 공용 띠표
    static LookDevRealBuildings.Region CityRegion(string name, Dictionary<string, Material> slots)
    {
        LookDevRealBuildings.Region def = new LookDevRealBuildings.Region
        {
            Name = name,
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_city_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "파랑 포인트 띠", "accent" }, { "진한 금속", "dark_metal" }, { "알루미늄", "alu" }, { "배관 두 줄 (홈통 · 가스관)", "pipe" },
                { "환기 루버", "louver" }, { "처마 몰딩 (계단 단면)", "cornice" }, { "창턱 · 보 (콘크리트)", "sill" }, { "셔터", "shutter" },
                { "차양 (천 · 줄무늬)", "awning" }, { "1층 쇼윈도 + 간판", "shop" }, { "간판 줄", "sign" },
                { "주택 창 (미닫이 · 방범창)", "res" }, { "오피스 창 (깊은 창 · 가로살)", "office" },
                { "노출 콘크리트 패널", "panel" }, { "회색 모자이크 타일", "mosaic" }, { "베이지 타일 (상가 주택 벽)", "tile" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "shop", "res", "office" },
            FrontSlots = new HashSet<string> { "shop", "shutter", "awning" },
            MergeByPosition = new HashSet<string> { "shop" },   // 쇼윈도는 진열대 줄마다 잘라 붙여 UV 가 끊김 → 위치로 한 면
        };
        def.Overrides.Add((1.69f, 1.84f, "간판 줄"));   // 쇼윈도 띠 맨 위 파랑 간판 줄(ckit SIGN_V) — 유리가 아니라 간판 판
        return def;
    }

    static readonly string[] CityLow = { "city_10_store_1f", "city_01_shophouse_3f", "city_02_villa_4f", "city_10_store_2f", "city_03_neighborhood_5f", "city_01_shophouse_5f", "city_05_corner_6f" };
    static readonly string[] CityLowFar = { "city_02_villa_5f", "city_04_zakkyo_7f", "city_03_neighborhood_8f", "city_10_store_2f", "city_09_apartment_10f" };
    static readonly string[] CityHigh = { "city_06_concrete_office_8f", "city_01_shophouse_5f", "city_09_apartment_10f", "city_04_zakkyo_7f", "city_05_corner_6f", "city_08_mixed_use_14f" };
    static readonly string[] CityHighFar = { "city_06_concrete_office_12f", "city_07_glass_tower_16f", "city_09_apartment_15f", "city_03_neighborhood_8f", "city_08_mixed_use_20f" };

    // ═════════════════════ 아비도스 ═════════════════════
    static Setup AbydosSetup()
    {
        Color alu = new Color(0.62f, 0.63f, 0.62f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", LookDevRealMaterials.Photo("Aby_Tile", "red_brick_03", new Color32(206, 178, 140, 255)) },
            { "accent", LookDevRealMaterials.Plain("Aby_FadedTeal", new Color(0.38f, 0.5f, 0.54f), 0.3f) },
            { "dark_metal", LookDevRealMaterials.Plain("Aby_DarkMetal", new Color(0.22f, 0.21f, 0.2f), 0.35f, 0.5f) },
            { "alu", LookDevRealMaterials.Plain("Aby_Alu", alu, 0.45f, 0.7f) },
            { "pipe", LookDevRealMaterials.Plain("Aby_Pipe", new Color(0.6f, 0.58f, 0.54f), 0.3f) },
            { "louver", LookDevRealMaterials.Photo("Aby_Louver", "painted_metal_shutter", new Color32(158, 152, 140, 255)) },
            { "cornice", LookDevRealMaterials.Photo("Aby_Cornice", "concrete_floor_01", new Color32(190, 182, 166, 255)) },
            { "sill", LookDevRealMaterials.Photo("Aby_Sill", "concrete_floor_01", new Color32(182, 174, 160, 255)) },
            { "shutter", LookDevRealMaterials.Photo("Aby_Shutter", "painted_metal_shutter", new Color32(168, 162, 150, 255)) },
            { "awning", LookDevRealMaterials.Photo("Aby_Awning", "denim_fabric_04", new Color32(160, 100, 70, 255), 0f) },   // 바랜 주황 천
            { "sign", LookDevRealMaterials.Plain("Aby_SignStrip", new Color(0.34f, 0.46f, 0.55f), 0.35f) },
            { "shop", LookDevRealMaterials.Glass("Aby_ShopWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.08f, 0.075f, 0.07f));   // 먼지 낀 유리 — 겉이 조금 밝음
                    m.SetFloat("_Dirt", 0.7f);
                    m.SetVector("_RoomSize", new Vector4(5f, 3.6f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_LitChance", 0.3f);
                    m.SetFloat("_InteriorLight", 0.32f);
                    m.SetColor("_LitColor", new Color(0.4f, 0.34f, 0.24f));
                    m.SetColor("_WallColor", new Color(0.62f, 0.56f, 0.48f));
                    m.SetColor("_FloorColor", new Color(0.4f, 0.34f, 0.26f));
                    m.SetColor("_FurnitureColor", new Color(0.3f, 0.26f, 0.22f));
                    m.SetFloat("_FurnitureChance", 0.8f);
                    m.SetFloat("_BlindChance", 0.15f);
                    m.SetVector("_Pane", new Vector4(1.0f, 0f, 0.06f, 0.05f));
                    m.SetColor("_MullionColor", new Color(0.22f, 0.21f, 0.2f));
                }) },
            { "res", LookDevRealMaterials.Glass("Aby_ResWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.065f));
                    m.SetFloat("_Dirt", 0.6f);
                    m.SetVector("_RoomSize", new Vector4(3.5f, 2.8f, 0f, -0.9f));
                    m.SetFloat("_RoomDepth", 4f);
                    m.SetColor("_WallColor", new Color(0.78f, 0.72f, 0.62f));
                    m.SetColor("_FloorColor", new Color(0.42f, 0.34f, 0.26f));
                    m.SetColor("_BlindColor", new Color(0.86f, 0.8f, 0.68f));   // 커튼(크림)
                    m.SetFloat("_BlindChance", 0.55f);
                    m.SetFloat("_BlindSlat", 0.35f);
                    m.SetFloat("_LitChance", 0.12f);
                    m.SetColor("_LitColor", new Color(0.5f, 0.4f, 0.28f));
                    m.SetFloat("_InteriorLight", 0.42f);
                    m.SetVector("_Pane", new Vector4(0.95f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", alu);
                }) },
            { "office", LookDevRealMaterials.Glass("Aby_OfficeWindow", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.065f));
                    m.SetFloat("_Dirt", 0.55f);
                    m.SetVector("_RoomSize", new Vector4(4f, 3.1f, 0f, -0.8f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetFloat("_BlindChance", 0.5f);
                    m.SetColor("_BlindColor", new Color(0.8f, 0.78f, 0.72f));
                    m.SetFloat("_LitChance", 0.1f);
                    m.SetFloat("_InteriorLight", 0.4f);
                    m.SetVector("_Pane", new Vector4(0.9f, 0f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", alu);
                }) },
            { "panel", LookDevRealMaterials.Photo("Aby_Panel", "concrete_floor_01", new Color32(186, 178, 164, 255)) },
            { "mosaic", SmallTiles(LookDevRealMaterials.Photo("Aby_Mosaic", "large_grey_tiles", new Color32(164, 160, 150, 255))) },
            { "tile", LookDevRealMaterials.Photo("Aby_Tile", "red_brick_03", new Color32(206, 178, 140, 255)) },
        };
        Setup setup = new Setup
        {
            Def = CityRegion("Abydos", slots), Palette = AbydosPalette(), Dir = "Assets/Map/World/Trim/City", Gap = 0.6f,
            Front = CityLow, Far = CityLowFar, Seed = 31,
            Style = new LookDevRealDressing.Style
            {
                AcHeights = new[] { 4.9f, 8.0f, 11.1f }, SignY = 4.4f, SignW = 0.25f, SignH = 2.2f, SignModern = true, SignOnGlass = false,
                Downpipes = true, Manholes = new[] { -6f }, ManholeZ = 7.5f, Stains = 8, Spots = 3, Oil = 3, LeakChance = 0.25f, SandPatches = 26,
            },
        };
        // 건물마다 외벽 타일 색 돌려 쓰기 — 베이지 · 분홍 베이지 · 바랜 흰 타일
        setup.Variants["tile"] = new[]
        {
            slots["tile"],
            LookDevRealMaterials.Photo("Aby_TilePink", "red_brick_03", new Color32(206, 166, 142, 255)),
            LookDevRealMaterials.Photo("Aby_TileWhite", "red_brick_03", new Color32(214, 204, 184, 255)),
        };
        return setup;
    }

    static Material SmallTiles(Material m)
    {
        m.SetFloat("_TileSize", 0.9f);   // 큰 바닥 타일 사진을 1/3 로 줄여 외벽 모자이크처럼
        return m;
    }

    static LookDevRealKit.Palette AbydosPalette()
    {
        return new LookDevRealKit.Palette
        {
            Pole = LookDevRealMaterials.Plain("AbyKit_Galv", new Color(0.56f, 0.57f, 0.55f), 0.45f, 0.6f),
            Steel = LookDevRealMaterials.Plain("AbyKit_Galv", new Color(0.56f, 0.57f, 0.55f), 0.45f, 0.6f),
            Lamp = LookDevRealMaterials.Plain("AbyKit_LampOff", new Color(0.85f, 0.84f, 0.8f), 0.6f),
            Bollard = LookDevRealMaterials.Plain("AbyKit_Bollard", new Color(0.7f, 0.66f, 0.2f), 0.35f),
            Accent = LookDevRealMaterials.Plain("AbyKit_Orange", new Color(0.82f, 0.38f, 0.14f), 0.35f),
            Wood = LookDevRealMaterials.Photo("AbyKit_Wood", "brown_planks_03", new Color32(142, 120, 94, 255), 0.3f),
            Concrete = LookDevRealMaterials.Photo("AbyKit_Concrete", "concrete_floor_01", new Color32(178, 172, 160, 255)),
            Leaf = LookDevRealMaterials.Plain("AbyKit_DryLeaf", new Color(0.34f, 0.33f, 0.18f), 0.2f, 0f, 1f, 0f),
            Flower = null,
            Paint = LookDevRealMaterials.Plain("AbyKit_Cream", new Color(0.8f, 0.76f, 0.66f), 0.4f),
            Screen = LookDevRealMaterials.Emissive("AbyKit_VendScreen", new Color(0.5f, 0.5f, 0.46f), new Color(0.3f, 0.3f, 0.26f)),
            Dark = LookDevRealMaterials.Plain("Kit_Dark", new Color(0.06f, 0.065f, 0.07f), 0.4f),
            Sign = LookDevRealMaterials.Plain("AbyKit_SignBlue", new Color(0.3f, 0.44f, 0.56f), 0.4f),
            Unit = LookDevRealMaterials.Plain("AbyKit_Unit", new Color(0.78f, 0.76f, 0.7f), 0.4f),
            SignFace = LookDevRealMaterials.Plain("AbyKit_SignFace", new Color(0.82f, 0.78f, 0.66f), 0.45f),
        };
    }

    // 모래 언덕 높이(m, 바닥 위) — 앞줄 · 건너편 벽에 쌓인 모래 + 길을 끊는 큰 둔덕 둘 + 바람 줄무늬
    static float DuneHeight(float x, float z)
    {
        float n1 = Mathf.PerlinNoise(x * 0.13f + 3.1f, 0.7f);
        float near = (0.15f + 1.7f * n1 * n1) * Mathf.Exp(-Mathf.Max(z, 0f) / 2.0f);
        float n2 = Mathf.PerlinNoise(x * 0.11f + 9.4f, 4.2f);
        float far = (0.15f + 1.5f * n2 * n2) * Mathf.Exp(-Mathf.Max(20.5f - z, 0f) / 2.0f);
        float mound = 1.6f * Mathf.Exp(-Sq((x - 30f) / 10f) - Sq((z - 11f) / 4.5f))
                    + 0.8f * Mathf.Exp(-Sq((x + 34f) / 7f) - Sq((z - 8f) / 3.5f));
        float streak = Mathf.Max(0f, Mathf.PerlinNoise(x * 0.09f + z * 0.18f, z * 0.05f + 1.3f) - 0.55f) * 1.2f;
        float ripple = 0.03f * Mathf.Sin(x * 1.7f + z * 0.6f + 2f * Mathf.PerlinNoise(x * 0.2f, z * 0.2f));
        return near + far + mound + streak + ripple;
    }

    static float Sq(float v) => v * v;

    // 바닥 높이(차도 0 · 보도 = 연석 높이)
    static float GroundBase(float z) => z > 5.1f && z < 14.9f ? 0f : Curb;

    // 아비도스 지면: 바랜 아스팔트 · 보도 + 길 밖은 전부 모래 + 모래 언덕 메시. 돌려줌 = 주인공 발 높이
    static float AbydosGround(LookDevRealKit kit, Transform set)
    {
        PrepareSandTextures();
        Material sand = LookDevRealMaterials.Custom("Aby_Sand", $"{SandDir}/sand_albedo.png", $"{SandDir}/sand_normal.png", $"{SandDir}/sand_mask.png", 4f, Color.white);
        Material road = NoWallSand(LookDevRealMaterials.Photo("Aby_Road", "asphalt_02", new Color32(122, 116, 106, 255), 0f));
        Material walk = NoWallSand(LookDevRealMaterials.Photo("Aby_Walk", "square_concrete_pavers", new Color32(164, 150, 128, 255), 0f));
        Material curb = NoWallSand(LookDevRealMaterials.Photo("Aby_Curb", "concrete_floor_01", new Color32(176, 170, 158, 255), 0f));
        Material paint = NoWallSand(LookDevRealMaterials.Plain("Aby_RoadPaint", new Color(0.78f, 0.74f, 0.62f), 0.3f, 0f, 0.2f, 0f));
        const float x0 = -64f, x1 = 72f;
        kit.Block("Road", set, new Vector3(x0, -0.1f, 5.2f), new Vector3(x1, 0f, 14.8f), road);
        kit.Block("Curb_Near", set, new Vector3(x0, 0f, 5f), new Vector3(x1, Curb, 5.2f), curb);
        kit.Block("Curb_Far", set, new Vector3(x0, 0f, 14.8f), new Vector3(x1, Curb, 15f), curb);
        kit.Block("Walk_Near", set, new Vector3(x0, 0f, -0.6f), new Vector3(x1, Curb, 5f), walk);
        kit.Block("Walk_Far", set, new Vector3(x0, 0f, 15f), new Vector3(x1, Curb, 21f), walk);
        kit.Block("Back_Near", set, new Vector3(x0, 0f, -45f), new Vector3(x1, Curb, -0.6f), sand);
        kit.Block("Back_Far", set, new Vector3(x0, 0f, 21f), new Vector3(x1, Curb, 60f), sand);
        for(float x = x0; x < x1; x += 6f)
        {
            kit.Block("Lane", set, new Vector3(x, 0.002f, 9.92f), new Vector3(x + 3f, 0.006f, 10.08f), paint);
        }

        Dunes(set, sand);
        GameObject area = set.gameObject;
        KivotosSandArea sandArea = area.GetComponent<KivotosSandArea>();
        if(sandArea == null)
        {
            sandArea = area.AddComponent<KivotosSandArea>();
        }

        sandArea.Set(AssetDatabase.LoadAssetAtPath<Texture2D>($"{SandDir}/sand_albedo.png"), AssetDatabase.LoadAssetAtPath<Texture2D>($"{SandDir}/sand_normal.png"),
            0.7f, 0.5f, 0.42f, 2.5f);
        return GroundBase(2.6f) + Mathf.Max(0f, DuneHeight(-2f, 2.6f) - 0.03f);
    }

    static Material NoWallSand(Material m)
    {
        m.SetFloat("_SandWall", 0f);   // 바닥 판은 원점이 바닥이 아님 → 벽 모래 끔, 윗면 얼룩 모래만
        m.SetFloat("_SandTop", 1f);
        return m;
    }

    // 모래 언덕 메시 — 0.5 × 0.35 m 격자 높이장. 높이가 거의 0인 곳은 바닥 아래로 3 cm 숨김
    static void Dunes(Transform set, Material sand)
    {
        const float x0 = -64f, x1 = 72f, z0 = -3f, z1 = 23f, dx = 0.5f, dz = 0.35f;
        int nx = Mathf.RoundToInt((x1 - x0) / dx) + 1;
        int nz = Mathf.RoundToInt((z1 - z0) / dz) + 1;
        Vector3[] v = new Vector3[nx * nz];
        Vector2[] uv = new Vector2[nx * nz];
        for(int j = 0; j < nz; j++)
        {
            for(int i = 0; i < nx; i++)
            {
                float x = x0 + i * dx, z = z0 + j * dz;
                v[j * nx + i] = new Vector3(x, GroundBase(z) + DuneHeight(x, z) - 0.03f, z);
                uv[j * nx + i] = new Vector2(x, z);
            }
        }

        List<int> tris = new List<int>((nx - 1) * (nz - 1) * 6);
        for(int j = 0; j < nz - 1; j++)
        {
            for(int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i;
                tris.AddRange(new[] { a, a + nx, a + nx + 1, a, a + nx + 1, a + 1 });
            }
        }

        Mesh mesh = new Mesh { name = "Dunes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        GameObject go = new GameObject("Dunes", typeof(MeshFilter), typeof(MeshRenderer));   // 에디터 도구의 씬 구성
        go.transform.SetParent(set, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = sand;
    }

    static void PrepareSandTextures()
    {
        TextureImporter normal = (TextureImporter)AssetImporter.GetAtPath($"{SandDir}/sand_normal.png");
        if(normal != null && normal.textureType != TextureImporterType.NormalMap)
        {
            normal.textureType = TextureImporterType.NormalMap;
            normal.SaveAndReimport();
        }

        TextureImporter mask = (TextureImporter)AssetImporter.GetAtPath($"{SandDir}/sand_mask.png");
        if(mask != null && mask.sRGBTexture)
        {
            mask.sRGBTexture = false;
            mask.SaveAndReimport();
        }
    }

    static int AbydosProps(LookDevRealKit kit, LookDevRealKit.Palette p, Transform set)
    {
        int n = 0;
        // 전신주 + 전선(앞 보도 따라) — 묻힌 동네의 상징. 몇 개는 건너편 건물로 전선이 건너감
        Vector3[] prev = null;
        for(float x = -44f; x < 66f; x += 13f)
        {
            if(Mathf.Abs(x + 2f) < 5f)
            {
                continue;   // 주인공 옆(게임 카메라 앞)은 비움 — 전선은 건너 이어짐
            }

            Vector3 at = new Vector3(x, Curb, 4.55f);
            kit.UtilityPole(p, set, at, 0f, Mathf.RoundToInt(x) % 2 == 0);
            Vector3[] pts = LookDevRealKit.WirePoints(at, 0f);
            if(prev != null)
            {
                for(int k = 0; k < pts.Length; k++)
                {
                    kit.Wire(p, set, prev[k], pts[k], 0.45f + 0.05f * k);
                }
            }

            if(Mathf.RoundToInt(x) % 3 == 0)
            {
                kit.Wire(p, set, pts[3], new Vector3(x + 2f, 7.2f, 20.4f), 0.7f);
            }

            prev = pts;
            n += 2;
        }

        kit.Vending(p, set, new Vector3(-6.2f, Curb, 0.45f), 0f);
        kit.Vending(p, set, new Vector3(-5.1f, Curb, 0.45f), 0f);
        kit.Bench(p, set, new Vector3(6f, Curb, 3.6f), 0f);
        kit.SignPost(p, set, new Vector3(14f, Curb, 4.75f), 180f);
        kit.Planter(p, set, new Vector3(-12f, Curb, 3.9f), 0f, 2.4f, 5);
        kit.UtilityBox(p, set, new Vector3(-20f, Curb, 0.45f), 0f);
        kit.TrashBin(p, set, new Vector3(-4.1f, Curb, 0.5f));
        n += 7;

        // 길 막힘: 큰 둔덕 앞 방호벽 + 고깔 · 둔덕에 반쯤 묻힌 차
        for(int i = 0; i < 3; i++)
        {
            kit.JerseyBarrier(p, set, new Vector3(15.5f + i * 2.1f, 0f, 10f + i * 0.3f), 8f * i);
            n++;
        }

        foreach(Vector3 c in new[] { new Vector3(13f, 0f, 7.5f), new Vector3(13.6f, 0f, 12.2f), new Vector3(22.5f, 0f, 6.2f) })
        {
            kit.TrafficCone(p, set, c, c.x > 20f ? 80f : 0f);
            n++;
        }

        Material carPaint = LookDevRealMaterials.Plain("AbyKit_CarPaint", new Color(0.52f, 0.62f, 0.66f), 0.35f, 0.3f);
        GameObject car = kit.CarWreck(p, set, new Vector3(30f, DuneHeight(30f, 9.5f) * 0.45f, 9.5f), 70f, carPaint, false);
        car.transform.localRotation *= Quaternion.Euler(4f, 0f, -6f);
        kit.CarWreck(p, set, new Vector3(-22f, 0f, 13.4f), 92f, LookDevRealMaterials.Plain("AbyKit_CarCream", new Color(0.78f, 0.74f, 0.64f), 0.35f, 0.3f), false);
        return n + 2;
    }

    // ═════════════════════ 파괴된 도시 ═════════════════════
    static Setup RuinSetup()
    {
        Color rust = new Color(0.25f, 0.2f, 0.17f);
        System.Action<Material> burntRoom = m =>
        {
            m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
            m.SetFloat("_Dirt", 0.8f);
            m.SetFloat("_InteriorLight", 0.14f);
            m.SetFloat("_LitChance", 0f);
            m.SetColor("_WallColor", new Color(0.3f, 0.27f, 0.24f));
            m.SetColor("_FloorColor", new Color(0.16f, 0.14f, 0.12f));
            m.SetColor("_CeilColor", new Color(0.22f, 0.2f, 0.18f));
            m.SetColor("_FurnitureColor", new Color(0.1f, 0.09f, 0.08f));
            m.SetFloat("_BlindChance", 0.15f);
            m.SetColor("_BlindColor", new Color(0.4f, 0.37f, 0.32f));
            m.SetColor("_MullionColor", rust);
            m.SetFloat("_MullionMetal", 0.3f);
        };
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", Grimy(LookDevRealMaterials.Photo("Ruin_Tile", "red_brick_03", new Color32(150, 132, 110, 255), 1f)) },
            { "accent", LookDevRealMaterials.Photo("Ruin_PeelBlue", "painted_metal_shutter", new Color32(70, 92, 104, 255)) },
            { "dark_metal", LookDevRealMaterials.Photo("Ruin_Rust", "green_metal_rust", new Color32(62, 46, 36, 255), 0.6f) },
            { "alu", Metal(LookDevRealMaterials.Photo("Ruin_Alu", "metal_plate_02", new Color32(118, 118, 114, 255), 0.6f)) },
            { "pipe", LookDevRealMaterials.Photo("Ruin_Pipe", "green_metal_rust", new Color32(90, 66, 50, 255), 0.6f) },
            { "louver", LookDevRealMaterials.Photo("Ruin_Louver", "painted_metal_shutter", new Color32(96, 94, 90, 255), 1f) },
            { "cornice", Grimy(LookDevRealMaterials.Photo("Ruin_Cornice", "concrete_floor_01", new Color32(126, 118, 106, 255), 1f)) },
            { "sill", Grimy(LookDevRealMaterials.Photo("Ruin_Sill", "concrete_floor_01", new Color32(120, 112, 100, 255), 1f)) },
            { "shutter", LookDevRealMaterials.Photo("Ruin_Shutter", "painted_metal_shutter", new Color32(108, 100, 92, 255), 1f) },
            { "awning", LookDevRealMaterials.Photo("Ruin_Awning", "denim_fabric_04", new Color32(66, 74, 78, 255), 0.6f) },
            { "sign", LookDevRealMaterials.Photo("Ruin_SignBurnt", "painted_metal_shutter", new Color32(42, 46, 50, 255), 0.6f) },
            { "shop", LookDevRealMaterials.Glass("Ruin_ShopWindow", m =>
                {
                    burntRoom(m);
                    m.SetFloat("_Broken", 0.55f);
                    m.SetVector("_RoomSize", new Vector4(5f, 3.6f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetFloat("_FurnitureChance", 0.8f);
                    m.SetVector("_Pane", new Vector4(1.0f, 0f, 0.06f, 0.05f));
                }) },
            { "res", LookDevRealMaterials.Glass("Ruin_ResWindow", m =>
                {
                    burntRoom(m);
                    m.SetFloat("_Broken", 0.32f);
                    m.SetVector("_RoomSize", new Vector4(3.5f, 2.8f, 0f, -0.9f));
                    m.SetFloat("_RoomDepth", 4f);
                    m.SetVector("_Pane", new Vector4(0.95f, 0f, 0.05f, 0.04f));
                }) },
            { "office", LookDevRealMaterials.Glass("Ruin_OfficeWindow", m =>
                {
                    burntRoom(m);
                    m.SetFloat("_Broken", 0.3f);
                    m.SetVector("_RoomSize", new Vector4(4f, 3.1f, 0f, -0.8f));
                    m.SetFloat("_RoomDepth", 5f);
                    m.SetVector("_Pane", new Vector4(0.9f, 0f, 0.05f, 0.04f));
                }) },
            { "panel", Grimy(LookDevRealMaterials.Photo("Ruin_Panel", "concrete_floor_01", new Color32(124, 114, 102, 255), 1f)) },
            { "mosaic", SmallTiles(Grimy(LookDevRealMaterials.Photo("Ruin_Mosaic", "large_grey_tiles", new Color32(120, 120, 116, 255), 1f))) },
            { "tile", Grimy(LookDevRealMaterials.Photo("Ruin_Tile", "red_brick_03", new Color32(150, 132, 110, 255), 1f)) },
            // 무너진 벽 단면 · 철근(LookDevRealBuildings.Ruin.cs) — 단면은 벽보다 조금 밝은 거친 콘크리트(새로 부서진 속살)
            { LookDevRealBuildings.CutSlot, LookDevRealMaterials.Photo("Ruin_CutConcrete", "concrete_floor_01", new Color32(148, 142, 132, 255), 0.6f) },
            { LookDevRealBuildings.RebarSlot, LookDevRealMaterials.Photo("Ruin_Rebar", "green_metal_rust", new Color32(92, 58, 40, 255), 0f) },
        };
        Setup setup = new Setup
        {
            Def = CityRegion("Ruin", slots), Palette = RuinPalette(), Dir = "Assets/Map/World/Trim/City", Gap = 1.2f,
            Front = CityHigh, Far = CityHighFar, Seed = 41,
            Style = new LookDevRealDressing.Style
            {
                AcHeights = new[] { 4.9f, 8.0f, 11.1f }, SignY = 4.4f, SignW = 0.25f, SignH = 2.2f, SignModern = true, SignOnGlass = false,
                Downpipes = true, Manholes = new[] { -20f, 15f }, ManholeZ = 8.2f, Stains = 10, Spots = 4, Oil = 6, LeakChance = 0.3f,
                SootChance = 0.28f, Cracks = 16, Scorches = 7,
            },
            // 앞줄 셋 중 하나 · 건너편 둘 중 하나는 위가 무너짐(남는 높이 · 기운 쪽 · 들쭉날쭉이 자리마다 다름),
            // 나머지는 서 있되 정면에 뜯겨 나간 구멍 1~2개(눈높이에서 보이는 파손)
            Collapse = (i, front) => front
                ? (i % 3 == 1 ? new LookDevRealBuildings.Collapse { Keep = 0.55f, Slope = 0.5f, Bites = 1, Seed = 10 + i }
                              : new LookDevRealBuildings.Collapse { Keep = 1.3f, Slope = 0f, Jag = 0f, Bites = 1 + i % 2, Seed = 10 + i })
                : (i % 2 == 0 ? new LookDevRealBuildings.Collapse { Keep = 0.62f, Slope = -0.45f, Jag = 4.5f, Bites = 1, Seed = 30 + i }
                              : new LookDevRealBuildings.Collapse { Keep = 1.3f, Slope = 0f, Jag = 0f, Bites = 2, Seed = 30 + i }),
        };
        setup.Variants["tile"] = new[]
        {
            slots["tile"],
            Grimy(LookDevRealMaterials.Photo("Ruin_TileGrey", "concrete_floor_01", new Color32(128, 120, 108, 255), 1f)),
        };

        // 무너진 건물은 벽 안쪽이 보임 → 건물 재질 전부 양면
        foreach(Material m in slots.Values)
        {
            m.SetFloat("_Cull", 0f);
        }

        setup.Variants["tile"][1].SetFloat("_Cull", 0f);
        return setup;
    }

    static Material Grimy(Material m)
    {
        m.SetFloat("_GrimeHeight", 6f);   // 바닥에서 높이 6 m 까지 그을음 · 흙때
        m.SetColor("_GrimeColor", new Color(0.42f, 0.38f, 0.34f));
        return m;
    }

    static LookDevRealKit.Palette RuinPalette()
    {
        Material rust = LookDevRealMaterials.Photo("RuinKit_Rust", "green_metal_rust", new Color32(76, 56, 42, 255), 0.5f);
        return new LookDevRealKit.Palette
        {
            Pole = rust,
            Steel = rust,
            Lamp = LookDevRealMaterials.Photo("RuinKit_LampDead", "metal_plate_02", new Color32(70, 70, 66, 255), 0.3f),
            Bollard = rust,
            Accent = LookDevRealMaterials.Photo("RuinKit_FadedOrange", "painted_metal_shutter", new Color32(150, 92, 56, 255), 0.5f),
            Wood = LookDevRealMaterials.Photo("RuinKit_Wood", "brown_planks_03", new Color32(70, 56, 44, 255), 0.6f),
            Concrete = Grimy(LookDevRealMaterials.Photo("RuinKit_Concrete", "concrete_floor_01", new Color32(128, 120, 108, 255), 1f)),
            Leaf = LookDevRealMaterials.Photo("RuinKit_DeadLeaf", "forest_leaves_02", new Color32(70, 62, 40, 255), 0f),
            Flower = null,
            Paint = LookDevRealMaterials.Photo("RuinKit_Paint", "painted_metal_shutter", new Color32(120, 114, 104, 255), 0.5f),
            Screen = LookDevRealMaterials.Photo("RuinKit_ScreenDead", "metal_plate_02", new Color32(24, 25, 26, 255), 0.2f),
            Dark = LookDevRealMaterials.Photo("RuinKit_Dark", "metal_plate_02", new Color32(30, 32, 34, 255), 0.4f),
            Sign = LookDevRealMaterials.Photo("RuinKit_Sign", "painted_metal_shutter", new Color32(66, 78, 90, 255), 0.5f),
            Unit = LookDevRealMaterials.Photo("RuinKit_Unit", "metal_plate_02", new Color32(132, 126, 114, 255), 0.5f),
            SignFace = LookDevRealMaterials.Photo("RuinKit_SignFace", "black_painted_planks", new Color32(54, 52, 50, 255), 0.4f),
        };
    }

    // x1 = 오른쪽 끝(랜드마크 세트는 줄이 길어 늘림) · hole = 비울 건물 발자국(세트 좌표 x · z, 지하철 계단처럼 땅 아래로 내려가는 건물 — 건물이 자기 데크를 가짐)
    static void RuinGround(LookDevRealKit kit, Transform set, float x1 = 72f, Rect hole = default)
    {
        Material road = LookDevRealMaterials.Photo("Ruin_Road", "asphalt_02", new Color32(78, 74, 68, 255), 0f);
        Material walk = LookDevRealMaterials.Photo("Ruin_Walk", "square_concrete_pavers", new Color32(120, 112, 100, 255), 0f);
        Material curb = LookDevRealMaterials.Photo("Ruin_Curb", "concrete_floor_01", new Color32(128, 126, 120, 255), 0f);
        Material back = LookDevRealMaterials.Photo("Ruin_Back", "concrete_floor_01", new Color32(110, 102, 92, 255), 0f);
        Material paint = LookDevRealMaterials.Plain("Ruin_RoadPaint", new Color(0.55f, 0.54f, 0.5f), 0.25f, 0f, 0.2f, 0f);
        const float x0 = -64f;
        kit.Block("Road", set, new Vector3(x0, -0.1f, 5.2f), new Vector3(x1, 0f, 14.8f), road);
        kit.Block("Curb_Near", set, new Vector3(x0, 0f, 5f), new Vector3(x1, Curb, 5.2f), curb);
        kit.Block("Curb_Far", set, new Vector3(x0, 0f, 14.8f), new Vector3(x1, Curb, 15f), curb);
        kit.Block("Walk_Near", set, new Vector3(x0, 0f, -0.6f), new Vector3(x1, Curb, 5f), walk);
        kit.Block("Walk_Far", set, new Vector3(x0, 0f, 15f), new Vector3(x1, Curb, 21f), walk);
        BackBlock(kit, set, "Back_Near", x0, x1, -45f, -0.6f, hole, back);
        BackBlock(kit, set, "Back_Far", x0, x1, 21f, 60f, hole, back);
        System.Random r = new System.Random(5);
        for(float x = x0; x < x1; x += 6f)
        {
            if(r.NextDouble() < 0.3)
            {
                continue;   // 지워진 차선
            }

            kit.Block("Lane", set, new Vector3(x, 0.002f, 9.92f), new Vector3(x + 3f, 0.006f, 10.08f), paint);
        }
    }

    // 건물 뒤 바닥 판 하나 — 구멍과 겹치면 구멍 둘레 네 조각(앞 · 뒤 띠 + 좌우)으로 나눔
    static void BackBlock(LookDevRealKit kit, Transform set, string name, float x0, float x1, float z0, float z1, Rect hole, Material m)
    {
        if(hole.width <= 0f || hole.xMax <= x0 || hole.xMin >= x1 || hole.yMax <= z0 || hole.yMin >= z1)
        {
            kit.Block(name, set, new Vector3(x0, 0f, z0), new Vector3(x1, Curb, z1), m);
            return;
        }

        float hz0 = Mathf.Max(z0, hole.yMin), hz1 = Mathf.Min(z1, hole.yMax);
        if(hz0 > z0)
        {
            kit.Block(name, set, new Vector3(x0, 0f, z0), new Vector3(x1, Curb, hz0), m);
        }

        if(hz1 < z1)
        {
            kit.Block(name, set, new Vector3(x0, 0f, hz1), new Vector3(x1, Curb, z1), m);
        }

        kit.Block(name, set, new Vector3(x0, 0f, hz0), new Vector3(Mathf.Max(x0, hole.xMin), Curb, hz1), m);
        kit.Block(name, set, new Vector3(Mathf.Min(x1, hole.xMax), 0f, hz0), new Vector3(x1, Curb, hz1), m);
    }

    static int RuinProps(LookDevRealKit kit, LookDevRealKit.Palette p, Transform set)
    {
        int n = 0;
        System.Random r = new System.Random(77);
        float Rand(float a, float b) => a + (float)r.NextDouble() * (b - a);
        Material concrete = p.Concrete;
        Material rebar = p.Pole;

        // 무너진 건물 앞 잔해 더미(건물 폭 따라 둘) + 기울어진 타워
        bool tilted = false;
        foreach((GameObject go, bool front, LookDevRealBuildings.Collapse cut) in _placed)
        {
            Bounds b = go.GetComponent<MeshRenderer>().bounds;
            Vector3 lo = set.InverseTransformPoint(b.min);
            Vector3 hi = set.InverseTransformPoint(b.max);
            if(cut != null && cut.Keep >= 1f)
            {
                float z = front ? 1.2f : 19f;   // 구멍만 난 건물 = 작은 더미 하나
                kit.Rubble(concrete, rebar, set, new Vector3(Mathf.Lerp(lo.x, hi.x, 0.5f), Curb, z), 1.6f, 0.8f, n + 5);
                n++;
            }
            else if(cut != null)
            {
                float z = front ? 1.6f : 18.6f;
                kit.Rubble(concrete, rebar, set, new Vector3(Mathf.Lerp(lo.x, hi.x, 0.3f), Curb, z), Mathf.Min((hi.x - lo.x) * 0.3f, 3.6f), 1.9f, n + 3);
                kit.Rubble(concrete, rebar, set, new Vector3(Mathf.Lerp(lo.x, hi.x, 0.75f), Curb, z + (front ? 0.6f : -0.6f)), Mathf.Min((hi.x - lo.x) * 0.22f, 2.6f), 1.3f, n + 9);
                n += 2;
            }

            if(front == false && tilted == false && go.name.StartsWith("city_07_glass_tower"))
            {
                Vector3 pivot = set.TransformPoint(new Vector3(lo.x, Curb, (lo.z + hi.z) * 0.5f));
                go.transform.localPosition += Vector3.down * 1.5f;
                go.transform.RotateAround(pivot, set.TransformDirection(Vector3.forward), -6f);
                tilted = true;
            }
        }

        // 길 위 잔해 · 불탄 차 · 방호벽 · 쓰러진 고깔
        foreach(Vector3 c in new[] { new Vector3(-26f, 0f, 9f), new Vector3(12f, 0f, 7f), new Vector3(42f, 0f, 12f) })
        {
            kit.Rubble(concrete, rebar, set, c, 2.4f, 1.1f, n + 21);
            n++;
        }

        Material burnt = LookDevRealMaterials.Photo("RuinKit_BurntCar", "painted_metal_shutter", new Color32(62, 44, 34, 255), 0.5f);
        kit.CarWreck(p, set, new Vector3(-15f, 0f, 8.2f), 80f, burnt, true);
        kit.CarWreck(p, set, new Vector3(22f, 0f, 11.6f), -100f, burnt, true);
        kit.CarWreck(p, set, new Vector3(48f, 0f, 7.4f), 64f, LookDevRealMaterials.Photo("RuinKit_DustyCar", "painted_metal_shutter", new Color32(112, 110, 104, 255), 0.8f), false);
        n += 3;
        for(int i = 0; i < 5; i++)
        {
            GameObject barrier = kit.JerseyBarrier(p, set, new Vector3(2f + i * 2.2f, 0f, 6.4f + i * 1.3f), 35f + Rand(-12f, 12f));
            if(i == 3)
            {
                barrier.transform.localRotation *= Quaternion.Euler(0f, 0f, 80f);   // 넘어진 하나
            }

            n++;
        }

        foreach(Vector3 c in new[] { new Vector3(0.5f, 0f, 6f), new Vector3(14f, 0f, 13f), new Vector3(-8f, 0f, 12.5f) })
        {
            kit.TrafficCone(p, set, c, 85f);
            n++;
        }

        // 가로등: 몇 개는 기울거나 꺾임
        for(float x = -42f; x < 64f; x += 16f)
        {
            GameObject lamp = kit.ModernLamp(p, set, new Vector3(x, Curb, 4.45f), 0f);
            if(r.NextDouble() < 0.5)
            {
                lamp.transform.localRotation *= Quaternion.Euler(Rand(8f, 22f), 0f, Rand(-15f, 15f));
            }

            n++;
        }

        kit.UtilityBox(p, set, new Vector3(13.5f, Curb, 4.2f), 180f);
        GameObject sign = kit.SignPost(p, set, new Vector3(16f, Curb, 4.75f), 180f);
        sign.transform.localRotation *= Quaternion.Euler(0f, 0f, 24f);
        kit.Planter(p, set, new Vector3(-11f, Curb, 3.9f), 0f, 3.2f, 6);
        kit.Bench(p, set, new Vector3(5f, Curb, 3.7f), 12f);
        return n + 4;
    }
}
