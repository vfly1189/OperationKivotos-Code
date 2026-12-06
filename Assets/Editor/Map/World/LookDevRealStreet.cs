using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// 실험: 사실풍 거리 한 토막 — 밀레니엄 · 게헨나 · 아비도스 · 파괴된 도시
//  (12-06 유저: "유리 셰이더 · 부품 킷 둘 다 해 보고 게헨나랑 밀레니엄 둘 다 실험" → "아비도스 · 파괴된 도시까지 같은 방식으로")
//  · 아비도스 · 파괴된 도시 = 전용 건물 메시가 아직 없어 시가지 건물(Trim/City) 형태를 빌림 — 아비도스 = 모래에 잠긴 시가지,
//    파괴된 도시 = 시가지 건물을 무너뜨림(LookDevRealBuildings.Collapse) + 깨진 유리(MapGlass _Broken) + 잔해 · 그을음
//  · 건물 = 기존 트림 FBX 형태 그대로 + 재질만 사진 재질 · 유리 셰이더로(LookDevRealBuildings)
//  · 지면 · 소품 = 부품 킷(LookDevRealKit)
//  · 배치(실제 m, 루트 1/1.5 배): 앞 건물 줄 정면 z = 0 → 보도 0 ~ 5 → 연석 → 차도 5.2 ~ 14.8 → 건너편 보도 → 건너편 건물 줄 z = 20.5
//  · 한 지역씩 세우고 찍음(다른 세트는 꺼 둠 — 편집 씬 GPU 부하 규칙)
//  CLI: LookDevRealStreet.Run("Millennium" | "Gehenna" | "Abydos" | "Ruin")
//  쉽게 말하면: 지금 있는 건물 모양에 진짜 재료를 입혀 길 한 토막을 꾸미고, 게임 카메라로 찍어 보는 시험 세트
public static partial class LookDevRealStreet
{
    const float WorldScale = 1f / 1.5f;
    const float Curb = 0.15f;   // 보도 높이(m)
    const string CharPath = "Assets/Resources_moved/Prefabs/Characters/Abydos/Hoshino_InGame.prefab";
    static readonly string[] OtherRoots = { "MillenniumV3Set", "RealismTest", "RealStreet_Millennium", "RealStreet_Gehenna", "RealStreet_Abydos", "RealStreet_Ruin", "RealStreet_School", "RealStreet_AbydosTown", "RealStreet_AbydosMark", "RealStreet_MillenniumTown", "RealStreet_MillenniumMark", "RealStreet_City", "RealStreet_CityMark", "RealStreet_RuinMark" };
    const string SandDir = "Assets/Map/World/Realistic/Sand";

    static int _flipped;

    static string RootName(string region) => $"RealStreet_{region}";

    static Vector3 RootPosition(string region)
    {
        switch(region)
        {
            case "Gehenna": return new Vector3(1100f, 0f, -1400f);
            case "Abydos": return new Vector3(1400f, 0f, -1400f);
            case "Ruin": return new Vector3(1700f, 0f, -1400f);
            case "School": return new Vector3(2000f, 0f, -1400f);
            case "AbydosTown": return new Vector3(2300f, 0f, -1400f);
            case "AbydosMark": return new Vector3(2600f, 0f, -1400f);
            case "MillenniumTown": return new Vector3(2900f, 0f, -1400f);
            case "MillenniumMark": return new Vector3(3200f, 0f, -1400f);
            case "City": return new Vector3(3500f, 0f, -1400f);
            case "CityMark": return new Vector3(3800f, 0f, -1400f);
            case "RuinMark": return new Vector3(4100f, 0f, -1400f);
            default: return new Vector3(800f, 0f, -1400f);
        }
    }

    // 지역 하나 = 건물 재질표 · 부품 재질 · 건물 목록 · 꾸밈 규칙
    sealed class Setup
    {
        public LookDevRealBuildings.Region Def;
        public LookDevRealKit.Palette Palette;
        public string Dir;
        public string[] Front;
        public string[] Far;
        public float Gap;
        public LookDevRealDressing.Style Style;
        public int Seed;
        public System.Func<int, bool, LookDevRealBuildings.Collapse> Collapse;   // (줄 안 순번, 앞줄?) → 무너짐(없으면 null)
        public Dictionary<string, Material[]> Variants = new Dictionary<string, Material[]>();   // 슬롯 → 건물마다 돌려 쓰는 재질
        public bool Repeat = true;   // 줄이 덜 찼을 때 목록을 한 번 더 돌림(학교처럼 한 채씩인 곳은 false)
        public System.Func<string, (string Dir, LookDevRealBuildings.Region Def)> Source;   // 건물마다 폴더 · 띠표가 다를 때(아비도스 주택가 = 새 키트 + 시가지 재사용)
        public float RowEnd = 52f;   // 줄을 채우는 끝 x(m) — 랜드마크처럼 큰 건물만 있는 세트는 늘림(바닥도 같이)
        public string GroundHole;    // 이 건물 발자국만큼 바닥을 비움(땅 아래로 내려가는 계단 · 건물이 자기 데크를 가짐) — 자리가 정해진 뒤 바닥을 깖
    }

    static Setup MakeSetup(string region)
    {
        switch(region)
        {
            case "Gehenna":
                Setup gehenna = new Setup
                {
                    Def = GehennaRegion(), Palette = GehennaPalette(), Dir = "Assets/Map/World/Trim/Gehenna", Gap = 0.2f,
                    Front = new[] { "gehenna_09_mansard", "gehenna_01_narrow", "gehenna_05_bakery", "gehenna_03_row", "gehenna_04_inn", "gehenna_house_a", "gehenna_08_arcade", "gehenna_02_corner" },
                    Far = new[] { "gehenna_06_clock", "gehenna_10_workshop", "gehenna_07_arch", "gehenna_04_inn_c", "gehenna_09_mansard_c", "gehenna_02_corner_c" },
                    Style = LookDevRealDressing.Gehenna, Seed = 21,
                };
                // 골조는 적갈색 위주 — 건물마다 적갈색 · 짙은 갈색을 돌리고, 남색은 남색 띠가 있는 집 셋 중 하나만
                gehenna.Variants["timber_pink"] = new[] { TimberRed, TimberBrown };
                gehenna.Variants["timber_navy"] = new[] { TimberRed, TimberNavy, TimberBrown };
                return gehenna;
            case "Abydos":
                return AbydosSetup();
            case "Ruin":
                return RuinSetup();
            case "School":
                return SchoolSetup();
            case "AbydosTown":
                return AbydosTownSetup();
            case "AbydosMark":
                return AbydosMarkSetup();
            case "MillenniumTown":
                return MillenniumTownSetup();
            case "MillenniumMark":
                return MillenniumMarkSetup();
            case "City":
                return CitySetup();
            case "CityMark":
                return CityMarkSetup();
            case "RuinMark":
                return RuinMarkSetup();
            default:
                return new Setup
                {
                    Def = MillenniumRegion(), Palette = MillenniumPalette(), Dir = "Assets/Map/World/Trim/MillenniumV3", Gap = 4f,
                    Front = new[] { "mil3_04_office_low", "mil3_10_pavilion", "mil3_03_office_m", "mil3_06_navy_tower", "mil3_02_office_l" },
                    Far = new[] { "mil3_05_slim_trio", "mil3_08_cube_office", "mil3_09_folded_lab" },
                    Style = LookDevRealDressing.Millennium, Seed = 11,
                };
        }
    }

    public static string Run(string region)
    {
        List<GameObject> hidden = new List<GameObject>();
        foreach(string name in OtherRoots)
        {
            GameObject go = GameObject.Find(name);
            if(go != null && name != RootName(region))
            {
                go.SetActive(false);
                hidden.Add(go);
            }
        }

        string built;
        string shots;
        try
        {
            LookDevMillenniumV3Scene.Apply("Bright");
            built = Build(region);
            string prefix = $"street_{region.ToLowerInvariant()}";
            LookDevMillenniumV3Scene.Capture(prefix, Shots(region));   // 첫 장 = 셰이더 변형 준비용(버림)
            shots = LookDevMillenniumV3Scene.Capture(prefix, Shots(region));
        }
        finally
        {
            LookDevMillenniumV3Scene.Apply("Vivid");
            foreach(GameObject go in hidden)
            {
                go.SetActive(true);
            }
        }

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return $"{built} · {shots}";
    }

    public static string Build(string region)
    {
        GameObject old = GameObject.Find(RootName(region));
        if(old != null)
        {
            Object.DestroyImmediate(old);
        }

        LookDevRealismTest.PrepareTextures();
        LookDevRealMaterials.Clear();
        GameObject top = new GameObject(RootName(region));   // 에디터 도구의 씬 구성
        top.transform.position = RootPosition(region);
        Transform set = new GameObject("Set").transform;
        set.SetParent(top.transform, false);
        set.localScale = Vector3.one * WorldScale;

        Setup setup = MakeSetup(region);
        LookDevRealKit kit = new LookDevRealKit();
        float heroY = Curb;
        if(region.StartsWith("Abydos"))
        {
            heroY = AbydosGround(kit, set);
        }
        else if(setup.GroundHole == null)
        {
            _groundEnd = setup.RowEnd + 20f;
            Ground(kit, set, region);
        }

        _flipped = 0;
        _removed = 0;
        _placed.Clear();
        _converted.Clear();
        int faces = Row(setup, set, setup.Front, -46f, 0f, true) + Row(setup, set, setup.Far, -50f, 20.5f, false);
        if(setup.GroundHole != null)
        {
            _groundEnd = setup.RowEnd + 20f;
            RuinGround(kit, set, _groundEnd, Footprint(set, setup.GroundHole));
        }

        int props;
        switch(region)
        {
            case "Gehenna": props = GehennaProps(kit, setup.Palette, set); break;
            case "Abydos":
            case "AbydosTown":
            case "AbydosMark": props = AbydosProps(kit, setup.Palette, set); break;
            case "Ruin":
            case "RuinMark": props = RuinProps(kit, setup.Palette, set); break;
            case "School": props = 0; break;
            default: props = MillenniumProps(kit, setup.Palette, set); break;
        }

        int dressing = LookDevRealDressing.Dress(set, kit, setup.Palette, setup.Style, setup.Seed);
        BakeProbe(top.transform, region);
        GameObject hoshino = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharPath), top.transform);
        hoshino.name = "Hoshino_InGame";
        hoshino.transform.localPosition = new Vector3(-2f, heroY, 2.6f) * WorldScale;
        return $"[{region} 거리] 건물 {setup.Front.Length + setup.Far.Length}종 · 유리 면 {faces} · 뒤집힌 삼각형 바로잡음 {_flipped} · 무너뜨린 삼각형 {_removed} · 소품 {props} · 벽 부품 + 데칼 {dressing} · 재질 {LookDevRealMaterials.Count}";
    }

    static int _removed;
    static float _groundEnd = 72f;   // 바닥(Ground) 오른쪽 끝 = 줄 끝 + 20 m
    // 변환 결과는 두 줄이 같이 씀 — 같은 이름을 줄마다 따로 변환하면 메시 파일(지역/이름.asset)이 덮어써져 먼저 놓은 줄이 빈 메시가 됨
    static readonly Dictionary<string, LookDevRealBuildings.Result> _converted = new Dictionary<string, LookDevRealBuildings.Result>();
    static readonly List<(GameObject Go, bool Front, LookDevRealBuildings.Collapse Cut)> _placed = new List<(GameObject, bool, LookDevRealBuildings.Collapse)>();

    // 건물 한 줄: 왼쪽부터 차례로, 줄 길이(약 100 m)가 찰 때까지 목록을 돌려 씀
    //  무너짐이 있으면 그 자리만 따로 변환(같은 모양이라도 무너진 선이 다름) · 재질 돌려 쓰기(Variants)는 건물 순번으로
    static int Row(Setup setup, Transform set, string[] names, float x, float frontAt, bool faceForward)
    {
        int faces = 0;
        for(int i = 0; x < setup.RowEnd && i < names.Length * (setup.Repeat ? 2 : 1); i++)
        {
            string name = names[i % names.Length];
            LookDevRealBuildings.Collapse collapse = setup.Collapse?.Invoke(i, faceForward);
            string key = collapse != null ? $"{name}#{collapse.Seed}" : name;
            if(_converted.TryGetValue(key, out LookDevRealBuildings.Result result) == false)
            {
                (string dir, LookDevRealBuildings.Region def) = setup.Source != null ? setup.Source(name) : (setup.Dir, setup.Def);
                result = LookDevRealBuildings.Convert($"{dir}/{name}.fbx", def, collapse);
                _converted[key] = result;
                faces += result.Faces;
                _flipped += result.Flipped;
                _removed += result.Removed;
            }

            float width = LookDevRealBuildings.Place(result, set, name, x, Curb, frontAt, faceForward);
            GameObject go = set.GetChild(set.childCount - 1).gameObject;
            if(setup.Variants.Count > 0)
            {
                Material[] mats = go.GetComponent<MeshRenderer>().sharedMaterials;
                for(int s = 0; s < mats.Length && s < result.Slots.Length; s++)
                {
                    if(setup.Variants.TryGetValue(result.Slots[s], out Material[] options))
                    {
                        mats[s] = options[(i + (faceForward ? 0 : 1)) % options.Length];
                    }
                }

                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
            }

            _placed.Add((go, faceForward, collapse));
            x += width + setup.Gap;
        }

        return faces;
    }

    // ───────── 지면 ─────────
    static void Ground(LookDevRealKit kit, Transform set, string region)
    {
        if(region == "Ruin")
        {
            RuinGround(kit, set);
            return;
        }

        bool gehenna = region == "Gehenna" || region == "School";   // 학교 = 게헨나 학원 → 같은 돌 포장
        Material road = gehenna
            ? LookDevRealMaterials.Photo("Geh_Road", "cobblestone_pavement", new Color32(112, 104, 96, 255), 0f)
            : LookDevRealMaterials.Photo("Mil_Road", "asphalt_02", new Color32(82, 82, 82, 255), 0f);
        Material walk = gehenna
            ? LookDevRealMaterials.Photo("Geh_Walk", "large_grey_tiles", new Color32(152, 145, 134, 255), 0f)
            : LookDevRealMaterials.Photo("Mil_Walk", "square_concrete_pavers", new Color32(130, 129, 125, 255), 0f);
        Material curb = gehenna
            ? LookDevRealMaterials.Photo("Geh_Curb", "stone_brick_wall_001", new Color32(150, 142, 128, 255), 0f)
            : LookDevRealMaterials.Photo("Mil_Curb", "concrete_floor_01", new Color32(170, 170, 166, 255), 0f);
        Material back = gehenna ? road : LookDevRealMaterials.Photo("Mil_Plaza", "large_grey_tiles", new Color32(144, 144, 140, 255), 0f);
        Material paint = LookDevRealMaterials.Plain("Road_Paint", new Color(0.8f, 0.8f, 0.78f), 0.3f, 0f, 0.2f, 0f);

        const float x0 = -64f;
        float x1 = _groundEnd;
        kit.Block("Road", set, new Vector3(x0, -0.1f, 5.2f), new Vector3(x1, 0f, 14.8f), road);
        kit.Block("Curb_Near", set, new Vector3(x0, 0f, 5f), new Vector3(x1, Curb, 5.2f), curb);
        kit.Block("Curb_Far", set, new Vector3(x0, 0f, 14.8f), new Vector3(x1, Curb, 15f), curb);
        kit.Block("Walk_Near", set, new Vector3(x0, 0f, -0.6f), new Vector3(x1, Curb, 5f), walk);
        kit.Block("Walk_Far", set, new Vector3(x0, 0f, 15f), new Vector3(x1, Curb, 21f), walk);
        kit.Block("Back_Near", set, new Vector3(x0, 0f, -45f), new Vector3(x1, Curb, -0.6f), back);
        kit.Block("Back_Far", set, new Vector3(x0, 0f, 21f), new Vector3(x1, Curb, 60f), back);
        if(gehenna)
        {
            return;   // 돌길 — 차선 없음
        }

        for(float x = x0; x < x1; x += 6f)
        {
            kit.Block("Lane", set, new Vector3(x, 0.002f, 9.92f), new Vector3(x + 3f, 0.006f, 10.08f), paint);
        }

        for(float z = 5.6f; z < 14.6f; z += 1f)
        {
            kit.Block("Zebra", set, new Vector3(18f, 0.002f, z), new Vector3(22f, 0.006f, z + 0.5f), paint);
        }
    }

    // ───────── 소품 ─────────
    static int MillenniumProps(LookDevRealKit kit, LookDevRealKit.Palette p, Transform set)
    {
        int n = 0;
        for(float x = -42f; x < 64f; x += 16f)
        {
            kit.ModernLamp(p, set, new Vector3(x, Curb, 4.45f), 0f);
            kit.ModernLamp(p, set, new Vector3(x + 8f, Curb, 15.55f), 180f);
            n += 2;
        }

        for(float x = 16.5f; x < 24f; x += 1.5f)
        {
            kit.Bollard(p, set, new Vector3(x, Curb, 4.7f));
            n++;
        }

        kit.Vending(p, set, new Vector3(-6.2f, Curb, 0.45f), 0f);
        kit.Vending(p, set, new Vector3(-5.1f, Curb, 0.45f), 0f);
        kit.TrashBin(p, set, new Vector3(-4.2f, Curb, 0.5f));
        kit.Bench(p, set, new Vector3(5f, Curb, 3.7f), 0f);
        kit.Planter(p, set, new Vector3(-11f, Curb, 3.9f), 0f, 3.2f, 1);
        kit.Planter(p, set, new Vector3(10f, Curb, 3.9f), 0f, 3.2f, 2);
        kit.UtilityBox(p, set, new Vector3(13.5f, Curb, 4.2f), 180f);
        kit.SignPost(p, set, new Vector3(16f, Curb, 4.75f), 180f);
        kit.Bench(p, set, new Vector3(-24f, Curb, 3.7f), 0f);
        kit.Planter(p, set, new Vector3(-30f, Curb, 3.9f), 0f, 3.2f, 3);
        return n + 10;
    }

    static int GehennaProps(LookDevRealKit kit, LookDevRealKit.Palette p, Transform set)
    {
        int n = 0;
        for(float x = -40f; x < 64f; x += 12f)
        {
            kit.ClassicLamp(p, set, new Vector3(x, Curb, 4.5f), 0f);
            kit.ClassicLamp(p, set, new Vector3(x + 6f, Curb, 15.5f), 0f);
            n += 2;
        }

        for(float x = -30f; x < 60f; x += 2.4f)
        {
            if(Mathf.Abs(x + 2f) < 3f)
            {
                continue;   // 캐릭터 자리
            }

            kit.Bollard(p, set, new Vector3(x, Curb, 4.75f));
            n++;
        }

        kit.CafeSet(p, set, new Vector3(4.5f, Curb, 2.4f), 0f);
        kit.CafeSet(p, set, new Vector3(7.5f, Curb, 2.6f), 20f);
        kit.CafeSet(p, set, new Vector3(-8.5f, Curb, 2.5f), -10f);
        kit.FlowerBox(p, set, new Vector3(-5f, Curb, 0.4f), 0f, 1);
        kit.FlowerBox(p, set, new Vector3(1.5f, Curb, 0.4f), 0f, 2);
        kit.FlowerBox(p, set, new Vector3(11f, Curb, 0.4f), 0f, 3);
        kit.Bench(p, set, new Vector3(-14f, Curb, 3.8f), 0f);
        kit.Planter(p, set, new Vector3(16f, Curb, 3.9f), 0f, 2.4f, 4);
        kit.TrashBin(p, set, new Vector3(-12f, Curb, 4.1f));
        kit.SignPost(p, set, new Vector3(20f, Curb, 4.7f), 180f);
        kit.UtilityBox(p, set, new Vector3(-20f, Curb, 0.4f), 0f);
        return n + 11;
    }

    // ───────── 지역 재질표 ─────────
    // 밀레니엄 v3 띠(trim_millennium_v3_raw.png.bands.txt) → 슬롯
    static LookDevRealBuildings.Region MillenniumRegion()
    {
        Material panel = LookDevRealMaterials.Photo("Mil_Panel", "concrete_panels", new Color32(194, 194, 189, 255));
        panel.SetFloat("_AlbedoContrast", 0.4f);   // 밀레니엄 = 새 건물 — 사진 얼룩을 옅게
        Color frameWhite = new Color(0.76f, 0.78f, 0.79f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", panel },
            { "led", LookDevRealMaterials.Emissive("Mil_LED", new Color(0.45f, 0.8f, 1f), new Color(0.35f, 1.4f, 3.2f)) },
            { "metal_white", LookDevRealMaterials.Plain("Mil_MetalWhite", new Color(0.74f, 0.76f, 0.77f), 0.55f, 0.6f) },
            { "metal_grey", LookDevRealMaterials.Plain("Mil_MetalGrey", new Color(0.3f, 0.34f, 0.38f), 0.5f, 0.5f) },
            { "slab", Faint(LookDevRealMaterials.Photo("Mil_Slab", "concrete_panels", new Color32(204, 204, 200, 255))) },   // 회반죽 사진은 얼룩이 커서 밀레니엄엔 낡아 보임
            { "rail", LookDevRealMaterials.Glass("Mil_RailGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.05f, 0.11f, 0.18f));
                    m.SetFloat("_InteriorLight", 0.45f);
                    m.SetFloat("_LitChance", 0f);
                    m.SetFloat("_BlindChance", 0f);
                    m.SetFloat("_FurnitureChance", 0f);
                    m.SetFloat("_RoomDepth", 1.5f);
                    m.SetVector("_Pane", new Vector4(1.2f, 0f, 0.04f, 0.04f));
                    m.SetColor("_MullionColor", frameWhite);
                }) },
            { "louver", LookDevRealMaterials.Photo("Mil_Louver", "painted_metal_shutter", new Color32(160, 162, 162, 255)) },
            { "soffit", LookDevRealMaterials.Plain("Mil_Soffit", new Color(0.8f, 0.8f, 0.78f), 0.3f) },
            { "planter", Faint(LookDevRealMaterials.Photo("Mil_Planter", "concrete_floor_01", new Color32(190, 190, 186, 255))) },
            { "panel", panel },
            { "strip", LookDevRealMaterials.Glass("Mil_StripGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.13f, 0.26f));
                    m.SetFloat("_Metallic", 0.4f);
                    m.SetColor("_GlassTint", new Color(0.45f, 0.68f, 0.95f));
                    m.SetVector("_RoomSize", new Vector4(4f, 3.6f, 0f, -1.1f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetVector("_Pane", new Vector4(1.5f, 0f, 0.05f, 0.05f));
                    m.SetColor("_MullionColor", frameWhite);
                }) },
            { "roof_glass", LookDevRealMaterials.Glass("Mil_RoofGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.04f, 0.14f, 0.26f));
                    m.SetFloat("_Metallic", 0.45f);
                    m.SetColor("_GlassTint", new Color(0.5f, 0.75f, 0.95f));
                    m.SetVector("_RoomSize", new Vector4(5f, 4f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 4f);
                    m.SetVector("_Pane", new Vector4(1.25f, 0.85f, 0.05f, 0.05f));
                    m.SetColor("_MullionColor", frameWhite);
                    m.SetFloat("_BlindChance", 0f);
                }) },
            { "lobby", LookDevRealMaterials.Glass("Mil_LobbyGlass", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.07f, 0.12f));
                    m.SetVector("_RoomSize", new Vector4(6f, 5.5f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 8f);
                    m.SetFloat("_LitChance", 0.85f);
                    m.SetFloat("_InteriorLight", 0.3f);
                    m.SetColor("_LitColor", new Color(0.32f, 0.3f, 0.26f));
                    m.SetColor("_GlassTint", new Color(0.62f, 0.76f, 0.88f));
                    m.SetFloat("_BlindChance", 0f);
                    m.SetFloat("_FurnitureChance", 0.8f);
                    m.SetColor("_WallColor", new Color(0.6f, 0.6f, 0.58f));
                    m.SetColor("_FloorColor", new Color(0.42f, 0.42f, 0.41f));
                    m.SetVector("_Pane", new Vector4(1.8f, 0f, 0.06f, 0.06f));
                    m.SetColor("_MullionColor", frameWhite);
                }) },
            { "screen", LookDevRealMaterials.Emissive("Mil_Screen", new Color(0.04f, 0.08f, 0.12f), new Color(0.25f, 0.6f, 1.0f)) },
            { "curtain", LookDevRealMaterials.Glass("Mil_CurtainWall", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.05f, 0.15f, 0.3f));
                    m.SetFloat("_Metallic", 0.45f);
                    m.SetFloat("_Smoothness", 0.93f);
                    m.SetColor("_GlassTint", new Color(0.42f, 0.66f, 0.95f));
                    m.SetVector("_RoomSize", new Vector4(4f, 3.6f, 0f, 0f));
                    m.SetFloat("_RoomDepth", 6f);
                    m.SetVector("_Pane", new Vector4(1.5f, 0f, 0.05f, 0.05f));
                    m.SetVector("_Spandrel", new Vector4(0.63f, 0.19f, 0f, 0f));
                    m.SetColor("_SpandrelColor", new Color(0.08f, 0.16f, 0.28f));
                    m.SetColor("_MullionColor", frameWhite);
                }) },
            { "roof", LookDevRealMaterials.Photo("Mil_Roof", "large_grey_tiles", new Color32(160, 160, 156, 255), 0f) },
        };
        return new LookDevRealBuildings.Region
        {
            Name = "Millennium",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_millennium_v3_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "LED 줄", "led" }, { "흰 금속", "metal_white" }, { "회청 금속", "metal_grey" }, { "흰 슬래브 끝", "slab" },
                { "유리 난간", "rail" }, { "설비 루버", "louver" }, { "캐노피 밑면", "soffit" }, { "화단", "planter" },
                { "흰 외벽 판", "panel" }, { "흰 큰 판", "panel" }, { "띠창", "strip" }, { "경사 유리 지붕", "roof_glass" },
                { "로비 판유리 + 자동문", "lobby" }, { "스크린 · 로고", "screen" }, { "커튼월 한 층", "curtain" }, { "옥상 바닥", "roof" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "rail", "strip", "roof_glass", "lobby", "curtain" },
            FrontSlots = new HashSet<string> { "lobby" },
        };
    }

    // 게헨나 목조 골조(medieval_wood) — 원작 거리 이미지의 짙은 적갈색이 기본
    static Material TimberRed => LookDevRealMaterials.Photo("Geh_TimberRed", "medieval_wood", new Color32(88, 44, 36, 255), 0.4f, 1f);
    static Material TimberBrown => LookDevRealMaterials.Photo("Geh_TimberBrown", "medieval_wood", new Color32(66, 46, 36, 255), 0.4f, 1f);
    static Material TimberNavy => LookDevRealMaterials.Photo("Geh_TimberNavy", "medieval_wood", new Color32(40, 42, 66, 255), 0.4f, 1f);

    // 마스크 R(금속 맵)을 그대로 쓰게 — Photo 는 비금속(_Metallic 0)이 기본
    static Material Metal(Material m)
    {
        m.SetFloat("_Metallic", 1f);
        return m;
    }

    static Material Faint(Material m)
    {
        m.SetFloat("_AlbedoContrast", 0.4f);
        return m;
    }

    // 게헨나 띠(trim_gehenna_raw.png.bands.txt) → 슬롯
    static LookDevRealBuildings.Region GehennaRegion()
    {
        Material plaster = LookDevRealMaterials.Photo("Geh_Plaster", "white_plaster_02", new Color32(212, 202, 182, 255));
        Color frame = new Color(0.85f, 0.83f, 0.79f);
        Dictionary<string, Material> slots = new Dictionary<string, Material>
        {
            { "default", plaster },
            // 12-07 단색 → 사진 재질(원작 거리 톤: 흰 회반죽 + 적갈색 골조 + 자홍 · 보라 지붕)
            { "gold", Metal(LookDevRealMaterials.Photo("Geh_Gold", "metal_plate_02", new Color32(186, 146, 76, 255), 0.3f, 1f)) },
            { "iron", LookDevRealMaterials.Photo("Geh_Iron", "green_metal_rust", new Color32(36, 56, 46, 255), 0.4f, 1f) },
            { "frame", LookDevRealMaterials.Photo("Geh_Frame", "white_planks_clean", new Color32(216, 212, 202, 255), 0.4f, 1f) },
            { "wood", LookDevRealMaterials.Photo("Geh_Wood", "brown_planks_03", new Color32(92, 62, 42, 255), 0.5f, 1f) },
            { "timber_pink", TimberRed },
            { "timber_navy", TimberRed },
            { "cornice", LookDevRealMaterials.Photo("Geh_Cornice", "white_plaster_02", new Color32(222, 215, 200, 255)) },
            { "brick", LookDevRealMaterials.Photo("Geh_Brick", "red_brick_03", new Color32(128, 72, 58, 255)) },
            { "stone", LookDevRealMaterials.Photo("Geh_Stone", "stone_brick_wall_001", new Color32(158, 148, 132, 255)) },
            { "sign", LookDevRealMaterials.Photo("Geh_Sign", "black_painted_planks", new Color32(78, 38, 88, 255), 0.3f, 1f) },
            { "awning", LookDevRealMaterials.Photo("Geh_Awning", "denim_fabric_04", new Color32(122, 30, 64, 255), 0f, 1f) },
            { "leaf", LookDevRealMaterials.Photo("Geh_Leaf", "forest_leaves_02", new Color32(56, 82, 38, 255), 0f, 1f) },
            { "window", LookDevRealMaterials.Glass("Geh_Window", m =>
                {
                    m.SetColor("_BaseColor", new Color(0.03f, 0.035f, 0.045f));
                    m.SetVector("_RoomSize", new Vector4(3.5f, 3f, 0f, -0.9f));
                    m.SetFloat("_RoomDepth", 4.5f);
                    m.SetColor("_WallColor", new Color(0.8f, 0.72f, 0.62f));
                    m.SetColor("_FloorColor", new Color(0.4f, 0.28f, 0.2f));
                    m.SetColor("_BlindColor", new Color(0.78f, 0.7f, 0.6f));
                    m.SetFloat("_BlindChance", 0.5f);
                    m.SetFloat("_BlindSlat", 0.12f);
                    m.SetColor("_LitColor", new Color(0.65f, 0.5f, 0.32f));
                    m.SetVector("_Pane", new Vector4(0.6f, 0.8f, 0.05f, 0.04f));
                    m.SetColor("_MullionColor", frame);
                    m.SetFloat("_MullionMetal", 0f);
                }) },
            { "shop", LookDevRealMaterials.Glass("Geh_ShopWindow", m =>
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
                    m.SetVector("_Pane", new Vector4(1.2f, 0f, 0.06f, 0.05f));
                    m.SetColor("_MullionColor", new Color(0.08f, 0.17f, 0.13f));
                }) },
            { "slate", LookDevRealMaterials.Photo("Geh_Slate", "roof_slates_03", new Color32(96, 66, 104, 255), 0.2f, 1f) },     // 보라
            { "slate2", LookDevRealMaterials.Photo("Geh_Slate2", "roof_slates_03", new Color32(124, 60, 94, 255), 0.2f, 1f) },  // 자홍
            { "plaster", plaster },
        };
        return new LookDevRealBuildings.Region
        {
            Name = "Gehenna",
            BandsPath = "docs/08_Field/Concept/WorldArt/trim_gehenna_raw.png.bands.txt",
            BandToSlot = new Dictionary<string, string>
            {
                { "금색 장식", "gold" }, { "녹색 철제", "iron" }, { "흰 창틀 도장", "frame" }, { "꽃 상자 나무", "wood" },
                { "자홍 골조", "timber_pink" }, { "남보라 골조", "timber_navy" }, { "처마 몰딩 (덴틸)", "cornice" }, { "굴뚝 벽돌", "brick" },
                { "마름돌", "stone" }, { "간판 바탕 (보라)", "sign" }, { "차양 천", "awning" }, { "잎 · 꽃", "leaf" },
                { "창 유리", "window" }, { "쇼윈도 유리", "shop" }, { "슬레이트 (보라)", "slate" }, { "슬레이트 (자홍)", "slate2" },
                { "회반죽", "plaster" },
            },
            Slots = slots,
            GlassSlots = new HashSet<string> { "window", "shop" },
            FrontSlots = new HashSet<string> { "shop", "awning" },
        };
    }

    // ───────── 부품 재질 ─────────
    static LookDevRealKit.Palette MillenniumPalette()
    {
        Material steel = LookDevRealMaterials.Plain("Kit_Steel", new Color(0.44f, 0.46f, 0.48f), 0.5f, 0.7f);
        return new LookDevRealKit.Palette
        {
            Pole = steel,
            Steel = steel,
            Lamp = LookDevRealMaterials.Emissive("Kit_LampLED", new Color(0.9f, 0.9f, 0.88f), new Color(0.5f, 0.5f, 0.46f)),
            Bollard = LookDevRealMaterials.Plain("Kit_Bollard", new Color(0.56f, 0.58f, 0.6f), 0.6f, 0.8f),
            Accent = LookDevRealMaterials.Plain("Kit_Reflector", new Color(0.85f, 0.86f, 0.86f), 0.7f),
            Wood = LookDevRealMaterials.Photo("Kit_Wood", "fine_grained_wood", new Color32(124, 92, 64, 255), 0.3f, 1f),
            Concrete = LookDevRealMaterials.Photo("Kit_Concrete", "concrete_floor_01", new Color32(176, 176, 172, 255)),
            Leaf = LookDevRealMaterials.Plain("Kit_Leaf", new Color(0.13f, 0.24f, 0.08f), 0.2f, 0f, 1f, 0f),
            Flower = null,
            Paint = LookDevRealMaterials.Plain("Kit_WhitePaint", new Color(0.86f, 0.87f, 0.88f), 0.5f),
            Screen = LookDevRealMaterials.Emissive("Kit_VendScreen", new Color(0.4f, 0.45f, 0.5f), new Color(0.55f, 0.6f, 0.65f)),
            Dark = LookDevRealMaterials.Plain("Kit_Dark", new Color(0.06f, 0.065f, 0.07f), 0.4f),
            Sign = LookDevRealMaterials.Plain("Kit_SignBlue", new Color(0.08f, 0.28f, 0.6f), 0.5f),
            Unit = LookDevRealMaterials.Plain("Kit_UnitIvory", new Color(0.8f, 0.8f, 0.77f), 0.4f),
            SignFace = LookDevRealMaterials.Emissive("Kit_SignLight", new Color(0.86f, 0.9f, 0.94f), new Color(0.45f, 0.55f, 0.7f)),
        };
    }

    static LookDevRealKit.Palette GehennaPalette()
    {
        Material iron = LookDevRealMaterials.Photo("Kit_GreenIron", "green_metal_rust", new Color32(36, 56, 46, 255), 0.4f, 1f);
        return new LookDevRealKit.Palette
        {
            Pole = iron,
            Steel = iron,
            Lamp = LookDevRealMaterials.Emissive("Kit_LampWarm", new Color(0.95f, 0.88f, 0.7f), new Color(0.75f, 0.58f, 0.32f)),
            Bollard = LookDevRealMaterials.Photo("Kit_BlackIron", "green_metal_rust", new Color32(30, 31, 33, 255), 0.4f, 1f),
            Accent = Metal(LookDevRealMaterials.Photo("Kit_Gold", "metal_plate_02", new Color32(186, 146, 76, 255), 0.3f, 1f)),
            Wood = LookDevRealMaterials.Photo("Kit_DarkWood", "brown_planks_03", new Color32(86, 58, 40, 255), 0.3f, 1f),
            Concrete = LookDevRealMaterials.Photo("Kit_Stone", "stone_brick_wall_001", new Color32(158, 148, 132, 255)),
            Leaf = LookDevRealMaterials.Photo("Kit_GehLeaf", "forest_leaves_02", new Color32(52, 78, 36, 255), 0f, 1f),
            Flower = LookDevRealMaterials.Photo("Kit_Flower", "forest_leaves_02", new Color32(150, 40, 92, 255), 0f, 1f),
            Paint = LookDevRealMaterials.Photo("Kit_MagentaPaint", "black_painted_planks", new Color32(104, 40, 72, 255), 0.3f, 1f),
            Screen = LookDevRealMaterials.Emissive("Kit_WarmScreen", new Color(0.5f, 0.45f, 0.4f), new Color(0.6f, 0.5f, 0.35f)),
            Dark = LookDevRealMaterials.Plain("Kit_Dark", new Color(0.06f, 0.065f, 0.07f), 0.4f),
            Sign = LookDevRealMaterials.Photo("Kit_SignPurple", "black_painted_planks", new Color32(72, 34, 82, 255), 0.3f, 1f),
            Unit = LookDevRealMaterials.Photo("Kit_UnitGrey", "painted_metal_shutter", new Color32(146, 146, 140, 255), 0.4f, 1f),
            SignFace = LookDevRealMaterials.Photo("Kit_SignBoard", "black_painted_planks", new Color32(80, 36, 92, 255), 0.3f, 1f),
        };
    }

    // 캐릭터 기준 구도(다른 시험과 같은 오프셋) + 길 건너 · 길 따라 눈높이
    static (string Name, Vector3 Position, Vector3 Target, float Fov)[] Shots(string region)
    {
        Vector3 c = GameObject.Find(RootName(region)).transform.Find("Hoshino_InGame").position;
        Vector3 o = RootPosition(region);
        float s = WorldScale;
        return new[]
        {
            ("game", c + new Vector3(0f, 4f, 5f), c + new Vector3(0f, 0.9f, 0f), 60f),
            ("talk", c + new Vector3(1.2f, 1.3f, 3.4f), c + new Vector3(-0.4f, 2.6f, -6f), 45f),
            ("street", o + new Vector3(-6f, 1.7f, 18.5f) * s, o + new Vector3(2f, 5f, 0f) * s, 55f),
            ("along", o + new Vector3(-34f, 1.7f, 10f) * s, o + new Vector3(0f, 4f, 2f) * s, 60f),
            region == "Ruin"   // 건너편 줄이 높아(16 ~ 20 층) 위에서 넘겨다봄
                ? ("overview", o + new Vector3(-14f, 78f, 92f) * s, o + new Vector3(5f, 14f, -2f) * s, 55f)
                : ("overview", o + new Vector3(-10f, 40f, 85f) * s, o + new Vector3(5f, 12f, -5f) * s, 55f),
        };
    }

    static void BakeProbe(Transform top, string region)
    {
        GameObject go = new GameObject($"ReflectionProbe_{region}", typeof(ReflectionProbe));   // 에디터 도구의 씬 구성
        go.transform.SetParent(top, false);
        go.transform.localPosition = new Vector3(0f, 6f, 10f) * WorldScale;
        ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Custom;
        probe.size = new Vector3(130f, 50f, 70f) * WorldScale;
        probe.boxProjection = false;   // 박스 투영은 높은 유리에 바닥 광장이 비쳐 '뚫린 것처럼' 보임
        probe.resolution = 512;
        probe.importance = 2;
        string path = $"Assets/Scenes/LookDev/LookDev_Millennium/ReflectionProbe_Real{region}.exr";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        Lightmapping.BakeReflectionProbe(probe, path);
        AssetDatabase.ImportAsset(path);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }
}
