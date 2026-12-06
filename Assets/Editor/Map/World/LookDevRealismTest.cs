using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// 시험: 사실풍 배경(사진 재질 PBR) + 카툰 캐릭터 (12-06 유저: "현실적 배경에 카툰 캐릭터가 돌아다니는 방향도 괜찮다 → 트림을 완전히 사실적으로")
//  · 상점 1층 세 칸(유리 카페 · 셔터 · 타일 벽 + 문) + 2층 흰 미장 벽 + 보도 · 연석 · 차도 한 토막을 상자로 세운다
//  · 재질 = Poly Haven CC0 2K(색 · 노멀 · 거칠기 → 매끈함 · AO) 를 URP Lit 로. UV = 실제 m ÷ 재질 실제 크기(이어 붙여도 무늬 크기 일정)
//  · 치수는 실제 m 로 짓고 루트를 1/1.5 배(월드 규칙) — 캐릭터(키 1.1 m)는 루트 밖에 원래 크기로
//  · 카메라 = 게임 카메라(오프셋 0,4,5 · FOV 60) · 대화 구도 · 길 건너 눈높이 — v3 전시 캐릭터 캡처와 같은 오프셋이라 나란히 비교 가능
//  쉽게 말하면: 진짜 재료 사진을 붙인 상점가 세트를 한 칸만 지어 보고, 지금 건물 옆에서 찍은 사진과 같은 각도로 찍어 비교하는 것
public static class LookDevRealismTest
{
    const string RootName = "RealismTest";
    const string TexDir = "Assets/Map/World/Realistic/PolyHaven";
    const string MatDir = "Assets/Map/World/Realistic";
    const string DetailNormalPath = "Assets/Map/World/Realistic/Detail/detail_grain_normal.png";
    const string CharPath = "Assets/Resources_moved/Prefabs/Characters/Abydos/Hoshino_InGame.prefab";
    const float WorldScale = 1f / 1.5f;
    static readonly Vector3 RootPosition = new Vector3(300f, 0f, -1400f);

    // 재질 이름 → 무늬 한 장의 실제 크기(m, Poly Haven 정보)
    internal static readonly Dictionary<string, float> Sizes = new Dictionary<string, float>
    {
        { "asphalt_02", 3f }, { "square_concrete_pavers", 1.8f }, { "concrete_floor_01", 2f },
        { "rectangular_facade_tiles", 2f }, { "white_plaster_02", 1f }, { "painted_metal_shutter", 2f },
        { "concrete_panels", 8f }, { "large_grey_tiles", 3f }, { "red_brick_03", 1f }, { "stone_brick_wall_001", 2.5f },
        { "cobblestone_pavement", 2.5f }, { "dark_brick_wall", 1.05f },
        { "fine_grained_wood", 0.6f }, { "brown_planks_03", 1f }, { "denim_fabric_04", 0.27f },
        // 12-07 게헨나 단색 슬롯 교체용(Poly Haven 실제 크기, 잎만 꽃 상자에 맞게 3 m → 1 m)
        { "green_metal_rust", 1f }, { "metal_plate_02", 2f }, { "white_planks_clean", 1.8f }, { "black_painted_planks", 1.6f },
        { "forest_leaves_02", 1f }, { "roof_slates_03", 3f }, { "medieval_wood", 2f },
        // 12-07 아비도스 주택가(Poly Haven 실제 크기)
        { "grey_roof_tiles_02", 1.5f }, { "weathered_plank_siding", 1.57f }, { "corrugated_iron_02", 2.7f }, { "concrete_block_wall", 2f },
    };

    // 색 보정 기준(_BaseColor 곱): 사진 재질은 촬영지 흙 · 햇빛 때문에 누렇게 찍혀 있음(평균 sRGB 미장 142,135,122 · 콘크리트 118,107,89)
    //  → 재질 종류마다 '도시에서의 평균색'(sRGB) 목표를 정하고, 사진 평균을 그 목표로 옮기는 곱(선형 공간)을 자동 계산
    //  · 목표는 PBR 알베도 범위(sRGB 약 50 ~ 240) 안, 흰 재료도 240 넘기지 않음(넘으면 해 받는 면이 하얗게 날아감)
    //  · 무늬(밝고 어두운 차이)는 그대로, 평균 밝기 · 색만 옮김
    //  쉽게 말하면: 사진마다 다른 '찍힌 날의 조명 색'을 빼고, 같은 도시의 재료 견본표에 맞추는 것
    static readonly Dictionary<string, Color32> Targets = new Dictionary<string, Color32>
    {
        { "white_plaster_02", new Color32(204, 202, 197, 255) },          // 흰 미장
        { "concrete_floor_01", new Color32(150, 149, 145, 255) },         // 밝은 콘크리트(연석 · 밑단 · 난간)
        { "square_concrete_pavers", new Color32(138, 134, 128, 255) },    // 보도블록(약간 따뜻한 회색)
        { "rectangular_facade_tiles", new Color32(122, 120, 116, 255) },  // 외벽 타일(진한 회색)
        { "asphalt_02", new Color32(82, 82, 82, 255) },                   // 아스팔트(밝은 편 — 블아 길은 회청색으로 밝음)
    };

    static Color CalibrationTint(string id)
    {
        if(Targets.TryGetValue(id, out Color32 target) == false)
        {
            return Color.white;
        }

        return CalibrationTint(id, target);
    }

    // 목표색을 직접 받는 판(지역마다 같은 사진을 다른 색 재료로 쓸 때 — 예: 미장 = 밀레니엄 흰색 · 게헨나 크림색)
    //  chroma = 색(누런 기 등)을 목표 쪽으로 얼마나 옮길지(지수). 1 = 평균색이 목표색과 같아짐(기본)
    //   예전 0.6 은 '파랗게 뜸'을 피하려던 값 — 실제 원인은 재질 색 감마 변환 버그(LookDevRealMaterials.Photo 주석)였으므로 1 로 되돌림
    internal static Color CalibrationTint(string id, Color32 target, float chroma = 1f)
    {
        Texture2D tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes($"{TexDir}/{id}/{id}_diff_2k.jpg"));
        Color32[] px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        Vector3 sum = Vector3.zero;
        int count = 0;
        for(int i = 0; i < px.Length; i += 7)
        {
            Color linear = ((Color)px[i]).linear;
            sum += new Vector3(linear.r, linear.g, linear.b);
            count++;
        }

        // 밝기는 목표로 다 옮기고, 색은 chroma 지수만큼 옮김
        Vector3 mean = sum / count;
        Color goal = ((Color)target).linear;
        float meanLum = 0.2126f * mean.x + 0.7152f * mean.y + 0.0722f * mean.z;
        float goalLum = 0.2126f * goal.r + 0.7152f * goal.g + 0.0722f * goal.b;
        float s = goalLum / meanLum;
        Vector3 ratio = new Vector3(goal.r / mean.x, goal.g / mean.y, goal.b / mean.z) / s;
        return new Color(s * Mathf.Pow(ratio.x, chroma), s * Mathf.Pow(ratio.y, chroma), s * Mathf.Pow(ratio.z, chroma), 1f);
    }

    static Transform _root;
    static readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();

    // CLI: LookDevRealismTest.Run() — Kivotos/Map 재질로 세우기 → 반사 프로브 → Bright 조명으로 찍기 → Vivid 로 되돌림
    //  비교 대상 = 같은 세트를 URP Lit 로 찍어 둔 unity_mil3tone_real_bright_*.png
    public static string Run()
    {
        string built = Build();
        LookDevMillenniumV3Scene.Apply("Bright");
        LookDevMillenniumV3Scene.Capture("real_map_bright", Shots());   // 첫 장은 새 셰이더 변형이 덜 준비돼 대기색으로 찍힘 → 한 번 버리고 다시
        string shots = LookDevMillenniumV3Scene.Capture("real_map_bright", Shots());
        LookDevMillenniumV3Scene.Apply("Vivid");
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"{built} · {shots}";
    }

    public static string Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject old = GameObject.Find(RootName);
        if(old != null)
        {
            Object.DestroyImmediate(old);
        }

        PrepareTextures();
        _materials.Clear();
        GameObject top = new GameObject(RootName);   // 에디터 도구의 씬 구성
        top.transform.position = RootPosition;
        _root = new GameObject("Set").transform;
        _root.SetParent(top.transform, false);
        _root.localScale = Vector3.one * WorldScale;

        int boxes = BuildStreet() + BuildShops() + BuildUpper() + BuildProps();
        BakeProbe(top.transform);
        GameObject hoshino = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharPath), top.transform);
        hoshino.name = "Hoshino_InGame";
        hoshino.transform.localPosition = new Vector3(-0.6f, 0.15f, 1.7f) * WorldScale;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[사실풍 시험] 상자 {boxes} · 재질 {_materials.Count} · 위치 {RootPosition}";
    }

    // 캐릭터 기준 구도(v3 캐릭터 캡처와 같은 오프셋) + 길 건너 눈높이
    static (string Name, Vector3 Position, Vector3 Target, float Fov)[] Shots()
    {
        Vector3 c = GameObject.Find(RootName).transform.Find("Hoshino_InGame").position;
        Vector3 o = RootPosition;
        return new[]
        {
            ("game", c + new Vector3(0f, 4f, 5f), c + new Vector3(0f, 0.9f, 0f), 60f),
            ("talk", c + new Vector3(1.2f, 1.3f, 3.4f), c + new Vector3(-0.4f, 2.6f, -6f), 45f),
            ("street", o + new Vector3(-4f, 1.6f, 13.5f) * WorldScale, o + new Vector3(0.5f, 3.2f, 0f) * WorldScale, 55f),
        };
    }

    // ───────── 길: 차도 · 차선 · 연석 · 보도(양쪽) ─────────
    static int BuildStreet()
    {
        int n = 0;
        Box("Sidewalk", new Vector3(-20f, 0f, 0f), new Vector3(20f, 0.15f, 4f), Real("square_concrete_pavers")); n++;
        Box("Curb", new Vector3(-20f, 0f, 4f), new Vector3(20f, 0.15f, 4.2f), Real("concrete_floor_01")); n++;
        Box("Road", new Vector3(-20f, -0.1f, 4.2f), new Vector3(20f, 0f, 11.2f), Real("asphalt_02")); n++;
        Box("CurbFar", new Vector3(-20f, 0f, 11.2f), new Vector3(20f, 0.15f, 11.4f), Real("concrete_floor_01")); n++;
        Box("SidewalkFar", new Vector3(-20f, 0f, 11.4f), new Vector3(20f, 0.15f, 15.4f), Real("square_concrete_pavers")); n++;
        Box("Behind", new Vector3(-20f, -0.1f, -12f), new Vector3(20f, 0.15f, 0f), Real("concrete_floor_01")); n++;
        Material line = Plain("Line", new Color(0.82f, 0.82f, 0.8f), 0.25f);
        for(float x = -20f; x < 20f; x += 8f)   // 중앙 점선 3 m · 간격 5 m
        {
            Box("Dash", new Vector3(x, 0f, 7.62f), new Vector3(x + 3f, 0.005f, 7.78f), line); n++;
        }

        Box("EdgeLine", new Vector3(-20f, 0f, 4.5f), new Vector3(20f, 0.005f, 4.62f), line); n++;
        return n;
    }

    // ───────── 1층 세 칸: A 유리 카페 · B 셔터 · C 타일 벽 + 문 · 칸 사이 기둥 ─────────
    static int BuildShops()
    {
        int n = 0;
        Material tile = Real("facade_tiles", "rectangular_facade_tiles");
        Material concrete = Real("concrete_floor_01");
        Material alu = Plain("Aluminum", new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.9f);
        Material dark = Plain("DarkPanel", new Color(0.1f, 0.11f, 0.12f), 0.45f, 0.6f);
        Material glass = Glass();
        foreach(float x in new[] { -7.5f, -2.7f, 2.3f, 7.1f })   // 기둥(앞으로 10 cm)
        {
            Box("Pillar", new Vector3(x, 0.15f, -0.3f), new Vector3(x + 0.4f, 3.6f, 0.1f), tile); n++;
        }

        // A 카페: 낮은 턱 + 통유리 + 창살 + 문 + 실내 + 간판 띠 + 차양
        Box("A_Base", new Vector3(-7.1f, 0.15f, -0.35f), new Vector3(-2.7f, 0.5f, -0.25f), concrete); n++;
        Box("A_Glass", new Vector3(-7.1f, 0.5f, -0.32f), new Vector3(-2.7f, 3.0f, -0.3f), glass); n++;
        foreach(float x in new[] { -7.1f, -6.0f, -4.9f, -3.8f, -2.76f })
        {
            Box("A_Mullion", new Vector3(x, 0.5f, -0.33f), new Vector3(x + 0.06f, 3.0f, -0.25f), alu); n++;
        }

        Box("A_Transom", new Vector3(-7.1f, 2.38f, -0.33f), new Vector3(-2.7f, 2.44f, -0.25f), alu); n++;
        Box("A_Head", new Vector3(-7.1f, 2.98f, -0.34f), new Vector3(-2.7f, 3.06f, -0.24f), alu); n++;
        n += Interior("A", -7.1f, -2.7f, 3.0f, new Color(0.55f, 0.42f, 0.3f), new Color(0.95f, 0.85f, 0.7f));
        Box("A_Fascia", new Vector3(-7.1f, 3.06f, -0.3f), new Vector3(-2.7f, 3.6f, 0.05f), dark); n++;
        Box("A_Sign", new Vector3(-6.4f, 3.14f, 0.05f), new Vector3(-3.4f, 3.52f, 0.1f), Emissive("SignCafe", new Color(0.95f, 0.93f, 0.88f), new Color(1f, 0.92f, 0.78f), 0.6f)); n++;
        Material awning = Plain("Awning", new Color(0.1f, 0.26f, 0.2f), 0.2f);
        Tilted("A_Awning", -7.0f, -2.8f, 2.95f, 2.55f, -0.2f, 1.1f, 0.04f, awning); n++;

        // B 셔터 가게: 셔터 + 셔터 상자 + 간판
        Box("B_Shutter", new Vector3(-2.3f, 0.15f, -0.25f), new Vector3(2.3f, 3.0f, -0.2f), Real("painted_metal_shutter")); n++;
        Box("B_Rail_L", new Vector3(-2.3f, 0.15f, -0.25f), new Vector3(-2.22f, 3.0f, -0.12f), alu); n++;
        Box("B_Rail_R", new Vector3(2.22f, 0.15f, -0.25f), new Vector3(2.3f, 3.0f, -0.12f), alu); n++;
        Box("B_Box", new Vector3(-2.3f, 3.0f, -0.3f), new Vector3(2.3f, 3.6f, 0.08f), Plain("ShutterBox", new Color(0.78f, 0.79f, 0.8f), 0.5f, 0.7f)); n++;
        Box("B_Sign", new Vector3(-1.6f, 3.1f, 0.08f), new Vector3(1.6f, 3.5f, 0.13f), Plain("SignBlue", new Color(0.12f, 0.3f, 0.62f), 0.4f)); n++;

        // C 타일 벽: 문(유리 + 틀) · 작은 창 · 실외기 · 배수관
        Box("C_Wall_L", new Vector3(2.7f, 0.15f, -0.3f), new Vector3(3.3f, 3.6f, -0.05f), tile); n++;
        Box("C_Wall_M", new Vector3(4.4f, 0.15f, -0.3f), new Vector3(5.2f, 3.6f, -0.05f), tile); n++;
        Box("C_Wall_R", new Vector3(6.6f, 0.15f, -0.3f), new Vector3(7.1f, 3.6f, -0.05f), tile); n++;
        Box("C_OverDoor", new Vector3(3.3f, 2.3f, -0.3f), new Vector3(4.4f, 3.6f, -0.05f), tile); n++;
        Box("C_UnderWin", new Vector3(5.2f, 0.15f, -0.3f), new Vector3(6.6f, 1.1f, -0.05f), tile); n++;
        Box("C_OverWin", new Vector3(5.2f, 2.3f, -0.3f), new Vector3(6.6f, 3.6f, -0.05f), tile); n++;
        Box("C_Door", new Vector3(3.3f, 0.15f, -0.22f), new Vector3(4.4f, 2.3f, -0.2f), glass); n++;
        Box("C_DoorFrame", new Vector3(3.3f, 0.15f, -0.25f), new Vector3(3.36f, 2.3f, -0.1f), alu); n++;
        Box("C_DoorFrame", new Vector3(4.34f, 0.15f, -0.25f), new Vector3(4.4f, 2.3f, -0.1f), alu); n++;
        Box("C_DoorFrame", new Vector3(3.3f, 2.24f, -0.25f), new Vector3(4.4f, 2.3f, -0.1f), alu); n++;
        Box("C_Handle", new Vector3(4.15f, 1.0f, -0.12f), new Vector3(4.19f, 1.4f, -0.08f), alu); n++;
        Box("C_Win", new Vector3(5.2f, 1.1f, -0.22f), new Vector3(6.6f, 2.3f, -0.2f), glass); n++;
        Box("C_WinFrame", new Vector3(5.2f, 1.1f, -0.25f), new Vector3(6.6f, 1.16f, -0.1f), alu); n++;
        Box("C_WinFrame", new Vector3(5.87f, 1.1f, -0.25f), new Vector3(5.93f, 2.3f, -0.1f), alu); n++;
        Box("C_Sill", new Vector3(5.15f, 1.04f, -0.3f), new Vector3(6.65f, 1.1f, 0.02f), concrete); n++;
        n += Interior("C", 3.3f, 6.6f, 2.3f, new Color(0.7f, 0.72f, 0.74f), new Color(0.9f, 0.95f, 1f));
        Material unit = Plain("ACUnit", new Color(0.82f, 0.8f, 0.75f), 0.35f);
        Box("C_AC", new Vector3(5.4f, 0.15f, 0.0f), new Vector3(6.3f, 0.8f, 0.32f), unit); n++;
        Box("C_ACGrille", new Vector3(5.5f, 0.25f, 0.32f), new Vector3(6.0f, 0.72f, 0.34f), dark); n++;
        Box("C_Pipe", new Vector3(6.85f, 0.15f, -0.04f), new Vector3(6.93f, 7.6f, 0.04f), Plain("Pipe", new Color(0.72f, 0.72f, 0.7f), 0.4f)); n++;
        Box("Slab", new Vector3(-7.6f, 3.6f, -0.3f), new Vector3(7.6f, 3.82f, 0.18f), concrete); n++;
        return n;
    }

    // 가게 안(유리 너머 보이는 것): 바닥 · 뒷벽 · 천장 + 천장 조명 줄 + 카운터 · 선반
    static int Interior(string id, float x0, float x1, float h, Color wall, Color light)
    {
        float z0 = -4.3f, z1 = -0.35f;
        Material wallM = Plain($"{id}_InWall", wall, 0.2f);
        Material floorM = Plain($"{id}_InFloor", new Color(0.35f, 0.33f, 0.31f), 0.5f);
        Material ceilM = Plain($"{id}_InCeil", new Color(0.85f, 0.85f, 0.84f), 0.1f);
        Material lightM = Emissive($"{id}_InLight", Color.white, light, 2.2f);
        Material shelfM = Plain($"{id}_Shelf", new Color(wall.r * 0.7f, wall.g * 0.7f, wall.b * 0.7f), 0.3f);
        Box($"{id}_InFloor", new Vector3(x0, 0.1f, z0), new Vector3(x1, 0.15f, z1), floorM);
        Box($"{id}_InBack", new Vector3(x0, 0.15f, z0 - 0.1f), new Vector3(x1, h, z0), wallM);
        Box($"{id}_InL", new Vector3(x0 - 0.1f, 0.15f, z0), new Vector3(x0, h, z1), wallM);
        Box($"{id}_InR", new Vector3(x1, 0.15f, z0), new Vector3(x1 + 0.1f, h, z1), wallM);
        Box($"{id}_InCeil", new Vector3(x0, h, z0), new Vector3(x1, h + 0.05f, z1), ceilM);
        Box($"{id}_InLight1", new Vector3(x0 + 0.4f, h - 0.04f, -1.4f), new Vector3(x1 - 0.4f, h, -1.25f), lightM);
        Box($"{id}_InLight2", new Vector3(x0 + 0.4f, h - 0.04f, -3.0f), new Vector3(x1 - 0.4f, h, -2.85f), lightM);
        Box($"{id}_Counter", new Vector3(x0 + 0.5f, 0.15f, -2.6f), new Vector3(x1 - 1.2f, 1.05f, -2.0f), shelfM);
        Box($"{id}_ShelfBack", new Vector3(x0 + 0.2f, 0.15f, z0), new Vector3(x1 - 0.2f, 2.0f, z0 + 0.45f), shelfM);
        return 9;
    }

    // ───────── 2층: 흰 미장 벽(창 구멍을 조각으로) · 창틀 · 창턱 · 옥상 난간 ─────────
    static int BuildUpper()
    {
        int n = 0;
        Material plaster = Real("white_plaster_02");
        Material concrete = Real("concrete_floor_01");
        Material alu = Plain("Aluminum", new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.9f);
        Material glass = Plain("UpperGlass", new Color(0.04f, 0.05f, 0.06f), 0.96f);
        float y0 = 3.82f, w0 = 4.6f, w1 = 6.2f, y1 = 7.4f;
        List<(float, float)> wins = new List<(float, float)>();
        for(float x = -6.6f; x < 6.6f; x += 2.6f)
        {
            wins.Add((x, x + 1.4f));
        }

        Box("U_Below", new Vector3(-7.5f, y0, -0.05f), new Vector3(7.5f, w0, 0f), plaster); n++;
        Box("U_Above", new Vector3(-7.5f, w1, -0.05f), new Vector3(7.5f, y1, 0f), plaster); n++;
        float px = -7.5f;
        foreach(var (a, b) in wins)
        {
            Box("U_Pier", new Vector3(px, w0, -0.05f), new Vector3(a, w1, 0f), plaster); n++;
            Box("U_Glass", new Vector3(a, w0, -0.2f), new Vector3(b, w1, -0.18f), glass); n++;
            Box("U_Frame", new Vector3(a, w0, -0.22f), new Vector3(b, w0 + 0.05f, -0.05f), alu); n++;
            Box("U_Frame", new Vector3(a, w1 - 0.05f, -0.22f), new Vector3(b, w1, -0.05f), alu); n++;
            Box("U_Frame", new Vector3((a + b) / 2 - 0.025f, w0, -0.22f), new Vector3((a + b) / 2 + 0.025f, w1, -0.05f), alu); n++;
            Box("U_Sill", new Vector3(a - 0.05f, w0 - 0.06f, -0.06f), new Vector3(b + 0.05f, w0, 0.08f), concrete); n++;
            px = b;
        }

        Box("U_Pier", new Vector3(px, w0, -0.05f), new Vector3(7.5f, w1, 0f), plaster); n++;
        Box("U_Body", new Vector3(-7.5f, y0, -8f), new Vector3(7.5f, y1, -0.3f), plaster);   // 앞면을 유리(−0.2) 뒤로 — 창 구멍이 막히지 않게 n++;
        Box("U_Parapet", new Vector3(-7.6f, y1, -8f), new Vector3(7.6f, y1 + 0.45f, 0.06f), concrete); n++;
        return n;
    }

    // ───────── 소품: 자판기 · 볼라드 · 화분 · 전봇대 · 가로등 ─────────
    static int BuildProps()
    {
        int n = 0;
        Material white = Plain("VendBody", new Color(0.86f, 0.87f, 0.88f), 0.45f);
        Box("Vend", new Vector3(-9.6f, 0.15f, -0.2f), new Vector3(-8.6f, 2.0f, 0.55f), white); n++;
        Box("VendFace", new Vector3(-9.5f, 0.95f, 0.55f), new Vector3(-8.7f, 1.85f, 0.57f), Emissive("VendFace", new Color(0.5f, 0.7f, 0.95f), new Color(0.75f, 0.9f, 1f), 1.4f)); n++;
        Box("VendSlot", new Vector3(-9.5f, 0.3f, 0.55f), new Vector3(-8.7f, 0.6f, 0.58f), Plain("DarkPanel", new Color(0.1f, 0.11f, 0.12f), 0.45f, 0.6f)); n++;
        Material steel = Plain("Steel", new Color(0.55f, 0.56f, 0.57f), 0.55f, 0.8f);
        foreach(float x in new[] { -1.8f, -0.6f, 0.6f, 1.8f })
        {
            Box("Bollard", new Vector3(x - 0.06f, 0.15f, 3.65f), new Vector3(x + 0.06f, 0.95f, 3.77f), steel); n++;
        }

        Material planter = Real("concrete_floor_01");
        Material leaf = Plain("Hedge", new Color(0.12f, 0.24f, 0.08f), 0.15f);
        Box("Planter", new Vector3(-12.5f, 0.15f, 0.2f), new Vector3(-10.3f, 0.7f, 0.9f), planter); n++;
        Box("PlanterLeaf", new Vector3(-12.4f, 0.7f, 0.3f), new Vector3(-10.4f, 1.15f, 0.8f), leaf); n++;
        Material pole = Real("concrete_floor_01");
        Box("UtilityPole", new Vector3(9.0f, 0.15f, 3.3f), new Vector3(9.35f, 10.5f, 3.65f), pole); n++;
        Box("PoleArm", new Vector3(8.4f, 9.6f, 3.4f), new Vector3(9.95f, 9.72f, 3.55f), steel); n++;
        Box("LampPole", new Vector3(-14.06f, 0.15f, 3.5f), new Vector3(-13.94f, 6.5f, 3.62f), steel); n++;
        Box("LampArm", new Vector3(-14.06f, 6.4f, 3.5f), new Vector3(-13.94f, 6.5f, 5.0f), steel); n++;
        return n;
    }

    // ───────── 상자 · 기운 판 (UV = 실제 m ÷ 무늬 크기, 면 방향별 평면 투영) ─────────
    static void Box(string name, Vector3 a, Vector3 b, Material material)
    {
        float size = _tileSizes.TryGetValue(material, out float t) ? t : 1f;
        Vector3[] c =
        {
            new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z),
            new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z),
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 },   // −Z · +Z
            new[] { 0, 4, 7, 3 }, new[] { 1, 2, 6, 5 },   // −X · +X
            new[] { 0, 1, 5, 4 }, new[] { 3, 7, 6, 2 },   // −Y · +Y
        };
        Vector3[] normals = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.down, Vector3.up };
        List<Vector3> v = new List<Vector3>();
        List<Vector3> nrm = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tri = new List<int>();
        for(int f = 0; f < 6; f++)
        {
            int start = v.Count;
            foreach(int i in faces[f])
            {
                Vector3 p = c[i];
                v.Add(p);
                nrm.Add(normals[f]);
                Vector2 q = f < 2 ? new Vector2(p.x, p.y) : f < 4 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.z);
                uv.Add(q / size);
            }

            tri.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(v);
        mesh.SetNormals(nrm);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));   // 에디터 도구의 씬 구성
        go.transform.SetParent(_root, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // 차양: 앞쪽으로 기운 판(x0 ~ x1, 높이 yBack → yFront, 깊이 zBack → zFront, 두께 t)
    static void Tilted(string name, float x0, float x1, float yBack, float yFront, float zBack, float zFront, float t, Material material)
    {
        Box(name, new Vector3(x0, 0f, 0f), new Vector3(x1, t, 1f), material);
        Transform tr = _root.Find(name);
        Mesh mesh = tr.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] v = mesh.vertices;
        for(int i = 0; i < v.Length; i++)
        {
            float k = v[i].z;   // 0 = 뒤 · 1 = 앞
            v[i] = new Vector3(v[i].x, Mathf.Lerp(yBack, yFront, k) + v[i].y, Mathf.Lerp(zBack, zFront, k));
        }

        mesh.vertices = v;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // ───────── 재질 ─────────
    static readonly Dictionary<Material, float> _tileSizes = new Dictionary<Material, float>();

    static Material Real(string id)
    {
        return Real(id, id);
    }

    // Poly Haven 재질 → Kivotos/Map (색 · 노멀 · 마스크 1장 R 금속 G AO B 디테일 A 매끈함 + 디테일 노멀)
    //  메시 UV 는 실제 m 그대로 두고 셰이더가 _TileSize 로 나눔 → _tileSizes 에 등록 안 함(Box 가 m 로 UV 를 씀)
    static Material Real(string key, string id)
    {
        if(_materials.TryGetValue(key, out Material cached))
        {
            return cached;
        }

        string path = $"{MatDir}/M_Map_{key}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m == null)
        {
            m = new Material(Shader.Find("Kivotos/Map"));
            AssetDatabase.CreateAsset(m, path);
        }

        m.SetTexture("_BaseMap", Tex(id, "diff_2k.jpg"));
        m.SetColor("_BaseColor", CalibrationTint(id).gamma);   // 선형 곱 → 감마로 넣어야 Unity 변환 뒤 그대로(LookDevRealMaterials.Photo 와 같은 이유)
        m.SetFloat("_TileSize", Sizes[id]);
        m.SetTexture("_BumpMap", Tex(id, "nor_gl_2k.jpg"));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MaskMap", Tex(id, "mask_2k.png"));
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 1f);
        m.SetFloat("_OcclusionStrength", 1f);
        m.SetTexture("_DetailNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailNormalPath));
        m.SetFloat("_UseDetail", 1f);
        m.EnableKeyword("_DETAIL_NORMAL");
        bool ground = id == "asphalt_02" || id == "square_concrete_pavers";
        m.SetFloat("_GrimeStrength", ground ? 0f : 0.5f);   // 바닥 자체에는 '바닥 근처 때'를 안 씀
        EditorUtility.SetDirty(m);
        _materials[key] = m;
        return m;
    }

    static Material Plain(string name, Color color, float smoothness, float metallic = 0f)
    {
        if(_materials.TryGetValue(name, out Material cached))
        {
            return cached;
        }

        Material m = LoadOrCreate($"M_Real_{name}");
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        _materials[name] = m;
        return m;
    }

    static Material Emissive(string name, Color color, Color emission, float intensity)
    {
        Material m = Plain(name, color, 0.5f);
        m.SetColor("_EmissionColor", emission * intensity);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    // 유리: 투명(알파 0.22) + 매끈 0.97 — 반사는 프로브, 너머로 가게 안이 보임
    static Material Glass()
    {
        Material m = Plain("Glass", new Color(0.42f, 0.5f, 0.52f, 0.22f), 0.97f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 1f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    static Material LoadOrCreate(string name)
    {
        string path = $"{MatDir}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }

        return m;
    }

    static Texture2D Tex(string id, string suffix)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{id}/{id}_{suffix}");
    }

    // 노멀 = NormalMap · 거칠기/AO/매끈함 = 값(sRGB 끔) · 2048
    internal static void PrepareTextures()
    {
        foreach(string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir, "Assets/Map/World/Realistic/Detail" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool normal = path.Contains("_nor_gl_") || path.EndsWith("_normal.png");
            bool linear = path.Contains("_ao_") || path.Contains("_rough_") || path.Contains("_ms_") || path.Contains("_mask_");
            TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = !normal && !linear;
            if(importer.textureType == type && importer.sRGBTexture == srgb && importer.maxTextureSize == 2048)
            {
                continue;
            }

            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 2048;
            importer.alphaSource = path.Contains("_ms_") || path.Contains("_mask_") ? TextureImporterAlphaSource.FromInput : importer.alphaSource;
            importer.SaveAndReimport();
        }
    }

    static void BakeProbe(Transform top)
    {
        GameObject go = new GameObject("ReflectionProbe_Realism", typeof(ReflectionProbe));   // 에디터 도구의 씬 구성
        go.transform.SetParent(top, false);
        go.transform.localPosition = new Vector3(0f, 3f, 6f) * WorldScale;
        ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Custom;
        probe.size = new Vector3(44f, 16f, 34f) * WorldScale;
        probe.boxProjection = true;
        probe.resolution = 512;
        probe.importance = 2;
        string path = "Assets/Scenes/LookDev/LookDev_Millennium/ReflectionProbe_Realism.exr";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        Lightmapping.BakeReflectionProbe(probe, path);
        AssetDatabase.ImportAsset(path);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }
}
