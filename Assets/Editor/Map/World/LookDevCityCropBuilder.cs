using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 룩데브: 시가지 시안 한 조각(export_crop.py city_v2_D -500 25 200 city_crop → city_crop.world.json)을 지금 열린 씬에 깐다 (12-06)
//  게헨나 조각(LookDevCropBuilder)과 같은 흐름, 다른 것만 여기에:
//  · 재질 세트 = noble_c1 (noble_tiles.py 시가지 세트): 길 밖 = 콘크리트 판 · 인도 = 보도블록 · 연석 = 밝은 화강암 · 차도 = 아스팔트
//  · 건물 = 시가지 10종 × 층수 단계 21개(bld_city.py, Trim/City/city_<nn>_<이름>_<층>f.fbx)를 0.67배로.
//    자리마다: 면한 길 종류로 쓸 수 있는 종류를 거르고(큰길 = 오피스 · 타워 · 주상복합…, 골목 = 상가주택 · 빌라 · 편의점…)
//    층수 차이 + 폭 차이 + 깊이 넘침이 가장 작은 3개 중 하나. 높이는 늘리지 않는다(단계 그대로)
//  · 팔레트 = 벽 타일 색 4가지(bands_city.PALETTES), 가장 가까운 이웃과 다르게 (게헨나와 같은 규칙, LookDevCropBuilder.PickPalette)
//  · 캐릭터 = 아비도스 4명을 큰길 인도에 (크기 비교용)
//  쉽게 말하면: 시가지 계획도 한 귀퉁이를 오려서, 길가 종류와 층수에 맞는 빌딩 모형을 골라 세우는 기계.
//  12-06 시가지 확정안 T1(도쿄식) 샬레 조각: export_crop.py city_v3_T1 -150 55 200 city_schale → BuildSchale()
//    샬레 = kind "landmark" 한 채 → 유리 타워(7번) 최고층으로 고정
public static class LookDevCityCropBuilder
{
    const string CityDir = "Assets/Map/World/Trim/City";
    const string GehennaBase = "Assets/Map/World/Trim/Gehenna/M_Trim_Gehenna.mat";   // 셰이더 값(채도 · 그림자 색 등)은 게헨나 건물과 같게
    const string Set = "noble_c1";
    const float ModelScale = 1f / 1.5f;
    const float GroundY = 0.005f;
    static readonly Vector3 CropPosition = new Vector3(-10f, 0f, -400f);     // 게헨나 조각(z -170 ~ -37) 남쪽, 서로 안 겹치게
    static readonly Vector3 SchalePosition = new Vector3(150f, 0f, -400f);   // 옛 시가지 조각(x -10 ~ 123) 동쪽
    const int LandmarkType = 7;
    static readonly string[] Palettes = { "p1", "p2", "p3", "p4" };
    const string CharDir = "Assets/Resources_moved/Prefabs/Characters/Abydos";
    static readonly string[] CharacterNames = { "Hoshino_InGame", "Shiroko_InGame", "Nonomi_InGame", "Serika_InGame" };

    // 면한 길 종류 → 쓸 수 있는 건물 종류 번호 (concept_city10_sheet.png 의 '쓰는 자리')
    static readonly Dictionary<string, int[]> KindTypes = new Dictionary<string, int[]>
    {
        { "main", new[] { 3, 5, 6, 7, 8 } },
        { "street", new[] { 1, 3, 4, 5, 9 } },
        { "lane", new[] { 1, 2, 4, 10 } },
    };

    class Model
    {
        public GameObject Asset;
        public Bounds Local;
        public int Type;
        public int Floors;
    }

    [MenuItem("Kivotos/Map/LookDev/시가지 조각 깔기")]
    static void BuildMenu()
    {
        GameLog.Log(Build());
    }

    [MenuItem("Kivotos/Map/LookDev/시가지 샬레 조각 깔기 (T1)")]
    static void BuildSchaleMenu()
    {
        GameLog.Log(BuildSchale());
    }

    // CLI: LookDevCityCropBuilder.Build() — D안 역 앞 상가 조각
    public static string Build()
    {
        return Build("city_crop", "CityCrop", CropPosition);
    }

    // CLI: LookDevCityCropBuilder.BuildSchale() — T1 샬레 둘레 조각
    public static string BuildSchale()
    {
        return Build("city_schale", "CitySchale", SchalePosition);
    }

    static string Build(string region, string rootName, Vector3 rootPosition)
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

        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = rootPosition;

        BuildGround(region, data.ground, root.transform);
        WorldImporter.BuildRoads(data, root.transform, new WorldImporter.RoadLook
        {
            Surface = new[] { Road("road"), Road("road"), Road("road") },
            Sidewalk = new[] { Road("side"), Road("side"), Road("side") },
            Curb = Road("curb"),
            WorldUv = true,
            CurbBand = 0.2f,
        });
        int skipped = BuildBuildings(data, root.transform, out int placed, out string counts);
        int characters = BuildCharacters(data, root.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[시가지 조각 {region}] 길 구간 {data.roadEdges.Length} · 교차로 {data.roadNodes.Length / 2} · 건물 {placed} (겹쳐서 뺀 자리 {skipped}/{data.buildings.Length}) · 종류별 {counts} · 캐릭터 {characters}";
    }

    internal static Material Road(string layer)
    {
        return LookDevCropBuilder.RoadMaterial($"{Set}_{layer}");
    }

    internal static void BuildGround(string region, WorldImporter.ImportSurface surface, Transform root)
    {
        int count = surface.verts.Length / 2;
        Vector3[] vertices = new Vector3[count];
        Vector2[] uvs = new Vector2[count];
        for(int i = 0; i < count; i++)
        {
            float x = surface.verts[i * 2];
            float z = surface.verts[i * 2 + 1];
            vertices[i] = new Vector3(x, GroundY, z);
            uvs[i] = new Vector2(x, z) * 0.5f;   // 길 메시와 같은 UV 규칙
        }

        Mesh mesh = new Mesh { name = $"{region}_Ground" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = surface.tris;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        GameObject go = new GameObject("Ground");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = WorldImporter.SaveMesh(mesh, $"Assets/Map/World/Import/{region}_Ground.asset");
        go.AddComponent<MeshRenderer>().sharedMaterial = Road("ground");
    }

    // ───────────────────────── 건물 ─────────────────────────
    static int BuildBuildings(WorldImporter.WorldImportData data, Transform root, out int placed, out string counts)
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
        placed = 0;
        int skipped = 0;

        // 높은 건물부터 놓는다 → 큰길가 랜드마크가 겹침 검사에서 밀리지 않게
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
            int palette = LookDevCropBuilder.PickPalette(center, painted, paletteRandom);
            painted.Add((center, palette));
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
        return skipped;
    }

    static Model PickModel(List<Model> models, WorldImporter.ImportBuilding slot, System.Random random)
    {
        if(slot.kind == "landmark")
        {
            // 랜드마크(샬레) = 유리 타워 최고층 고정
            List<Model> towers = models.FindAll(m => m.Type == LandmarkType);
            towers.Sort((a, b) => b.Floors.CompareTo(a.Floors));
            return towers[0];
        }

        string kind = string.IsNullOrEmpty(slot.kind) ? "lane" : slot.kind;
        int[] allowed = KindTypes.TryGetValue(kind, out int[] list) ? list : KindTypes["lane"];
        List<Model> candidates = models.FindAll(m => System.Array.IndexOf(allowed, m.Type) >= 0 || (slot.floors <= 2 && m.Type == 10));
        candidates.Sort((a, b) => Score(a, slot).CompareTo(Score(b, slot)));
        return candidates[random.Next(Mathf.Min(3, candidates.Count))];
    }

    // 층수 차이(층) + 폭 차이(유닛 × 0.6) + 깊이 넘침(유닛 × 0.5)
    static float Score(Model model, WorldImporter.ImportBuilding slot)
    {
        return Mathf.Abs(model.Floors - slot.floors) + 0.6f * Mathf.Abs(model.Local.size.x - slot.w) + 0.5f * Mathf.Max(0f, model.Local.size.z - slot.d);
    }

    static List<Model> LoadModels()
    {
        List<Model> models = new List<Model>();
        foreach(string guid in AssetDatabase.FindAssets("city_ t:Model", new[] { CityDir }))
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            string[] parts = asset.name.Split('_');   // city_<nn>_<이름…>_<층>f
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

        models.Sort((a, b) => string.CompareOrdinal(a.Asset.name, b.Asset.name));   // FindAssets 순서와 상관없이 같은 결과
        return models;
    }

    // 팔레트 재질: 처음 한 번만 만든다. 셰이더 값은 게헨나 트림 재질 복사, albedo · normal 은 시가지 시트
    static Material TrimMaterial(string palette)
    {
        string path = $"{CityDir}/M_Trim_City_{palette}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            return material;
        }

        string albedoPath = palette == Palettes[0] ? $"{CityDir}/trim_city_albedo.png" : $"{CityDir}/trim_city_{palette}_albedo.png";
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CityDir}/trim_city_normal.png");
        if(albedo == null || normal == null)
        {
            throw new FileNotFoundException($"{albedoPath} 또는 trim_city_normal.png 없음 — trim_sheet.py -- city:{palette} 로 구운 뒤 복사");
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(GehennaBase));
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_BumpMap", normal);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ───────────────────────── 캐릭터 ─────────────────────────
    // 큰길(없으면 아무 길) 구간 가운데쯤 인도 위에, 길 방향을 보게. 에디터 도구라 PrefabUtility 로 직접 놓는다
    internal static int BuildCharacters(WorldImporter.WorldImportData data, Transform root)
    {
        GameObject parent = new GameObject("Characters");
        parent.transform.SetParent(root, false);
        List<WorldImporter.ImportEdge> edges = new List<WorldImporter.ImportEdge>(data.roadEdges);
        // 큰길 먼저, 같은 종류면 긴 구간 먼저 (짧은 끝 토막에 서면 바로 앞이 건물 벽)
        edges.Sort((a, b) => a.kind == b.kind ? EdgeLength(b).CompareTo(EdgeLength(a))
                                             : (b.kind == "main").CompareTo(a.kind == "main"));
        float surfaceSize = 0f;
        for(int i = 0; i < data.ground.verts.Length; i++)
        {
            surfaceSize = Mathf.Max(surfaceSize, data.ground.verts[i]);
        }

        int count = 0;
        for(int i = 0; i < CharacterNames.Length && i < edges.Count; i++)
        {
            WorldImporter.ImportEdge edge = edges[i];
            int n = edge.pts.Length / 2;
            int k = Mathf.Clamp(n / 2, 1, n - 1);
            Vector2 a = new Vector2(edge.pts[(k - 1) * 2], edge.pts[(k - 1) * 2 + 1]);
            Vector2 b = new Vector2(edge.pts[k * 2], edge.pts[k * 2 + 1]);
            Vector2 dir = (b - a).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            Vector2 p = (a + b) * 0.5f + side * (edge.width * 0.5f - 1.0f) * (i % 2 == 0 ? 1f : -1f);
            Vector2 center = new Vector2(surfaceSize * 0.5f, surfaceSize * 0.5f);
            if(Vector2.Dot(dir, center - p) < 0f)
            {
                dir = -dir;   // 조각 가운데 쪽을 보게 (조각 끝을 보면 빈 땅이 보임)
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharDir}/{CharacterNames[i]}.prefab");
            if(prefab == null)
            {
                continue;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            go.transform.localPosition = new Vector3(p.x, 0f, p.y);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            count++;
        }
        return count;
    }

    static float EdgeLength(WorldImporter.ImportEdge edge)
    {
        float length = 0f;
        for(int i = 2; i < edge.pts.Length; i += 2)
        {
            length += Vector2.Distance(new Vector2(edge.pts[i - 2], edge.pts[i - 1]), new Vector2(edge.pts[i], edge.pts[i + 1]));
        }
        return length;
    }
}
