using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 지역별 실사화 동네 씬 (12-07) — 지금까지 만든 실사화 건물을 지역마다 새 씬 하나에 '종류별 한 채씩' 세움
//  · 유저 결정: 배치 = 작은 동네 블록(큰길 하나 + 골목 하나가 만나는 교차로) · 높이 변형은 빼고 종류별 하나 · 묶음:
//      게헨나 = 게헨나 11 + 게헨나 학원 7 / 아비도스 = 주택가 · 철도 시설 + 모래 덮인 시가지 7 + 랜드마크 5
//      밀레니엄 = 오피스 10 + 상가 · 주거 6 + 랜드마크 5 / 시가지 = 10 + 랜드마크 4 / 파괴된 도시 = 무너진 시가지 10 + 랜드마크 4
//  · 배치 규칙: 일반 건물 = 큰길 네 줄(교차로 왼쪽 · 오른쪽 × 길 양쪽)에 차례로 나눠, 교차로에서 바깥으로 채움
//              랜드마크 = 골목 네 줄(교차로 위 · 아래 × 길 양쪽), 큰길 건물 깊이보다 뒤에서 시작(모퉁이 겹침 방지)
//  · 골목 줄은 '돌린 좌표틀' 안에서 큰길과 같은 규칙(앞줄 정면 = 0 · 건너편 = 20.5)으로 세움 → 기존 Place · 꾸밈(Dress)을 그대로 씀
//  · 바닥 = 교차로 네 모퉁이마다 보도 L 자 + 연석 + 뒤 땅(겹침 없는 직사각형), 재질은 지역 거리 세트와 같음
//  · 조명 = 지금 LookDev_Millennium 의 LookRig · 하늘 · 환경광 · 카메라 값을 그대로 복사, 반사 프로브는 씬 폴더에 새로 구움
//  · 메시 에셋은 지역 이름 앞에 Scene_ 을 붙여 따로 저장 — 같은 이름이면 LookDev_Millennium 거리 세트의 메시를 지우고 새로 만들어 그쪽 참조가 끊김
//  쉽게 말하면: 거리 한 줄 세트를 '네거리 한 블록'으로 넓혀, 지역마다 동네 하나씩 따로 저장한 것
public static partial class LookDevRealStreet
{
    const string RegionSceneDir = "Assets/Scenes/LookDev/Region";
    const string SourceScene = "Assets/Scenes/LookDev/LookDev_Millennium.unity";
    const float SideX = 24f;          // 골목 중심 x(세트 좌표) — 주인공(x = −2)은 교차로 왼쪽 큰길 보도
    const float MainLength = 150f;    // 교차로에서 큰길 한쪽 줄 길이
    const float SideLength = 220f;    // 골목 한쪽 줄 길이

    sealed class SceneDef
    {
        public string Name;
        public Setup Main;   // 팔레트 · 꾸밈 · 무너짐 · 재질 돌려 쓰기
        public List<(string Prefix, string Dir, LookDevRealBuildings.Region Def)> Sources = new List<(string, string, LookDevRealBuildings.Region)>();
        public string[] General;
        public string[] Marks;
        public string GroundKind;   // geh · aby · mil · ruin
        public string Hole;         // 바닥을 비울 건물(지하철 입구)
    }

    // ───────── 지역 설정 ─────────
    static SceneDef MakeSceneDef(string scene)
    {
        SceneDef d = new SceneDef { Name = scene };
        switch(scene)
        {
            case "Gehenna":
            {
                Setup g = MakeSetup("Gehenna");
                Setup s = MakeSetup("School");
                d.Main = g;
                d.Sources.Add(("school_", s.Dir, s.Def));
                d.Sources.Add(("", g.Dir, g.Def));
                Merge(g.Variants, s.Variants);
                d.General = new[] { "gehenna_01_narrow", "gehenna_02_corner", "gehenna_03_row", "gehenna_04_inn", "gehenna_05_bakery", "gehenna_06_clock",
                    "gehenna_07_arch", "gehenna_08_arcade", "gehenna_09_mansard", "gehenna_10_workshop", "gehenna_house_a" };
                d.Marks = new[] { "school_07_main", "school_02_chapel", "school_04_hall", "school_01_dorm", "school_03_tower", "school_05_cafe", "school_06_stand" };
                d.GroundKind = "geh";
                break;
            }
            case "Abydos":
            {
                Setup t = MakeSetup("AbydosTown");
                (string cityDir, LookDevRealBuildings.Region cityDef) = t.Source("city_");
                d.Main = t;
                d.Sources.Add(("city_", cityDir, cityDef));
                d.Sources.Add(("", t.Dir, t.Def));
                d.General = new[] { "abydos_04_shophouse_2f", "city_01_shophouse_3f", "abydos_01_house_1f", "abydos_05_bathhouse", "city_10_store_1f", "abydos_02_house_2f",
                    "city_03_neighborhood_5f", "abydos_03_apartment_wood", "city_02_villa_4f", "abydos_09_warehouse", "city_04_zakkyo_7f", "abydos_10a_signal_box",
                    "city_05_corner_6f", "abydos_10b_water_tower", "city_09_apartment_10f", "abydos_10c_crossing" };
                d.Marks = new[] { "abydos_L1_school_main", "abydos_L2_station", "abydos_L3_arcade", "abydos_L4_ruins", "abydos_L5_festival" };
                d.GroundKind = "aby";
                break;
            }
            case "Millennium":
            {
                Setup m = MakeSetup("MillenniumTown");
                d.Main = m;
                d.Sources.Add(("", m.Dir, m.Def));
                d.General = new[] { "mil3_20_corner_cafe", "mil3_04_office_low", "mil3_19_shop_row", "mil3_03_office_m", "mil3_21_mixed_use", "mil3_10_pavilion",
                    "mil3_17_residence_tower", "mil3_02_office_l", "mil3_16_student_dorm", "mil3_08_cube_office", "mil3_18_terrace_housing", "mil3_06_navy_tower",
                    "mil3_05_slim_trio", "mil3_09_folded_lab", "mil3_07_wedge", "mil3_01_stepped_tower" };
                d.Marks = new[] { "mil3_L1_main_tower", "mil3_L2_dome_lab", "mil3_L3_spire_plaza", "mil3_L4_screen_plaza", "mil3_L5_hangar" };
                d.GroundKind = "mil";
                break;
            }
            case "City":
            {
                // 12-07 유저: 일반 건물 = 서울 모티브 11종(seoul_*), 랜드마크 = 기존 시가지 4종
                Setup se = SeoulSetup();
                Setup cm = MakeSetup("CityMark");
                d.Main = se;
                d.Sources.Add(("city_L", cm.Dir, cm.Def));
                d.Sources.Add(("", se.Dir, se.Def));
                d.General = SeoulTypes;
                d.Marks = new[] { "city_L1_schale", "city_L2_central_station", "city_L3_federal_tower", "city_L4_department_store" };
                d.GroundKind = "mil";
                break;
            }
            case "Ruin":
            {
                Setup r = MakeSetup("Ruin");
                Setup rm = MakeSetup("RuinMark");
                d.Main = r;
                d.Sources.Add(("ruin_L", rm.Dir, rm.Def));
                d.Sources.Add(("", r.Dir, r.Def));
                d.General = CityTypes;
                d.Marks = new[] { "ruin_L1_ai_datacenter", "ruin_L2_tilted_tower", "ruin_L3_outpost", "ruin_L4_subway_entrance" };
                d.GroundKind = "ruin";
                d.Hole = "ruin_L4_subway_entrance";
                break;
            }
            default:
                throw new System.ArgumentException($"지역 이름 {scene} 없음 (Gehenna · Abydos · Millennium · City · Ruin)");
        }

        foreach((string _, string _, LookDevRealBuildings.Region def) in d.Sources)
        {
            if(def.Name.StartsWith("Scene_") == false)
            {
                def.Name = $"Scene_{def.Name}";   // 메시 저장 폴더를 거리 세트와 따로
            }
        }

        return d;
    }

    // 시가지 10 종 — 높이 변형 중 하나씩
    static readonly string[] CityTypes =
    {
        "city_01_shophouse_3f", "city_10_store_2f", "city_02_villa_4f", "city_03_neighborhood_5f", "city_05_corner_6f",
        "city_04_zakkyo_7f", "city_06_concrete_office_8f", "city_09_apartment_10f", "city_08_mixed_use_14f", "city_07_glass_tower_16f",
    };

    static void Merge(Dictionary<string, Material[]> into, Dictionary<string, Material[]> from)
    {
        foreach(KeyValuePair<string, Material[]> kv in from)
        {
            if(into.ContainsKey(kv.Key) == false)
            {
                into[kv.Key] = kv.Value;
            }
        }
    }

    // ───────── 씬 만들기 ─────────
    public static string BuildRegionScene(string scene)
    {
        Look look = CaptureLook();
        SceneDef def = MakeSceneDef(scene);
        UnityEngine.SceneManagement.Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ApplyLook(look);

        GameObject top = new GameObject($"Region_{scene}");   // 에디터 도구의 씬 구성
        Transform set = new GameObject("Set").transform;
        set.SetParent(top.transform, false);
        set.localScale = Vector3.one * WorldScale;
        Transform north = Frame(set, "Side_North", -90f, new Vector3(SideX + 10f, 0f, 10f));
        Transform south = Frame(set, "Side_South", 90f, new Vector3(SideX - 10f, 0f, 10f));

        _flipped = 0;
        _removed = 0;
        _placed.Clear();
        _converted.Clear();
        _variantIndex = 0;

        // 큰길 네 줄: 일반 건물을 돌려 나눔(교차로에 가까운 자리부터)
        List<string>[] mainRows = Deal(def.General, 4);
        List<string> overflow = new List<string>();
        float leftEnd = SideX - 11f, rightStart = SideX + 11f;
        overflow.AddRange(PlaceRow(def, set, mainRows[0], leftEnd - MainLength, leftEnd, 0f, true, -1));
        overflow.AddRange(PlaceRow(def, set, mainRows[1], rightStart, rightStart + MainLength, 0f, true, 1));
        overflow.AddRange(PlaceRow(def, set, mainRows[2], leftEnd - MainLength, leftEnd, 20.5f, false, -1));
        overflow.AddRange(PlaceRow(def, set, mainRows[3], rightStart, rightStart + MainLength, 20.5f, false, 1));
        int mainCount = _placed.Count;

        // 골목 네 줄: 랜드마크(+ 큰길에 못 들어간 것). 큰길 건물 깊이 뒤에서 시작
        (float zMin, float zMax) = ZRange(set, 0, mainCount);
        float startN = zMax - 10f + 4f;      // 북쪽 틀: 틀 x' = 세트 z − 10
        float startS = 10f - zMin + 4f;      // 남쪽 틀: 틀 x' = 10 − 세트 z
        List<string> side = new List<string>(def.Marks);
        side.AddRange(overflow);
        List<string>[] sideRows = Deal(side.ToArray(), 4);
        List<string> left = new List<string>();
        left.AddRange(PlaceRow(def, north, sideRows[0], startN, startN + SideLength, 0f, true, 1));
        left.AddRange(PlaceRow(def, south, sideRows[1], startS, startS + SideLength, 0f, true, 1));
        left.AddRange(PlaceRow(def, north, sideRows[2], startN, startN + SideLength, 20.5f, false, 1));
        left.AddRange(PlaceRow(def, south, sideRows[3], startS, startS + SideLength, 20.5f, false, 1));

        // 바닥(자리가 다 정해진 뒤 — 크기 · 지하철 구멍)
        (float allZMin, float allZMax) = ZRange(set, 0, _placed.Count);
        (float xMin, float xMax) = XRange(set);
        LookDevRealKit kit = new LookDevRealKit();
        Rect hole = def.Hole != null ? Footprint(set, def.Hole) : default;
        BlockGround(kit, set, def.GroundKind, xMin - 12f, xMax + 12f, allZMin - 12f, allZMax + 12f, hole);

        // 소품(지역 거리 세트 그대로) — 골목 차도 위에 떨어진 것은 뺌
        int before = set.childCount;
        int props = Props(def, kit, set);
        props -= ClearSideRoad(set, before);

        int dressing = LookDevRealDressing.Dress(set, kit, def.Main.Palette, def.Main.Style, def.Main.Seed)
                     + LookDevRealDressing.Dress(north, kit, def.Main.Palette, def.Main.Style, def.Main.Seed + 1)
                     + LookDevRealDressing.Dress(south, kit, def.Main.Palette, def.Main.Style, def.Main.Seed + 2);

        GameObject hoshino = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharPath), top.transform);
        hoshino.name = "Hoshino_InGame";
        hoshino.transform.localPosition = new Vector3(-2f, Curb, 2.6f) * WorldScale;
        hoshino.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);   // 교차로 쪽을 봄
        PlaceCamera(look, top.transform, hoshino.transform);

        string folder = $"{RegionSceneDir}/Real_{scene}";
        System.IO.Directory.CreateDirectory(folder);
        BakeSceneProbe(top.transform, $"{folder}/ReflectionProbe.exr");
        string path = $"{RegionSceneDir}/Real_{scene}.unity";
        EditorSceneManager.SaveScene(s, path);
        return $"[{scene} 동네] {path} · 건물 {_placed.Count}채(큰길 {mainCount} · 골목 {_placed.Count - mainCount}) · 못 놓음 {left.Count}{(left.Count > 0 ? " (" + string.Join(", ", left) + ")" : "")}"
             + $" · 뒤집힘 {_flipped} · 무너뜨린 삼각형 {_removed} · 소품 {props} · 꾸밈 {dressing}";
    }

    static Transform Frame(Transform set, string name, float yaw, Vector3 at)
    {
        Transform t = new GameObject(name).transform;   // 에디터 도구의 씬 구성
        t.SetParent(set, false);
        t.localPosition = at;
        t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return t;
    }

    static List<string>[] Deal(string[] names, int n)
    {
        List<string>[] rows = new List<string>[n];
        for(int i = 0; i < n; i++)
        {
            rows[i] = new List<string>();
        }

        for(int i = 0; i < names.Length; i++)
        {
            rows[i % n].Add(names[i]);
        }

        return rows;
    }

    static int _variantIndex;

    // 한 줄: dir = +1 이면 x0 부터 오른쪽으로, −1 이면 x1 부터 왼쪽으로(교차로에서 바깥으로). 줄에 안 들어가는 건물은 돌려줌(빈 줄이면 크더라도 놓음)
    static List<string> PlaceRow(SceneDef def, Transform parent, List<string> names, float x0, float x1, float frontAt, bool faceForward, int dir)
    {
        List<string> rest = new List<string>();
        float cursor = dir > 0 ? x0 : x1;
        int placed = 0;
        foreach(string name in names)
        {
            (string folder, LookDevRealBuildings.Region region) = SourceOf(def, name);
            LookDevRealBuildings.Collapse collapse = def.Main.Collapse != null && name.StartsWith("city_") ? def.Main.Collapse(_variantIndex, faceForward) : null;
            string key = collapse != null ? $"{name}#{collapse.Seed}" : name;
            if(_converted.TryGetValue(key, out LookDevRealBuildings.Result result) == false)
            {
                result = LookDevRealBuildings.Convert($"{folder}/{name}.fbx", region, collapse);
                _converted[key] = result;
                _flipped += result.Flipped;
                _removed += result.Removed;
            }

            float width = Width(result, faceForward);
            float x = dir > 0 ? cursor : cursor - width;
            if(placed > 0 && (dir > 0 ? x + width > x1 : x < x0))
            {
                rest.Add(name);
                continue;
            }

            LookDevRealBuildings.Place(result, parent, name, x, Curb, frontAt, faceForward);
            GameObject go = parent.GetChild(parent.childCount - 1).gameObject;
            ApplyVariants(def.Main, result, go, _variantIndex + (faceForward ? 0 : 1));
            _placed.Add((go, faceForward, collapse));
            _variantIndex++;
            placed++;
            cursor = dir > 0 ? x + width + def.Main.Gap + 2f : x - def.Main.Gap - 2f;
        }

        return rest;
    }

    static (string Dir, LookDevRealBuildings.Region Def) SourceOf(SceneDef def, string name)
    {
        foreach((string prefix, string dir, LookDevRealBuildings.Region region) in def.Sources)
        {
            if(name.StartsWith(prefix))
            {
                return (dir, region);
            }
        }

        throw new System.ArgumentException(name);
    }

    // Place 와 같은 규칙(정면을 원하는 쪽으로 90° 단위 회전)으로 놓았을 때 폭
    static float Width(LookDevRealBuildings.Result result, bool faceForward)
    {
        Vector3 want = faceForward ? Vector3.forward : Vector3.back;
        float yaw = Mathf.Round(Vector3.SignedAngle(result.Front, want, Vector3.up) / 90f) * 90f;
        Vector3 size = result.Mesh.bounds.size;
        return Mathf.Abs(Mathf.Round(yaw / 90f)) % 2 == 1 ? size.z : size.x;
    }

    static void ApplyVariants(Setup setup, LookDevRealBuildings.Result result, GameObject go, int i)
    {
        if(setup.Variants.Count == 0)
        {
            return;
        }

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        Material[] mats = renderer.sharedMaterials;
        for(int s = 0; s < mats.Length && s < result.Slots.Length; s++)
        {
            if(setup.Variants.TryGetValue(result.Slots[s], out Material[] options))
            {
                mats[s] = options[i % options.Length];
            }
        }

        renderer.sharedMaterials = mats;
    }

    static (float Min, float Max) ZRange(Transform set, int from, int to)
    {
        float min = 0f, max = 20.5f;
        for(int i = from; i < to; i++)
        {
            Bounds b = _placed[i].Go.GetComponent<MeshRenderer>().bounds;
            Vector3 lo = set.InverseTransformPoint(b.min), hi = set.InverseTransformPoint(b.max);
            min = Mathf.Min(min, Mathf.Min(lo.z, hi.z));
            max = Mathf.Max(max, Mathf.Max(lo.z, hi.z));
        }

        return (min, max);
    }

    static (float Min, float Max) XRange(Transform set)
    {
        float min = -10f, max = SideX + 20f;
        foreach((GameObject go, bool _, LookDevRealBuildings.Collapse _) in _placed)
        {
            Bounds b = go.GetComponent<MeshRenderer>().bounds;
            Vector3 lo = set.InverseTransformPoint(b.min), hi = set.InverseTransformPoint(b.max);
            min = Mathf.Min(min, Mathf.Min(lo.x, hi.x));
            max = Mathf.Max(max, Mathf.Max(lo.x, hi.x));
        }

        return (min, max);
    }

    // ───────── 바닥: 네거리 ─────────
    //  큰길 = z 5.2 ~ 14.8(중심 10) · 골목 = x SideX ± 4.8. 모퉁이마다 보도 L 자(큰길 쪽 · 골목 쪽) + 연석 L 자 + 뒤 땅 — 서로 안 겹치는 직사각형
    static void BlockGround(LookDevRealKit kit, Transform set, string kind, float x0, float x1, float z0, float z1, Rect hole)
    {
        (Material road, Material walk, Material curb, Material back, Material paint) = GroundMaterials(kind, set);
        float s = SideX;
        kit.Block("Road_Main", set, new Vector3(x0, -0.1f, 5.2f), new Vector3(x1, 0f, 14.8f), road);
        kit.Block("Road_Side", set, new Vector3(s - 4.8f, -0.1f, z0), new Vector3(s + 4.8f, 0f, 5.2f), road);
        kit.Block("Road_Side", set, new Vector3(s - 4.8f, -0.1f, 14.8f), new Vector3(s + 4.8f, 0f, z1), road);
        foreach(int sx in new[] { -1, 1 })
        {
            float ax0 = sx < 0 ? x0 : s + 5f, ax1 = sx < 0 ? s - 5f : x1;                   // 큰길 보도 x
            float cx0 = sx < 0 ? x0 : s + 4.8f, cx1 = sx < 0 ? s - 4.8f : x1;               // 큰길 연석 x
            float bx0 = sx < 0 ? s - 10.6f : s + 5f, bx1 = sx < 0 ? s - 5f : s + 10.6f;     // 골목 보도 x
            float kx0 = sx < 0 ? s - 5f : s + 4.8f, kx1 = sx < 0 ? s - 4.8f : s + 5f;       // 골목 연석 x
            float lx0 = sx < 0 ? x0 : s + 10.6f, lx1 = sx < 0 ? s - 10.6f : x1;             // 뒤 땅 x
            // 남쪽(앞줄 쪽)
            kit.Block("Walk", set, new Vector3(ax0, 0f, -0.6f), new Vector3(ax1, Curb, 5f), walk);
            kit.Block("Curb", set, new Vector3(cx0, 0f, 5f), new Vector3(cx1, Curb, 5.2f), curb);
            kit.Block("Walk", set, new Vector3(bx0, 0f, z0), new Vector3(bx1, Curb, -0.6f), walk);
            kit.Block("Curb", set, new Vector3(kx0, 0f, z0), new Vector3(kx1, Curb, 5f), curb);
            BackBlock(kit, set, "Back", lx0, lx1, z0, -0.6f, hole, back);
            // 북쪽(건너편 줄 쪽)
            kit.Block("Walk", set, new Vector3(ax0, 0f, 15f), new Vector3(ax1, Curb, 21f), walk);
            kit.Block("Curb", set, new Vector3(cx0, 0f, 14.8f), new Vector3(cx1, Curb, 15f), curb);
            kit.Block("Walk", set, new Vector3(bx0, 0f, 21f), new Vector3(bx1, Curb, z1), walk);
            kit.Block("Curb", set, new Vector3(kx0, 0f, 15f), new Vector3(kx1, Curb, z1), curb);
            BackBlock(kit, set, "Back", lx0, lx1, 21f, z1, hole, back);
        }

        if(paint == null)
        {
            return;   // 돌길 — 차선 없음
        }

        System.Random r = new System.Random(5);
        for(float x = x0; x < x1; x += 6f)
        {
            if(Mathf.Abs(x + 1.5f - s) < 12f || (kind == "ruin" && r.NextDouble() < 0.3))
            {
                continue;
            }

            kit.Block("Lane", set, new Vector3(x, 0.012f, 9.92f), new Vector3(x + 3f, 0.022f, 10.08f), paint);
        }

        for(float z = z0; z < z1; z += 6f)
        {
            if(z + 3f > 1f && z < 19f)
            {
                continue;
            }

            kit.Block("Lane", set, new Vector3(s - 0.08f, 0.012f, z), new Vector3(s + 0.08f, 0.022f, z + 3f), paint);
        }

        // 횡단보도: 큰길을 건너는 둘(교차로 양옆) + 골목을 건너는 둘(교차로 위아래)
        foreach(float cx in new[] { s - 10f, s + 6f })
        {
            for(float z = 5.6f; z < 14.6f; z += 1f)
            {
                kit.Block("Zebra", set, new Vector3(cx, 0.012f, z), new Vector3(cx + 4f, 0.022f, z + 0.5f), paint);
            }
        }

        foreach(float cz in new[] { 0.6f, 15.4f })
        {
            for(float x = s - 4.4f; x < s + 4.4f; x += 1f)
            {
                kit.Block("Zebra", set, new Vector3(x, 0.012f, cz), new Vector3(x + 0.5f, 0.022f, cz + 4f), paint);
            }
        }
    }

    static (Material Road, Material Walk, Material Curb, Material Back, Material Paint) GroundMaterials(string kind, Transform set)
    {
        switch(kind)
        {
            case "geh":
            {
                Material road = LookDevRealMaterials.Photo("Geh_Road", "cobblestone_pavement", new Color32(112, 104, 96, 255), 0f);
                return (road, LookDevRealMaterials.Photo("Geh_Walk", "large_grey_tiles", new Color32(152, 145, 134, 255), 0f),
                    LookDevRealMaterials.Photo("Geh_Curb", "stone_brick_wall_001", new Color32(150, 142, 128, 255), 0f), road, null);
            }
            case "aby":
            {
                PrepareSandTextures();
                Material sand = LookDevRealMaterials.Custom("Aby_Sand", $"{SandDir}/sand_albedo.png", $"{SandDir}/sand_normal.png", $"{SandDir}/sand_mask.png", 4f, Color.white);
                KivotosSandArea area = set.gameObject.AddComponent<KivotosSandArea>();
                area.Set(AssetDatabase.LoadAssetAtPath<Texture2D>($"{SandDir}/sand_albedo.png"), AssetDatabase.LoadAssetAtPath<Texture2D>($"{SandDir}/sand_normal.png"),
                    0.7f, 0.5f, 0.42f, 2.5f);
                return (NoWallSand(LookDevRealMaterials.Photo("Aby_Road", "asphalt_02", new Color32(122, 116, 106, 255), 0f)),
                    NoWallSand(LookDevRealMaterials.Photo("Aby_Walk", "square_concrete_pavers", new Color32(164, 150, 128, 255), 0f)),
                    NoWallSand(LookDevRealMaterials.Photo("Aby_Curb", "concrete_floor_01", new Color32(176, 170, 158, 255), 0f)), sand,
                    NoWallSand(LookDevRealMaterials.Plain("Aby_RoadPaint", new Color(0.78f, 0.74f, 0.62f), 0.3f, 0f, 0.2f, 0f)));
            }
            case "ruin":
                return (LookDevRealMaterials.Photo("Ruin_Road", "asphalt_02", new Color32(78, 74, 68, 255), 0f),
                    LookDevRealMaterials.Photo("Ruin_Walk", "square_concrete_pavers", new Color32(120, 112, 100, 255), 0f),
                    LookDevRealMaterials.Photo("Ruin_Curb", "concrete_floor_01", new Color32(128, 126, 120, 255), 0f),
                    LookDevRealMaterials.Photo("Ruin_Back", "concrete_floor_01", new Color32(110, 102, 92, 255), 0f),
                    LookDevRealMaterials.Plain("Ruin_RoadPaint", new Color(0.55f, 0.54f, 0.5f), 0.25f, 0f, 0.2f, 0f));
            default:
                return (LookDevRealMaterials.Photo("Mil_Road", "asphalt_02", new Color32(82, 82, 82, 255), 0f),
                    LookDevRealMaterials.Photo("Mil_Walk", "square_concrete_pavers", new Color32(130, 129, 125, 255), 0f),
                    LookDevRealMaterials.Photo("Mil_Curb", "concrete_floor_01", new Color32(170, 170, 166, 255), 0f),
                    LookDevRealMaterials.Photo("Mil_Plaza", "large_grey_tiles", new Color32(144, 144, 140, 255), 0f),
                    LookDevRealMaterials.Plain("Road_Paint", new Color(0.8f, 0.8f, 0.78f), 0.3f, 0f, 0.2f, 0f));
        }
    }

    static int Props(SceneDef def, LookDevRealKit kit, Transform set)
    {
        switch(def.GroundKind)
        {
            case "geh": return GehennaProps(kit, def.Main.Palette, set);
            case "aby": return AbydosProps(kit, def.Main.Palette, set);
            case "ruin": return RuinProps(kit, def.Main.Palette, set);
            default: return MillenniumProps(kit, def.Main.Palette, set);
        }
    }

    // 소품 함수는 '한 줄 거리'용이라 골목 차도 위에도 놓음 → 골목 차도(큰길 밖) 위 소품만 뺌
    static int ClearSideRoad(Transform set, int from)
    {
        List<GameObject> drop = new List<GameObject>();
        for(int i = from; i < set.childCount; i++)
        {
            Transform t = set.GetChild(i);
            Vector3 p = t.localPosition;
            if(Mathf.Abs(p.x - SideX) < 5.4f && (p.z < 4.8f || p.z > 15.2f))
            {
                drop.Add(t.gameObject);
            }
        }

        foreach(GameObject go in drop)
        {
            Object.DestroyImmediate(go);   // 에디터 도구 — 방금 세운 소품 정리
        }

        return drop.Count;
    }

    // ───────── 조명 · 카메라 복사 ─────────
    sealed class Look
    {
        public List<(string Path, System.Type Type, string Json)> Rig = new List<(string, System.Type, string)>();
        public List<(System.Type Type, string Json)> Camera = new List<(System.Type, string)>();
        public Material Skybox;
        public AmbientMode AmbientMode;
        public Color Sky, Equator, Ground, Subtractive;
        public float AmbientIntensity, ReflectionIntensity;
        public DefaultReflectionMode ReflectionMode;
        public bool Fog;
        public Color FogColor;
        public FogMode FogMode;
        public float FogDensity, FogStart, FogEnd;
        public LightingSettings Lighting;
    }

    static Look CaptureLook()
    {
        UnityEngine.SceneManagement.Scene active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(active.path != SourceScene)
        {
            if(active.isDirty && active.path.Length > 0 && active.path.StartsWith(RegionSceneDir) == false)   // 이 도구가 만들다 만 씬(이름 없음 · Region 폴더)은 버려도 됨
            {
                throw new System.InvalidOperationException($"지금 씬({active.path})에 저장 안 한 변경이 있음 — 먼저 저장해야 함");
            }

            EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        }

        Look look = new Look
        {
            Skybox = RenderSettings.skybox, AmbientMode = RenderSettings.ambientMode, Sky = RenderSettings.ambientSkyColor,
            Equator = RenderSettings.ambientEquatorColor, Ground = RenderSettings.ambientGroundColor, Subtractive = RenderSettings.subtractiveShadowColor,
            AmbientIntensity = RenderSettings.ambientIntensity, ReflectionIntensity = RenderSettings.reflectionIntensity,
            ReflectionMode = RenderSettings.defaultReflectionMode, Fog = RenderSettings.fog, FogColor = RenderSettings.fogColor,
            FogMode = RenderSettings.fogMode, FogDensity = RenderSettings.fogDensity, FogStart = RenderSettings.fogStartDistance, FogEnd = RenderSettings.fogEndDistance,
        };
        Lightmapping.TryGetLightingSettings(out look.Lighting);
        GameObject rig = GameObject.Find("LookRig");
        foreach(Component c in rig.GetComponentsInChildren<Component>(true))
        {
            if(c.transform == rig.transform && c is Transform)
            {
                continue;
            }

            look.Rig.Add((PathOf(rig.transform, c.transform), c.GetType(), EditorJsonUtility.ToJson(c)));
        }

        GameObject cam = GameObject.Find("Main Camera");
        foreach(Component c in cam.GetComponents<Component>())
        {
            if(c is Transform == false)
            {
                look.Camera.Add((c.GetType(), EditorJsonUtility.ToJson(c)));
            }
        }

        return look;
    }

    static string PathOf(Transform root, Transform t)
    {
        string path = "";
        for(Transform p = t; p != root; p = p.parent)
        {
            path = path.Length == 0 ? p.name : $"{p.name}/{path}";
        }

        return path;
    }

    static void ApplyLook(Look look)
    {
        RenderSettings.skybox = look.Skybox;
        RenderSettings.ambientMode = look.AmbientMode;
        RenderSettings.ambientSkyColor = look.Sky;
        RenderSettings.ambientEquatorColor = look.Equator;
        RenderSettings.ambientGroundColor = look.Ground;
        RenderSettings.subtractiveShadowColor = look.Subtractive;
        RenderSettings.ambientIntensity = look.AmbientIntensity;
        RenderSettings.reflectionIntensity = look.ReflectionIntensity;
        RenderSettings.defaultReflectionMode = look.ReflectionMode;
        RenderSettings.fog = look.Fog;
        RenderSettings.fogColor = look.FogColor;
        RenderSettings.fogMode = look.FogMode;
        RenderSettings.fogDensity = look.FogDensity;
        RenderSettings.fogStartDistance = look.FogStart;
        RenderSettings.fogEndDistance = look.FogEnd;
        if(look.Lighting != null)
        {
            Lightmapping.lightingSettings = look.Lighting;
        }

        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scenes/LookDev/LookRig.prefab"));
        rig.name = "LookRig";
        foreach((string path, System.Type type, string json) in look.Rig)
        {
            Transform t = path.Length == 0 ? rig.transform : rig.transform.Find(path);
            if(t == null)
            {
                continue;
            }

            Component c = t.GetComponent(type);
            if(c == null)
            {
                c = t.gameObject.AddComponent(type);   // GetComponent 의 '가짜 null' 은 ?? 로 못 걸러서 == 로 비교
            }
            EditorJsonUtility.FromJsonOverwrite(json, c);
        }

        RenderSettings.sun = rig.GetComponentInChildren<Light>();
        DynamicGI.UpdateEnvironment();
    }

    // 게임 카메라 느낌: 주인공 뒤 위에서 교차로 쪽(+x)을 봄
    static void PlaceCamera(Look look, Transform top, Transform hero)
    {
        GameObject cam = new GameObject("Main Camera");   // 에디터 도구의 씬 구성
        cam.tag = "MainCamera";
        foreach((System.Type type, string json) in look.Camera)
        {
            Component c = cam.GetComponent(type);
            if(c == null)
            {
                c = cam.AddComponent(type);
            }

            if(c == null)
            {
                continue;
            }

            EditorJsonUtility.FromJsonOverwrite(json, c);
        }

        Vector3 eye = hero.position + top.TransformVector(new Vector3(-7.5f, 6f, 1.2f) * WorldScale);
        cam.transform.position = eye;
        cam.transform.LookAt(hero.position + top.TransformVector(new Vector3(14f, 2.2f, 4f) * WorldScale));
    }

    static void BakeSceneProbe(Transform top, string path)
    {
        GameObject go = new GameObject("ReflectionProbe", typeof(ReflectionProbe));   // 에디터 도구의 씬 구성
        go.transform.SetParent(top, false);
        go.transform.localPosition = new Vector3(SideX, 6f, 10f) * WorldScale;
        ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Custom;
        probe.size = new Vector3(260f, 60f, 200f) * WorldScale;
        probe.boxProjection = false;
        probe.resolution = 512;
        probe.importance = 2;
        Lightmapping.BakeReflectionProbe(probe, path);
        AssetDatabase.ImportAsset(path);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }
}
