using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

// 시안 → Unity 가져오기 도구 1단계 (docs/08_Field/World_Import.md)
//  export_unity.py가 만든 <지역>.world.json을 읽어 World_<지역> 씬에 깐다:
//    바닥(지역 모양) · 물 · 길 네트워크(RoadNetwork: 구간 + 교차로) · 고가(RoadRibbon) · 건물 자리(BuildingSlot + 회색 상자) · 표식
//    → NavMesh 굽기 → 저장
//  다시 가져오면 씬의 "Import" 루트를 통째로 지우고 새로 깐다(손본 것도 덮어씀 — 12-05 결정).
//  쉽게 말하면: Python이 그린 도시 계획도를 받아서, Unity 씬에 회색 모형 도시를 세우는 기계.
public static class WorldImporter
{
    const string ImportDir = "Assets/Map/World/Import";
    const string MaterialDir = ImportDir + "/Materials";
    const string SceneDir = "Assets/Scenes/Map";
    const string RootName = "Import";

    const float LiftElevated = 0.08f;   // 고가 · 램프는 아직 바닥에 그림 (높이 · 보행 미정) — 지상 길(0.02)보다 위
    const float LiftWater = 0.01f;
    const float MetersPerUnit = 1.5f;

    // 길 단면 (12-06 결정, 미터). 시안 폭 = 차도 + 인도 × 2
    //  큰길 18m = 12 + 3×2 · 거리 11m = 7 + 2×2 · 골목 6m = 포장 한 장
    static readonly (string kind, float carriage, float sidewalk, bool paved)[] RoadProfiles =
    {
        ("main", 12f, 3f, false),
        ("street", 7f, 2f, false),
        ("lane", 6f, 0f, true),
    };

    [MenuItem("Kivotos/Map/World/시안 가져오기 - 시가지")]
    static void ImportCityMenu()
    {
        // 메뉴에서 누르면 저장 확인 후 그 씬을 열어 둔 채로 끝낸다
        if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() == false)
        {
            return;
        }

        string scenePath = ScenePath("city");
        if(File.Exists(scenePath))
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        Import("city", keepOpen: true);
    }

    // CLI에서도 부를 수 있게 대화창 없이 동작한다.
    //  keepOpen = false 면 씬을 옆에 잠깐 열고(Additive) 저장 후 닫는다 → 지금 열어 둔 씬을 건드리지 않는다
    public static string Import(string region, bool keepOpen = false)
    {
        string jsonPath = $"{ImportDir}/{region}.world.json";
        if(File.Exists(jsonPath) == false)
        {
            throw new FileNotFoundException($"{jsonPath} 없음 — 먼저 docs/08_Field/Concept/Layout/export_unity.py {region} 실행");
        }

        WorldImportData data = Load(region);
        if(Mathf.Abs(data.floorHeight - BuildingSlot.FloorHeight) > 0.01f)
        {
            GameLog.Log($"[가져오기] 층 높이 불일치: 파일 {data.floorHeight} · 코드 {BuildingSlot.FloorHeight}");
        }

        string scenePath = ScenePath(region);
        Scene scene = OpenTargetScene(scenePath, out bool openedHere);

        foreach(GameObject old in scene.GetRootGameObjects())
        {
            if(old.name == RootName)
            {
                UnityEngine.Object.DestroyImmediate(old);
            }
        }

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        BuildGround(data, region, root.transform);
        BuildWater(data, region, root.transform);
        BuildRoads(data, root.transform);
        BuildBuildings(data, root.transform);
        BuildMarks(data, root.transform);
        BakeNavMesh(root, region);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        if(openedHere && keepOpen == false)
        {
            EditorSceneManager.CloseScene(scene, true);
        }

        string report = $"[가져오기] {region} → {scenePath} · 길 구간 {data.roadEdges.Length} · 교차로 {data.roadNodes.Length / 2} · 고가 {data.elevated.Length} · 건물 {data.buildings.Length} · 물 {data.water.Length} · 표식 {data.marks.Length}";
        GameLog.Log(report);
        return report;
    }

    internal static WorldImportData Load(string region)
    {
        string jsonPath = $"{ImportDir}/{region}.world.json";
        return JsonUtility.FromJson<WorldImportData>(File.ReadAllText(jsonPath));
    }

    public static string ScenePath(string region)
    {
        string name = char.ToUpperInvariant(region[0]) + region.Substring(1);
        return $"{SceneDir}/World_{name}.unity";
    }

    // 이미 열려 있으면 그대로, 파일이 있으면 Additive로 열고, 없으면 새로 만들어 저장
    static Scene OpenTargetScene(string scenePath, out bool openedHere)
    {
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        if(scene.IsValid() && scene.isLoaded)
        {
            openedHere = false;
            return scene;
        }

        openedHere = true;
        if(File.Exists(scenePath))
        {
            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        }

        // 저장 안 된 Untitled 씬만 있으면 Additive 새 씬이 거부되므로 그때는 Single로
        bool untitledOnly = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
        Scene created = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitledOnly ? NewSceneMode.Single : NewSceneMode.Additive);
        Directory.CreateDirectory(SceneDir);
        EditorSceneManager.SaveScene(created, scenePath);
        return created;
    }

    // ───────────────────────── 바닥 · 물 ─────────────────────────
    static void BuildGround(WorldImportData data, string region, Transform root)
    {
        Mesh mesh = SurfaceMesh(data.ground, 0f, $"{region}_Ground");
        // 콜라이더는 안 붙인다 — 걷기는 NavMesh로 하고, 지역 하나짜리 큰 삼각형은 물리에서 경고가 난다
        CreateMeshObject("Ground", root, SaveMesh(mesh, $"{ImportDir}/{region}_Ground.asset"), Mat("Ground", new Color(0.62f, 0.64f, 0.62f)));
    }

    static void BuildWater(WorldImportData data, string region, Transform root)
    {
        for(int i = 0; i < data.water.Length; i++)
        {
            Mesh mesh = SurfaceMesh(data.water[i], LiftWater, $"{region}_Water_{i}");
            GameObject water = CreateMeshObject($"Water_{i}", root, SaveMesh(mesh, $"{ImportDir}/{region}_Water_{i}.asset"), Mat("Water", new Color(0.35f, 0.6f, 0.85f)));

            // 물 위는 못 걷게 — NavMesh 영역 1번 = Not Walkable
            NavMeshModifier modifier = water.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = 1;
        }
    }

    static Mesh SurfaceMesh(ImportSurface surface, float height, string name)
    {
        int count = surface.verts.Length / 2;
        Vector3[] vertices = new Vector3[count];
        Vector3[] normals = new Vector3[count];
        Vector2[] uvs = new Vector2[count];
        for(int i = 0; i < count; i++)
        {
            float x = surface.verts[i * 2];
            float z = surface.verts[i * 2 + 1];
            vertices[i] = new Vector3(x, height, z);
            normals[i] = Vector3.up;
            uvs[i] = new Vector2(x, z) / 64f;   // 조각 한 칸(64유닛)에 텍스처 한 번
        }

        Mesh mesh = new Mesh { name = name };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = surface.tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    // 메시를 에셋 파일로 저장. 이미 있으면 내용만 바꿔 GUID(씬의 참조)를 유지한다
    internal static Mesh SaveMesh(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(existing == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);
        UnityEngine.Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    // ───────────────────────── 길 ─────────────────────────
    // 길 종류별 재질 묶음 — 배열 순서 = RoadProfiles (main · street · lane). 안 주면 회색 상자 단계 재질
    internal class RoadLook
    {
        public Material[] Surface;
        public Material[] Sidewalk;
        public Material Curb;
        public bool WorldUv;    // 차도도 월드 좌표 UV (벽돌 · 돌 무늬가 교차로 판과 이어짐)
        public float CurbBand;  // 0보다 크면 평평한 연석 띠(유닛) — 솟은 인도 · 옆면 없음 (RoadNetwork.SetFlatCurb)
    }

    // 지상 길 = 네트워크 하나 (SplineContainer 하나에 구간마다 Spline, 같은 노드의 끝 점은 서로 연결)
    internal static GameObject BuildRoads(WorldImportData data, Transform root, RoadLook look = null)
    {
        GameObject go = new GameObject("Roads");
        go.transform.SetParent(root, false);

        // 단면 표
        Material[] sidewalks = new Material[RoadProfiles.Length];
        Material curb;
        List<RoadNetwork.Profile> profiles = new List<RoadNetwork.Profile>();
        if(look == null)
        {
            Material asphalt = Mat("Road_Asphalt", new Color(0.2f, 0.21f, 0.23f));
            Material paving = Mat("Road_Paving", new Color(0.52f, 0.5f, 0.47f));
            Material sidewalk = Mat("Road_Sidewalk", new Color(0.78f, 0.77f, 0.74f));
            curb = Mat("Road_Curb", new Color(0.6f, 0.6f, 0.6f));
            look = new RoadLook { Surface = new Material[RoadProfiles.Length], Sidewalk = sidewalks, Curb = curb };
            for(int i = 0; i < RoadProfiles.Length; i++)
            {
                look.Surface[i] = RoadProfiles[i].paved ? paving : asphalt;
                sidewalks[i] = sidewalk;
            }
        }

        curb = look.Curb;
        for(int i = 0; i < RoadProfiles.Length; i++)
        {
            (string kind, float carriage, float sidewalkWidth, bool _) = RoadProfiles[i];
            profiles.Add(new RoadNetwork.Profile
            {
                Kind = kind,
                Carriage = carriage / MetersPerUnit,
                Sidewalk = sidewalkWidth / MetersPerUnit,
                Surface = look.Surface[i],
                WorldUv = look.WorldUv,
            });
        }

        // 구간 → Spline. 점 사이는 AutoSmooth(이웃 점 방향으로 자동 곡선)
        SplineContainer container = go.AddComponent<SplineContainer>();
        List<Spline> splines = new List<Spline>();
        List<RoadNetwork.Edge> edges = new List<RoadNetwork.Edge>();
        foreach(ImportEdge edge in data.roadEdges)
        {
            Spline spline = new Spline();
            for(int p = 0; p + 1 < edge.pts.Length; p += 2)
            {
                spline.Add(new float3(edge.pts[p], 0f, edge.pts[p + 1]), TangentMode.AutoSmooth);
            }

            splines.Add(spline);
            edges.Add(new RoadNetwork.Edge { Profile = ProfileIndex(edge.kind), NodeA = edge.a, NodeB = edge.b });
        }

        container.Splines = splines;

        // 같은 노드에 붙은 끝 점끼리 연결 → 씬에서 교차로 점 하나를 끌면 붙은 길이 같이 움직인다
        int nodeCount = data.roadNodes.Length / 2;
        List<SplineKnotIndex>[] atNode = new List<SplineKnotIndex>[nodeCount];
        for(int e = 0; e < edges.Count; e++)
        {
            int last = splines[e].Count - 1;
            if(edges[e].NodeA >= 0) (atNode[edges[e].NodeA] ??= new List<SplineKnotIndex>()).Add(new SplineKnotIndex(e, 0));
            if(edges[e].NodeB >= 0) (atNode[edges[e].NodeB] ??= new List<SplineKnotIndex>()).Add(new SplineKnotIndex(e, last));
        }

        foreach(List<SplineKnotIndex> knots in atNode)
        {
            for(int k = 1; knots != null && k < knots.Count; k++)
            {
                container.KnotLinkCollection.Link(knots[0], knots[k]);
            }
        }

        // 메시를 받을 자식 (구간마다 · 노드마다 하나). 하위 메시 = 차도 · 인도 · 연석
        Transform edgeParent = CreateGroup("Edges", go.transform);
        MeshFilter[] edgeFilters = new MeshFilter[edges.Count];
        for(int e = 0; e < edges.Count; e++)
        {
            RoadNetwork.Profile profile = profiles[edges[e].Profile];
            edgeFilters[e] = CreateRoadPiece($"{profile.Kind}_{e:000}", edgeParent, profile.Surface, look.Sidewalk[edges[e].Profile], curb);
        }

        Transform nodeParent = CreateGroup("Nodes", go.transform);
        MeshFilter[] nodeFilters = new MeshFilter[nodeCount];
        for(int n = 0; n < nodeCount; n++)
        {
            // 교차로 판 재질 = 붙은 길 중 가장 넓은 길의 차도 · 인도 재질
            int widest = -1;
            for(int e = 0; e < edges.Count; e++)
            {
                if(edges[e].NodeA != n && edges[e].NodeB != n)
                {
                    continue;
                }

                int p = edges[e].Profile;
                if(widest < 0 || profiles[p].Carriage > profiles[widest].Carriage)
                {
                    widest = p;
                }
            }

            if(widest < 0)
            {
                widest = 0;
            }

            nodeFilters[n] = CreateRoadPiece($"Node_{n:000}", nodeParent, profiles[widest].Surface, look.Sidewalk[widest], curb);
        }

        RoadNetwork network = go.AddComponent<RoadNetwork>();
        network.SetFlatCurb(look.CurbBand);
        network.Setup(profiles, edges, nodeCount, edgeFilters, nodeFilters, data.plazaNodes);

        // 고가 · 램프(인터체인지)는 보류 (12-06 유저) — 높이 없이 바닥에 깔면 자리만 차지하고 어색함.
        //  높이 · 고가 위 보행이 정해지면 BuildElevated(data, root)를 다시 부른다. 데이터(elevated)는 JSON에 그대로 있음
        return go;
    }

    static int ProfileIndex(string kind)
    {
        for(int i = 0; i < RoadProfiles.Length; i++)
        {
            if(RoadProfiles[i].kind == kind)
            {
                return i;
            }
        }

        return RoadProfiles.Length - 1;   // 모르는 종류 = 골목
    }

    static MeshFilter CreateRoadPiece(string name, Transform parent, Material surface, Material sidewalk, Material curb)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { surface, sidewalk, curb };
        return go.AddComponent<MeshFilter>();
    }

    // 고가 · 램프 — 길 그래프에서 빠짐. 아직은 바닥에 띠로만 (높이 · 보행 미정)
    static void BuildElevated(WorldImportData data, Transform root)
    {
        Transform parent = CreateGroup("Elevated", root);
        Material material = Mat("Road_Elevated", new Color(0.55f, 0.45f, 0.35f));

        for(int i = 0; i < data.elevated.Length; i++)
        {
            ImportRoad road = data.elevated[i];
            GameObject go = new GameObject($"{road.kind}_{i:00}");
            go.transform.SetParent(parent, false);

            SplineContainer container = go.AddComponent<SplineContainer>();
            Spline spline = container.Spline;
            spline.Clear();
            for(int p = 0; p + 1 < road.pts.Length; p += 2)
            {
                spline.Add(new float3(road.pts[p], 0f, road.pts[p + 1]), TangentMode.AutoSmooth);
            }

            RoadRibbon ribbon = go.AddComponent<RoadRibbon>();
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            ribbon.Setup(road.width, LiftElevated);
        }
    }

    // ───────────────────────── 건물 자리 ─────────────────────────
    static void BuildBuildings(WorldImportData data, Transform root)
    {
        Transform parent = CreateGroup("Buildings", root);

        // 층수로 4단계 밝기 (시안 지도와 같은 구분: 0~3층 / 4~7 / 8~11 / 12~)
        Material[] shades =
        {
            Mat("Box_0", new Color(0.86f, 0.86f, 0.84f)),
            Mat("Box_1", new Color(0.76f, 0.77f, 0.78f)),
            Mat("Box_2", new Color(0.66f, 0.68f, 0.71f)),
            Mat("Box_3", new Color(0.56f, 0.59f, 0.64f)),
        };

        for(int i = 0; i < data.buildings.Length; i++)
        {
            ImportBuilding b = data.buildings[i];
            GameObject slot = new GameObject($"B_{i:0000}");
            slot.transform.SetParent(parent, false);
            slot.transform.SetPositionAndRotation(new Vector3(b.x, 0f, b.z), Quaternion.Euler(0f, b.yaw, 0f));

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);   // 에디터 도구에서 씬 모형을 만드는 것 — 런타임 풀 규칙 대상 아님
            box.name = "Box";
            box.transform.SetParent(slot.transform, false);
            box.GetComponent<MeshRenderer>().sharedMaterial = shades[Mathf.Clamp(b.floors / 4, 0, 3)];

            slot.AddComponent<BuildingSlot>().Setup(b.w, b.d, b.floors, box.transform);
        }
    }

    // ───────────────────────── 표식 ─────────────────────────
    static void BuildMarks(WorldImportData data, Transform root)
    {
        Transform parent = CreateGroup("Marks", root);

        foreach(ImportMark m in data.marks)
        {
            GameObject go = new GameObject($"{m.kind}_{m.label}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(m.x, 0f, m.z);

            Vector2[] polygon = new Vector2[m.poly.Length / 2];
            for(int p = 0; p < polygon.Length; p++)
            {
                polygon[p] = new Vector2(m.poly[p * 2], m.poly[p * 2 + 1]);
            }

            go.AddComponent<WorldMark>().Setup(m.label, m.kind, m.r, polygon);
        }
    }

    // ───────────────────────── NavMesh ─────────────────────────
    // 루트 아래 보이는 메시(바닥 · 길 · 상자)로 굽는다. 상자는 장애물, 물은 못 걷는 영역
    static void BakeNavMesh(GameObject root, string region)
    {
        NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.RenderMeshes;
        surface.BuildNavMesh();

        string path = $"{ImportDir}/NavMesh-{Path.GetFileNameWithoutExtension(ScenePath(region))}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
        EditorUtility.SetDirty(surface);
    }

    // ───────────────────────── 도우미 ─────────────────────────
    static Transform CreateGroup(string name, Transform root)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        return go.transform;
    }

    static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    // 머티리얼은 처음 한 번만 만든다 — 이미 있으면 그대로 써서 사용자가 바꾼 색이 유지된다
    static Material Mat(string name, Color color)
    {
        string path = $"{MaterialDir}/Import_{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            return material;
        }

        Directory.CreateDirectory(MaterialDir);
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ───────────────────────── 계약 파일 형식 (export_unity.py와 짝) ─────────────────────────
    [Serializable]
    internal class WorldImportData
    {
        public string region;
        public float[] origin;
        public float metersPerUnit;
        public float floorHeight;
        public ImportSurface ground;
        public ImportSurface[] water;
        public float[] roadNodes;      // x0, z0, x1, z1, ...
        public int[] plazaNodes;       // 둥근 광장 판으로 깔 노드 번호 (길 그래프가 정함: 갈래 5개 이상). 없으면 null
        public ImportEdge[] roadEdges;
        public ImportRoad[] elevated;
        public ImportBuilding[] buildings;
        public ImportMark[] marks;
    }

    [Serializable]
    internal class ImportSurface
    {
        public float[] verts;   // x0, z0, x1, z1, ...
        public int[] tris;
    }

    [Serializable]
    internal class ImportEdge
    {
        public string kind;     // main | street | lane
        public float width;
        public int a;           // 첫 점이 붙은 노드 (-1 = 막다른 끝)
        public int b;           // 끝 점이 붙은 노드
        public float[] pts;
    }

    [Serializable]
    internal class ImportRoad
    {
        public string kind;     // main | ramp
        public float width;
        public float[] pts;
    }

    [Serializable]
    internal class ImportBuilding
    {
        public float x;
        public float z;
        public float yaw;
        public float face;      // 정면이 보는 방향 (도, Unity Y 회전) — export_crop.py만 채움
        public float w;
        public float d;
        public int floors;
        public string kind;     // 면한 길 종류 main · street · lane — export_crop.py만 채움 (시가지 룩데브 건물 고르기)
    }

    [Serializable]
    internal class ImportMark
    {
        public string label;
        public string kind;
        public float x;
        public float z;
        public float r;
        public float[] poly;
    }
}
