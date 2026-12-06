using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 룩데브: 밀레니엄 기본 건물 14종 × 층수 단계 28채(bld_millennium.py → Trim/Millennium/mil_<nn>_<이름>_<층>f.fbx)를
//  지금 열린 씬에 두 줄로 세운다 (12-06). 밀레니엄 도시 배치는 아직 없음 → 모형 전시(줄 세우기)로 먼저 확인
//  · 건물 = 0.67배(월드 규칙), 정면(+Z)이 카메라 쪽. 앞줄 1~7번, 뒷줄 8~14번, 같은 종류 두 단계는 나란히
//  · 팔레트 = w(흰 몸체 + 하늘색 유리) · m1 · m2 · a 를 건물마다 섞음. w 가 주(절반), 바로 옆 건물과 같은 팔레트면 한 번 다시 뽑음
//  · 재질 = 게헨나 트림 재질의 셰이더 값 복사 + 밀레니엄 시트 albedo(팔레트별) · normal(공유)
//  쉽게 말하면: 새로 만든 건물 모형 28개를 진열대에 줄 세우고, 색 칠한 종이(팔레트)를 골고루 섞어 붙여 보는 것
//
// 조각 깔기 BuildCrop (12-06 유저: "도로랑 건물 캐릭터까지 배치한 걸 보여줘") — 시가지 조각(LookDevCityCropBuilder)과 같은 흐름
//  · 길 · 바닥 · 캐릭터 = 시가지 빌더 함수 그대로(noble_c1 재질 세트)
//  · 건물 = 자리마다 면한 길 종류로 쓸 수 있는 밀레니엄 종류를 거르고, 층수 · 폭 · 깊이 넘침이 가장 작은 3개 중 하나
//  · A MillenniumCrop  = 지금 월드의 밀레니엄 배치(예전 '호수 캠퍼스' 안) 300m: export_crop.py world_net:millennium 1650 860 300 millennium_crop
//  · B MillenniumOnT1  = 비교용 — 시가지 T1(도쿄식) 샬레 조각 길 · 건물 자리(city_schale)에 밀레니엄 건물만 얹음
public static class LookDevMillenniumBuilder
{
    const string Dir = "Assets/Map/World/Trim/Millennium";
    const string GehennaBase = "Assets/Map/World/Trim/Gehenna/M_Trim_Gehenna.mat";
    const string GroundMaterial = "Assets/Map/World/Trim/Road/M_Road_noble_c1_ground.mat";
    const string RootName = "MillenniumSet";
    const float ModelScale = 1f / 1.5f;
    const float Gap = 5f;          // 같은 종류 두 단계 사이(유닛)
    const float TypeGap = 9f;      // 종류 사이
    const float RowGap = 45f;      // 앞줄 앞면 → 뒷줄 앞면
    static readonly Vector3 RootPosition = new Vector3(400f, 0f, -400f);   // 샬레 조각(x 150 ~ 283) 동쪽
    static readonly string[] Palettes = { "w", "m1", "m2", "a" };
    static readonly float[] Weights = { 0.5f, 0.2f, 0.15f, 0.15f };
    const string CharDir = "Assets/Resources_moved/Prefabs/Characters/Abydos";

    static readonly Vector3 CropPosition = new Vector3(400f, 0f, -900f);   // 줄 세우기(z -485 ~ -360) 남쪽
    static readonly Vector3 OnT1Position = new Vector3(650f, 0f, -900f);   // A 조각(x 400 ~ 600) 동쪽

    // 면한 길 종류 → 쓸 수 있는 종류 번호 (concept_millennium_v2: 큰길 = 오피스 · 타워 · 주상복합 · 미디어, 골목 = 공작동 · 주차 · 카페 …)
    static readonly Dictionary<string, int[]> KindTypes = new Dictionary<string, int[]>
    {
        { "main", new[] { 1, 2, 3, 5, 7, 11 } },
        { "street", new[] { 1, 4, 5, 8, 10, 12 } },   // 벽돌 리노베이션(6)은 골목에만 → 드물게
        { "lane", new[] { 6, 7, 8, 9, 13, 14 } },
    };
    const int LandmarkType = 2;

    class Model
    {
        public GameObject Asset;
        public Bounds Local;
        public int Type;
        public int Floors;
    }

    [MenuItem("Kivotos/Map/LookDev/밀레니엄 기본 건물 줄 세우기")]
    static void BuildMenu()
    {
        GameLog.Log(Build());
    }

    // CLI: LookDevMillenniumBuilder.Build()
    public static string Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject old = GameObject.Find(RootName);
        if(old != null)
        {
            Object.DestroyImmediate(old);
        }

        PrepareImports();
        Transform root = new GameObject(RootName).transform;
        root.position = RootPosition;

        List<Model> models = LoadModels();
        Material[] trims = new Material[Palettes.Length];
        for(int i = 0; i < Palettes.Length; i++)
        {
            trims[i] = TrimMaterial(Palettes[i]);
        }

        System.Random random = new System.Random(11);
        int previous = -1;
        int[] used = new int[Palettes.Length];
        float rowWidth = 0f;
        for(int row = 0; row < 2; row++)
        {
            float x = 0f;
            float z = -row * RowGap;
            int lastType = -1;
            foreach(Model model in models)
            {
                if((model.Type <= 7) != (row == 0))
                {
                    continue;
                }

                if(lastType >= 0)
                {
                    x += model.Type == lastType ? Gap : TypeGap;
                }

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model.Asset, root);   // 에디터 도구의 씬 배치 — 런타임 풀 규칙 대상 아님
                int palette = PickPalette(random, previous);
                previous = palette;
                used[palette]++;
                LookDevCropBuilder.ApplyTrim(go, trims[palette]);
                go.name = $"{model.Asset.name}_{Palettes[palette]}";
                go.transform.localScale *= ModelScale;
                // 모형 앞면(max.z) 가운데가 (x + 폭/2, z) 에 오게
                go.transform.localPosition = new Vector3(x - model.Local.min.x, 0f, z - model.Local.max.z);
                x += model.Local.size.x;
                lastType = model.Type;
            }

            rowWidth = Mathf.Max(rowWidth, x);
        }

        BuildGround(root, rowWidth);
        int characters = BuildCharacters(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[밀레니엄 줄 세우기] 건물 {models.Count} · 팔레트 w:{used[0]} m1:{used[1]} m2:{used[2]} a:{used[3]} · 줄 폭 {rowWidth:F0} · 캐릭터 {characters}";
    }

    [MenuItem("Kivotos/Map/LookDev/밀레니엄 조각 깔기 (A 지금 배치 · B T1 길 비교)")]
    static void BuildCropMenu()
    {
        GameLog.Log(BuildCrop());
        GameLog.Log(BuildOnT1());
    }

    // CLI: LookDevMillenniumBuilder.BuildCrop() / BuildOnT1()
    public static string BuildCrop()
    {
        return BuildCrop("millennium_crop", "MillenniumCrop", CropPosition);
    }

    public static string BuildOnT1()
    {
        return BuildCrop("city_schale", "MillenniumOnT1", OnT1Position);
    }

    static string BuildCrop(string region, string rootName, Vector3 rootPosition)
    {
        Scene scene = SceneManager.GetActiveScene();
        WorldImporter.WorldImportData data = WorldImporter.Load(region);
        foreach(GameObject old in scene.GetRootGameObjects())
        {
            if(old.name == rootName)
            {
                Object.DestroyImmediate(old);
            }
        }

        PrepareImports();
        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = rootPosition;

        LookDevCityCropBuilder.BuildGround(region, data.ground, root.transform);
        Material road = LookDevCityCropBuilder.Road("road");
        Material side = LookDevCityCropBuilder.Road("side");
        WorldImporter.BuildRoads(data, root.transform, new WorldImporter.RoadLook
        {
            Surface = new[] { road, road, road },
            Sidewalk = new[] { side, side, side },
            Curb = LookDevCityCropBuilder.Road("curb"),
            WorldUv = true,
            CurbBand = 0.2f,
        });
        int skipped = PlaceBuildings(data, root.transform, out int placed, out string counts, out string palettes);
        int characters = LookDevCityCropBuilder.BuildCharacters(data, root.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[밀레니엄 조각 {rootName} ← {region}] 길 구간 {data.roadEdges.Length} · 교차로 {data.roadNodes.Length / 2} · 건물 {placed} (겹쳐서 뺀 자리 {skipped}/{data.buildings.Length}) · 종류별 {counts} · 팔레트 {palettes} · 캐릭터 {characters}";
    }

    static int PlaceBuildings(WorldImporter.WorldImportData data, Transform root, out int placed, out string counts, out string palettes)
    {
        Transform parent = new GameObject("Buildings").transform;
        parent.SetParent(root, false);
        List<Model> models = LoadModels();
        Material[] trims = new Material[Palettes.Length];
        for(int i = 0; i < Palettes.Length; i++)
        {
            trims[i] = TrimMaterial(Palettes[i]);
        }

        System.Random random = new System.Random(7);
        System.Random paletteRandom = new System.Random(11);
        List<(Vector2 Center, int Palette)> painted = new List<(Vector2, int)>();
        List<Vector2[]> footprints = new List<Vector2[]>();
        SortedDictionary<int, int> byType = new SortedDictionary<int, int>();
        int[] used = new int[Palettes.Length];
        placed = 0;
        int skipped = 0;

        // 높은 건물부터 놓는다 → 큰길가 타워가 겹침 검사에서 밀리지 않게
        List<WorldImporter.ImportBuilding> slots = new List<WorldImporter.ImportBuilding>(data.buildings);
        slots.Sort((a, b) => b.floors.CompareTo(a.floors));
        foreach(WorldImporter.ImportBuilding slot in slots)
        {
            Model model = PickModel(models, slot, random);
            Quaternion yaw = Quaternion.Euler(0f, slot.face, 0f);
            Vector3 forward = yaw * Vector3.forward;
            Vector3 frontCenter = new Vector3(slot.x, 0f, slot.z) + forward * (slot.d * 0.5f);
            Vector3 position = frontCenter - yaw * new Vector3(model.Local.center.x, 0f, model.Local.max.z);

            Vector2[] footprint = LookDevCropBuilder.Footprint(model.Local, yaw, position);
            if(LookDevCropBuilder.OverlapsAny(footprint, footprints))
            {
                skipped++;
                continue;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model.Asset, parent);   // 에디터 도구의 씬 배치 — 런타임 풀 규칙 대상 아님
            Vector2 center = new Vector2(position.x, position.z);
            int palette = PickPaletteNear(center, painted, paletteRandom);
            painted.Add((center, palette));
            used[palette]++;
            LookDevCropBuilder.ApplyTrim(go, trims[palette]);
            go.transform.localScale *= ModelScale;
            go.transform.localRotation = yaw * go.transform.localRotation;
            go.transform.localPosition = position;
            footprints.Add(footprint);
            byType[model.Type] = byType.TryGetValue(model.Type, out int c) ? c + 1 : 1;
            placed++;
        }

        List<string> parts = new List<string>();
        foreach(var pair in byType)
        {
            parts.Add($"{pair.Key}:{pair.Value}");
        }
        counts = string.Join(" ", parts);
        palettes = $"w:{used[0]} m1:{used[1]} m2:{used[2]} a:{used[3]}";
        return skipped;
    }

    static Model PickModel(List<Model> models, WorldImporter.ImportBuilding slot, System.Random random)
    {
        if(slot.kind == "landmark")
        {
            List<Model> towers = models.FindAll(m => m.Type == LandmarkType);
            towers.Sort((a, b) => b.Floors.CompareTo(a.Floors));
            return towers[0];
        }

        string kind = string.IsNullOrEmpty(slot.kind) ? "lane" : slot.kind;
        int[] allowed = KindTypes.TryGetValue(kind, out int[] list) ? list : KindTypes["lane"];
        List<Model> candidates = models.FindAll(m => System.Array.IndexOf(allowed, m.Type) >= 0 || (slot.floors <= 2 && m.Type == 14));
        candidates.Sort((a, b) => Score(a, slot).CompareTo(Score(b, slot)));
        return candidates[random.Next(Mathf.Min(3, candidates.Count))];
    }

    // 층수 차이(층) + 폭 차이(유닛 × 0.6) + 깊이 넘침(유닛 × 1.5) — 시가지 조각보다 깊이를 무겁게
    // (밀레니엄 건물은 깊이 16~32m 로 시가지보다 깊어서, 0.5 면 이웃 자리와 겹쳐 빠지는 건물이 많았음: T1 조각 18/39)
    static float Score(Model model, WorldImporter.ImportBuilding slot)
    {
        return Mathf.Abs(model.Floors - slot.floors) + 0.6f * Mathf.Abs(model.Local.size.x - slot.w) + 1.5f * Mathf.Max(0f, model.Local.size.z - slot.d);
    }

    // 가중 난수(w 절반) + 가장 가까운 이웃과 같으면 한 번 다시 뽑기
    static int PickPaletteNear(Vector2 center, List<(Vector2 Center, int Palette)> painted, System.Random random)
    {
        int nearest = -1;
        float best = float.MaxValue;
        foreach((Vector2 Center, int Palette) other in painted)
        {
            float distance = (other.Center - center).sqrMagnitude;
            if(distance < best)
            {
                best = distance;
                nearest = other.Palette;
            }
        }

        return PickPalette(random, nearest);
    }

    // 가중 난수(w 절반) + 바로 앞 건물과 같으면 한 번 다시 뽑기
    static int PickPalette(System.Random random, int previous)
    {
        int pick = Weighted(random);
        if(pick == previous)
        {
            pick = Weighted(random);
        }

        return pick;
    }

    static int Weighted(System.Random random)
    {
        double r = random.NextDouble();
        for(int i = 0; i < Weights.Length; i++)
        {
            r -= Weights[i];
            if(r < 0)
            {
                return i;
            }
        }

        return 0;
    }

    // FBX 는 재질 · 카메라 · 빛 · 애니메이션 없이, normal 텍스처는 NormalMap 으로 (바뀐 것만 다시 들임)
    static void PrepareImports()
    {
        foreach(string guid in AssetDatabase.FindAssets("mil_ t:Model", new[] { Dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if(importer.materialImportMode == ModelImporterMaterialImportMode.None && importer.importAnimation == false)
            {
                continue;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }

        string normalPath = $"{Dir}/trim_millennium_normal.png";
        TextureImporter normal = (TextureImporter)AssetImporter.GetAtPath(normalPath);
        if(normal == null)
        {
            throw new FileNotFoundException($"{normalPath} 없음 — trim_sheet.py -- millennium 으로 구운 뒤 복사");
        }

        if(normal.textureType != TextureImporterType.NormalMap)
        {
            normal.textureType = TextureImporterType.NormalMap;
            normal.SaveAndReimport();
        }

        // 마스크는 색이 아니라 값(0 · 1) → sRGB 끔
        TextureImporter mask = (TextureImporter)AssetImporter.GetAtPath($"{Dir}/trim_millennium_mask.png");
        if(mask != null && mask.sRGBTexture)
        {
            mask.sRGBTexture = false;
            mask.SaveAndReimport();
        }
    }

    static List<Model> LoadModels()
    {
        List<Model> models = new List<Model>();
        foreach(string guid in AssetDatabase.FindAssets("mil_ t:Model", new[] { Dir }))
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            string[] parts = asset.name.Split('_');   // mil_<nn>_<이름…>_<층>f
            int type = int.Parse(parts[1]);
            int floors = int.Parse(parts[parts.Length - 1].TrimEnd('f'));

            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            probe.transform.position = Vector3.zero;
            probe.transform.localScale *= ModelScale;
            Bounds bounds = new Bounds();
            bool first = true;
            foreach(Renderer renderer in probe.GetComponentsInChildren<Renderer>())
            {
                if(first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            Object.DestroyImmediate(probe);
            models.Add(new Model { Asset = asset, Local = bounds, Type = type, Floors = floors });
        }

        models.Sort((a, b) => a.Type != b.Type ? a.Type.CompareTo(b.Type) : a.Floors.CompareTo(b.Floors));
        return models;
    }

    // 팔레트 재질: 처음 한 번만 만든다(있으면 그대로 → 에디터에서 바꾼 값 유지). 유리 마스크가 아직 안 붙었으면 붙인다
    static Material TrimMaterial(string palette)
    {
        string path = $"{Dir}/M_Trim_Millennium_{palette}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            ConfigureGlass(material);
            return material;
        }

        string albedoPath = palette == Palettes[0] ? $"{Dir}/trim_millennium_albedo.png" : $"{Dir}/trim_millennium_{palette}_albedo.png";
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_normal.png");
        if(albedo == null || normal == null)
        {
            throw new FileNotFoundException($"{albedoPath} 없음 — trim_sheet.py -- millennium:{palette} 로 구운 뒤 복사");
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(GehennaBase));
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_BumpMap", normal);
        AssetDatabase.CreateAsset(material, path);
        ConfigureGlass(material);
        return material;
    }

    // 유리 · 발광 마스크(MapSoft _GLASSMASK) + 밝기 (12-06 유저: "밝고 · 단색 찰흙 느낌")
    //  마스크 = 팔레트와 상관없이 한 장(유리 · 빛 자리는 같음). 이미 붙어 있으면 손대지 않음(에디터에서 바꾼 값 유지)
    //  해 세기 1.7 → 1.35: 흰 몸체 + 밝은 바닥이 같이 날아가던 것을 낮춤(밀레니엄 재질만, 게헨나 · 시가지는 그대로)
    static void ConfigureGlass(Material material)
    {
        if(material.GetTexture("_MaskMap") != null)
        {
            return;
        }

        Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_mask.png");
        if(mask == null)
        {
            throw new FileNotFoundException($"{Dir}/trim_millennium_mask.png 없음 — trim_sheet.py -- millennium 으로 구운 _mask.png 복사");
        }

        material.SetTexture("_MaskMap", mask);
        material.SetFloat("_UseGlassMask", 1f);
        material.EnableKeyword("_GLASSMASK");
        material.SetFloat("_MainLightMax", 1.35f);
        EditorUtility.SetDirty(material);
    }

    // 바닥: 두 줄을 덮는 판 하나(UV = 유닛 × 0.5, 길 메시와 같은 규칙)
    static void BuildGround(Transform root, float width)
    {
        BuildGround(root, -20f, width + 20f, -RowGap - 40f, 40f);
    }

    // v3 전시(LookDevMillenniumV3Builder)도 같은 바닥을 씀
    internal static void BuildGround(Transform root, float x0, float x1, float z0, float z1)
    {
        Mesh mesh = new Mesh { name = "MillenniumSetGround" };
        mesh.vertices = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
        mesh.uv = new[] { new Vector2(x0, z0) * 0.5f, new Vector2(x0, z1) * 0.5f, new Vector2(x1, z1) * 0.5f, new Vector2(x1, z0) * 0.5f };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        GameObject ground = new GameObject("Ground", typeof(MeshFilter), typeof(MeshRenderer));
        ground.transform.SetParent(root, false);
        ground.transform.localPosition = new Vector3(0f, 0.005f, 0f);
        ground.GetComponent<MeshFilter>().sharedMesh = mesh;
        ground.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterial);
    }

    // 크기 비교용 캐릭터 둘(앞줄 앞)
    internal static int BuildCharacters(Transform root)
    {
        string[] names = { "Hoshino_InGame", "Shiroko_InGame" };
        float[] xs = { 12f, 60f };
        int count = 0;
        for(int i = 0; i < names.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharDir}/{names[i]}.prefab");
            if(prefab == null)
            {
                continue;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.localPosition = new Vector3(xs[i], 0f, 6f);
            go.transform.localRotation = Quaternion.identity;   // 카메라(+Z) 쪽을 봄
            count++;
        }

        return count;
    }
}
