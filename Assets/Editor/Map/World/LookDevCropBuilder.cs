using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 룩데브: 시안 한 조각(export_crop.py → gehenna_crop.world.json)을 지금 열린 씬에 깐다 (12-06)
//  · 길 = WorldImporter.BuildRoads 그대로 + 게헨나 도로 재질 (큰길 = 돌 사트 · 거리 = 붉은 바스켓위브 · 골목 = 헤링본)
//    연석 = 평평한 띠(인도 안쪽 0.2유닛) — 인도를 솟게 하지 않는다
//  · 바닥 = 조각 네모 한 장 = 큰 무광 판석 (12-06 유저: 흰 대리석 · 잔디 정원 기각 → 길 밖 전부 회색 석회암 판석)
//    길 · 건물이 그 위를 덮는다 (export_crop.py 가 네모 한 장을 ground 로 넘긴다)
//  · 캐릭터 = 게헨나 4명을 3인칭 캡처 자리에 (크기 · 분위기 비교용)
//  · 건물 = 게헨나 트림 건물 11종 FBX를 0.67배로, 건물 자리마다 폭이 가장 비슷한 것 + 정면이 길을 보게
//    색 = 팔레트 4가지 중 하나 (12-06 유저: 다 같은 색이라 이질감). 가장 가까운 이웃 건물과는 다른 팔레트
//    벽 모양 = 모델마다 변형 (12-06 유저 선택: 기본 하프팀버 · _b 벽돌 + 세로 촘촘 · _c 석조 + 둥근 창머리, gkit.STYLE).
//    모델 종류를 먼저 고르고(예전과 같은 난수 → 같은 자리엔 같은 종류), 변형은 가장 가까운 이웃과 다른 것으로
//  다시 누르면 GehennaCrop 루트를 지우고 새로 깐다. NavMesh는 굽지 않는다(보기 전용).
//  쉽게 말하면: 도시 계획도 한 귀퉁이를 오려서, 진짜 건물 모형과 벽돌 길로 세워 보는 기계.
public static class LookDevCropBuilder
{
    const string Region = "gehenna_crop";
    const string RootName = "GehennaCrop";
    const string RoadDir = "Assets/Map/World/Trim/Road";
    const string GehennaDir = "Assets/Map/World/Trim/Gehenna";
    const string BaseMaterial = GehennaDir + "/M_Trim_Gehenna.mat";   // 셰이더 값(채도 · 그림자 색 등)을 건물과 같게
    const float ModelScale = 1f / 1.5f;    // 건물 FBX = 실제 m → 월드 ÷1.5 규칙 (LookDev_Trim 한 줄과 같은 0.67배)
    const float TileUvScale = 1.5f;        // 타일 한 장 = 2m = 1.33유닛, 길 메시 UV = 유닛 × 0.5 → 0.67 UV마다 한 장
    const float GroundY = 0.005f;          // 다른 바닥과 겹쳐도 깜빡이지 않게
    const float OverlapShrink = 0.3f;      // 건물끼리 이만큼은 겹쳐도 봐줌 (차양 · 처마)
    static readonly Vector3 RootPosition = new Vector3(-10f, 0f, -170f);   // LookDev_Trim 한 줄(z ≈ 0) 앞, 카메라가 보는 -Z 쪽
    // 게헨나는 귀족 지역 · 할렘가로 나눈다 (12-06 유저). 이 조각 = 귀족 지역 → 보라 지붕 하프팀버만, 거친 공방(덧지붕 헛간)과
    //  첫 시험 건물은 뺀다. 할렘가를 만들 때 반대 목록을 쓴다
    // 귀족 지역 재질 세트 = N2 고대비 (12-06 유저, noble_tiles.py): 무광 회색 판석 바닥 · 따뜻한 회색 헤링본 인도 · 검은 화강암 연석 · 숯색 사트 차도
    //  할렘가는 다른 세트 이름으로 (예정)
    const string NobleSet = "noble_n2";
    // 건물 팔레트 (bands_gehenna.py PALETTES): p1 = 기본 시트 그대로, p2~p4 = 벽 · 골조 · 지붕 색만 바꾼 albedo + 같은 normal
    static readonly string[] Palettes = { "p1", "p2", "p3", "p4" };
    const string GroundTile = NobleSet + "_ground";
    const string CharDir = "Assets/Resources_moved/Prefabs/Characters/Gehenna";
    // 3인칭 캡처 자리 = 캐릭터 자리 (월드 x, z, 바라보는 방향). 카메라는 캐릭터 뒤에서 같은 방향을 본다
    static readonly (string Name, float X, float Z, float Yaw)[] Characters =
    {
        ("Hina_InGame", 61f, -150f, 0f), ("Aru_InGame", 68f, -110f, 180f),
        ("Iori_InGame", 90f, -152f, 270f), ("Ako_InGame", 118f, -140f, 180f),
    };
    static readonly string[] NotNoble = { "gehenna_10_workshop", "gehenna_house_a" };

    [MenuItem("Kivotos/Map/LookDev/게헨나 조각 깔기")]
    static void BuildMenu()
    {
        GameLog.Log(Build());
    }

    // CLI: LookDevCropBuilder.Build()  (시안 건물 자리 그대로)
    public static string Build()
    {
        return Build(0, int.MaxValue);
    }

    // CLI: LookDevCropBuilder.BuildDense(줄 수, 최대 건물 수)  (시안 건물 자리 대신 길가 줄집을 빽빽하게, 줄 1 = 길가만)
    public static string BuildDense(int rows, int maxBuildings)
    {
        return Build(rows, maxBuildings);
    }

    static string Build(int denseRows, int maxBuildings)
    {
        Scene scene = SceneManager.GetActiveScene();
        WorldImporter.WorldImportData data = WorldImporter.Load(Region);

        foreach(GameObject old in scene.GetRootGameObjects())
        {
            if(old.name == RootName)
            {
                Object.DestroyImmediate(old);
            }
        }

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = RootPosition;

        BuildSurface(data.ground, "Ground", GroundTile, root.transform);
        WorldImporter.BuildRoads(data, root.transform, new WorldImporter.RoadLook
        {
            // 순서 = WorldImporter.RoadProfiles (main · street · lane)
            // 큰길 · 거리 · 골목 모두 귀족 세트의 차도 · 인도 (임시: 거리 · 골목 전용 세트는 아직 없음, 예전 베이지 인도가 다시 나오지 않게)
            Surface = new[] { RoadMaterial(NobleSet + "_road"), RoadMaterial(NobleSet + "_road"), RoadMaterial(NobleSet + "_road") },
            Sidewalk = new[] { RoadMaterial(NobleSet + "_side"), RoadMaterial(NobleSet + "_side"), RoadMaterial(NobleSet + "_side") },
            Curb = RoadMaterial(NobleSet + "_curb"),
            WorldUv = true,
            CurbBand = 0.2f,   // 평평한 연석 띠 30cm (12-06 유저: 솟은 곡선 연석이 어색함)
        });
        int placed;
        int skipped = denseRows > 0
            ? BuildDense(data, root.transform, denseRows, maxBuildings, out placed)
            : BuildBuildings(data, root.transform, out placed);
        int characters = BuildCharacters(root.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[룩데브 조각] {scene.name} · 길 구간 {data.roadEdges.Length} · 교차로 {data.roadNodes.Length / 2} · 건물 {placed} ({(denseRows > 0 ? $"빽빽 {denseRows}줄 · 못 놓아 민 횟수 {skipped}" : $"겹쳐서 뺀 자리 {skipped}/{data.buildings.Length}")}) · 캐릭터 {characters}";
    }

    // ───────────────────────── 바닥 ─────────────────────────
    static void BuildSurface(WorldImporter.ImportSurface surface, string name, string tile, Transform root)
    {
        int count = surface.verts.Length / 2;
        Vector3[] vertices = new Vector3[count];
        Vector2[] uvs = new Vector2[count];
        for(int i = 0; i < count; i++)
        {
            float x = surface.verts[i * 2];
            float z = surface.verts[i * 2 + 1];
            vertices[i] = new Vector3(x, GroundY, z);
            uvs[i] = new Vector2(x, z) * 0.5f;   // 길 메시와 같은 UV 규칙 → 같은 재질이면 무늬 크기가 같다
        }

        // 지금은 네모 한 장이지만, 경계를 따라 잘린 바닥이 오면 점이 6만 5천 개를 넘을 수 있다 → 32비트 번호 유지
        Mesh mesh = new Mesh { name = $"{Region}_{name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = surface.tris;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();   // 노멀맵용
        mesh.RecalculateBounds();

        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = WorldImporter.SaveMesh(mesh, $"Assets/Map/World/Import/{Region}_{name}.asset");
        go.AddComponent<MeshRenderer>().sharedMaterial = RoadMaterial(tile);
    }

    // ───────────────────────── 캐릭터 ─────────────────────────
    // 에디터 도구라 PrefabUtility로 직접 놓는다 (게임 실행 중 생성이 아님 → 풀 · 리소스 매니저 규칙 대상 아님)
    static int BuildCharacters(Transform root)
    {
        GameObject parent = new GameObject("Characters");
        parent.transform.SetParent(root, false);
        int count = 0;
        foreach(var slot in Characters)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharDir}/{slot.Name}.prefab");
            if(prefab == null)
            {
                continue;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            go.transform.SetPositionAndRotation(new Vector3(slot.X, 0f, slot.Z), Quaternion.Euler(0f, slot.Yaw, 0f));
            count++;
        }
        return count;
    }

    // ───────────────────────── 건물 ─────────────────────────
    class Model
    {
        public GameObject Asset;
        public Bounds Local;   // 0.67배 · FBX 기본 회전을 적용한 상태의 범위. 정면 = +Z 쪽(max.z)
        public string Family;  // 변형 꼬리표를 뗀 이름 (gehenna_04_inn_c → gehenna_04_inn)
        public string Variant; // "" = 기본 하프팀버 · "b" = 벽돌 + 세로 촘촘 · "c" = 석조 + 둥근 창머리
    }

    // 반환 = 겹쳐서 뺀 자리 수
    static int BuildBuildings(WorldImporter.WorldImportData data, Transform root, out int placed)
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
        System.Random paletteRandom = new System.Random(11);   // 모델 고르기 난수와 따로 → 팔레트를 바꿔도 배치는 그대로
        List<(Vector2 Center, int Palette)> painted = new List<(Vector2, int)>();
        System.Random variantRandom = new System.Random(13);
        List<(Vector2 Center, string Variant)> placedVariants = new List<(Vector2, string)>();
        List<Vector2[]> footprints = new List<Vector2[]>();
        placed = 0;
        int skipped = 0;

        foreach(WorldImporter.ImportBuilding slot in data.buildings)
        {
            Model family = PickModel(models.FindAll(m => m.Variant == ""), slot, random);
            Vector2 slotCenter = new Vector2(slot.x, slot.z);
            Model model = PickVariant(models.FindAll(m => m.Family == family.Family), slotCenter, placedVariants, variantRandom);
            Quaternion yaw = Quaternion.Euler(0f, slot.face, 0f);
            Vector3 forward = yaw * Vector3.forward;

            // 정면 가운데를 건물 자리 앞선(중심 + 정면 방향 × 깊이/2)에 맞춘다 → 길과의 간격은 시안 그대로
            Vector3 frontCenter = new Vector3(slot.x, 0f, slot.z) + forward * (slot.d * 0.5f);
            Vector3 localFront = new Vector3(model.Local.center.x, 0f, model.Local.max.z);
            Vector3 position = frontCenter - yaw * localFront;

            Vector2[] footprint = Footprint(model.Local, yaw, position);
            if(OverlapsAny(footprint, footprints))
            {
                skipped++;
                continue;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model.Asset, parent);   // 에디터 도구의 씬 배치 — 런타임 풀 규칙 대상 아님
            Vector2 center = new Vector2(position.x, position.z);
            int palette = PickPalette(center, painted, paletteRandom);
            painted.Add((center, palette));
            ApplyTrim(go, trims[palette]);
            go.transform.localScale *= ModelScale;
            go.transform.localRotation = yaw * go.transform.localRotation;
            go.transform.localPosition = position;
            footprints.Add(footprint);
            placedVariants.Add((slotCenter, model.Variant));
            placed++;
        }

        return skipped;
    }

    // ───────────────────────── 빽빽 배치 (12-06 유저: "지금 조각 크기에 건물을 빽빽하게") ─────────────────────────
    // 시안 건물 자리를 버리고, 길마다 양쪽에 줄집을 붙여 깐다. 줄 0 = 길가, 줄 1 · 2 = 그 뒤로 한 줄씩(뒷골목 AlleyGap 띄움, 같은 길을 봄)
    //  자리마다: 종류 무작위(바로 옆 집과 다른 것) → 변형 · 팔레트는 가장 가까운 이웃과 다르게 → 실제 모델 폭만큼 앞으로
    //  못 놓는 자리(다른 길 · 다른 건물 · 조각 밖에 걸림)는 Step 만큼 밀어 다시. 줄 0 을 모든 길에 먼저 다 깔고 다음 줄로 → 길가가 먼저 찬다
    //  쉽게 말하면: 길을 따라 걸으며 집을 한 채씩 어깨를 붙여 세우고, 자리가 안 나면 한 걸음 옆으로
    const float Setback = 0.3f;     // 인도 끝 ~ 건물 정면 (유닛)
    const float LotGap = 0.15f;     // 옆집과 틈
    const float RowDepth = 8f;      // 줄 하나의 깊이 (가장 깊은 모델 ≈ 7유닛 + 여유)
    const float AlleyGap = 2f;      // 앞줄 뒤 ~ 뒷줄 정면 (뒷골목)
    const float Step = 1f;          // 못 놓을 때 미는 거리
    const float RoadClear = 0.2f;   // 다른 길과 최소 간격 (인도 끝 기준)

    static int BuildDense(WorldImporter.WorldImportData data, Transform root, int rows, int maxBuildings, out int placed)
    {
        Transform parent = new GameObject("Buildings").transform;
        parent.SetParent(root, false);

        List<Model> models = LoadModels();
        List<Model> families = models.FindAll(m => m.Variant == "");
        Material[] trims = new Material[Palettes.Length];
        for(int i = 0; i < Palettes.Length; i++)
        {
            trims[i] = TrimMaterial(Palettes[i]);
        }

        // 길 = (점들, 반폭). 조각 한 변 = 바닥 네모의 가장 큰 x
        List<(Vector2[] Pts, float Half)> roads = new List<(Vector2[], float)>();
        foreach(WorldImporter.ImportEdge edge in data.roadEdges)
        {
            Vector2[] pts = new Vector2[edge.pts.Length / 2];
            for(int i = 0; i < pts.Length; i++)
            {
                pts[i] = new Vector2(edge.pts[i * 2], edge.pts[i * 2 + 1]);
            }

            roads.Add((pts, edge.width * 0.5f));
        }

        float side = 0f;
        for(int i = 0; i < data.ground.verts.Length; i += 2)
        {
            side = Mathf.Max(side, data.ground.verts[i]);
        }

        System.Random familyRandom = new System.Random(21);
        System.Random paletteRandom = new System.Random(11);
        System.Random variantRandom = new System.Random(13);
        List<(Vector2 Center, int Palette)> painted = new List<(Vector2, int)>();
        List<(Vector2 Center, string Variant)> placedVariants = new List<(Vector2, string)>();
        List<Vector2[]> footprints = new List<Vector2[]>();
        placed = 0;
        int pushed = 0;

        for(int row = 0; row < rows; row++)
        {
            foreach((Vector2[] Pts, float Half) road in roads)
            {
                float length = PolylineLength(road.Pts);
                foreach(float sideSign in new[] { -1f, 1f })
                {
                    float t = 0f;
                    string previous = null;
                    while(t < length && placed < maxBuildings)
                    {
                        List<Model> choices = families.FindAll(m => m.Family != previous);
                        Model family = choices[familyRandom.Next(choices.Count)];
                        float width = family.Local.size.x;
                        if(t + width > length)
                        {
                            break;
                        }

                        Sample(road.Pts, t + width * 0.5f, out Vector2 point, out Vector2 dir);
                        Vector2 normal = new Vector2(-dir.y, dir.x) * sideSign;
                        Vector2 front = point + normal * (road.Half + Setback + row * (RowDepth + AlleyGap));
                        Model model = PickVariant(models.FindAll(m => m.Family == family.Family), front, placedVariants, variantRandom);

                        Quaternion yaw = Quaternion.Euler(0f, Mathf.Atan2(-normal.x, -normal.y) * Mathf.Rad2Deg, 0f);   // 정면(+Z)이 길을 봄
                        Vector3 localFront = new Vector3(model.Local.center.x, 0f, model.Local.max.z);
                        Vector3 position = new Vector3(front.x, 0f, front.y) - yaw * localFront;
                        Vector2[] footprint = Footprint(model.Local, yaw, position);
                        if(Fits(footprint, roads, side) == false || OverlapsAny(footprint, footprints))
                        {
                            t += Step;
                            pushed++;
                            continue;
                        }

                        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model.Asset, parent);   // 에디터 도구의 씬 배치 — 런타임 풀 규칙 대상 아님
                        Vector2 center = new Vector2(position.x, position.z);
                        int palette = PickPalette(center, painted, paletteRandom);
                        painted.Add((center, palette));
                        ApplyTrim(go, trims[palette]);
                        go.transform.localScale *= ModelScale;
                        go.transform.localRotation = yaw * go.transform.localRotation;
                        go.transform.localPosition = position;
                        footprints.Add(footprint);
                        placedVariants.Add((front, model.Variant));
                        previous = family.Family;
                        placed++;
                        t += width + LotGap;
                    }
                }
            }
        }

        return pushed;
    }

    static float PolylineLength(Vector2[] pts)
    {
        float length = 0f;
        for(int i = 1; i < pts.Length; i++)
        {
            length += Vector2.Distance(pts[i - 1], pts[i]);
        }

        return length;
    }

    // 폴리라인 위 길이 s 지점과 그 구간 방향
    static void Sample(Vector2[] pts, float s, out Vector2 point, out Vector2 dir)
    {
        for(int i = 1; i < pts.Length; i++)
        {
            float segment = Vector2.Distance(pts[i - 1], pts[i]);
            if(s <= segment || i == pts.Length - 1)
            {
                dir = (pts[i] - pts[i - 1]).normalized;
                point = pts[i - 1] + dir * Mathf.Min(s, segment);
                return;
            }

            s -= segment;
        }

        point = pts[0];
        dir = Vector2.right;
    }

    // 건물 바닥이 조각 안 · 모든 길(반폭 + RoadClear)에서 떨어져 있나: 바닥 네 변과 길 구간 사이 거리 + 길 끝점이 바닥 안에 들었는지
    static bool Fits(Vector2[] footprint, List<(Vector2[] Pts, float Half)> roads, float side)
    {
        foreach(Vector2 corner in footprint)
        {
            if(corner.x < 0.3f || corner.y < 0.3f || corner.x > side - 0.3f || corner.y > side - 0.3f)
            {
                return false;
            }
        }

        foreach((Vector2[] Pts, float Half) road in roads)
        {
            float need = road.Half + RoadClear;
            for(int i = 1; i < road.Pts.Length; i++)
            {
                for(int k = 0; k < footprint.Length; k++)
                {
                    if(SegmentDistance(road.Pts[i - 1], road.Pts[i], footprint[k], footprint[(k + 1) % footprint.Length]) < need)
                    {
                        return false;
                    }
                }
            }

            if(Inside(road.Pts[0], footprint) || Inside(road.Pts[road.Pts.Length - 1], footprint))
            {
                return false;
            }
        }

        return true;
    }

    static float SegmentDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if(Cross(b - a, c - a) * Cross(b - a, d - a) < 0f && Cross(d - c, a - c) * Cross(d - c, b - c) < 0f)
        {
            return 0f;   // 교차
        }

        return Mathf.Min(Mathf.Min(PointSegment(a, c, d), PointSegment(b, c, d)), Mathf.Min(PointSegment(c, a, b), PointSegment(d, a, b)));
    }

    static float Cross(Vector2 u, Vector2 v)
    {
        return u.x * v.y - u.y * v.x;
    }

    static float PointSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return Vector2.Distance(p, a + ab * t);
    }

    // 볼록 사각형 안 (네 변 모두 같은 쪽)
    static bool Inside(Vector2 p, Vector2[] quad)
    {
        float sign = 0f;
        for(int i = 0; i < quad.Length; i++)
        {
            float c = Cross(quad[(i + 1) % quad.Length] - quad[i], p - quad[i]);
            if(sign == 0f)
            {
                sign = Mathf.Sign(c);
            }
            else if(Mathf.Sign(c) != sign)
            {
                return false;
            }
        }

        return true;
    }

    // 같은 종류의 변형 중에서, 가장 가까운 이미 놓인 건물과 다른 변형을 무작위로 (변형이 하나뿐이면 그것)
    static Model PickVariant(List<Model> variants, Vector2 center, List<(Vector2 Center, string Variant)> placed, System.Random random)
    {
        string nearest = null;
        float best = float.MaxValue;
        foreach((Vector2 Center, string Variant) other in placed)
        {
            float distance = (other.Center - center).sqrMagnitude;
            if(distance < best)
            {
                best = distance;
                nearest = other.Variant;
            }
        }

        List<Model> candidates = variants.FindAll(m => m.Variant != nearest);
        if(candidates.Count == 0)
        {
            candidates = variants;
        }

        candidates.Sort((a, b) => string.CompareOrdinal(a.Variant, b.Variant));   // FindAssets 순서와 상관없이 같은 결과
        return candidates[random.Next(candidates.Count)];
    }

    // 가장 가까운 이미 칠한 건물의 팔레트만 빼고 무작위 → 바로 옆집끼리 같은 색이 나오지 않게
    internal static int PickPalette(Vector2 center, List<(Vector2 Center, int Palette)> painted, System.Random random)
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

        int pick = random.Next(Palettes.Length - (nearest >= 0 ? 1 : 0));
        if(nearest >= 0 && pick >= nearest)
        {
            pick++;
        }

        return pick;
    }

    // 팔레트 재질: 처음 한 번만 만든다(있으면 그대로). 셰이더 값 · normal 은 기본 재질 복사, albedo 만 팔레트 시트로
    static Material TrimMaterial(string palette)
    {
        Material baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial);
        if(palette == Palettes[0])
        {
            return baseMaterial;
        }

        string path = $"{GehennaDir}/M_Trim_Gehenna_{palette}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            return material;
        }

        string albedoPath = $"{GehennaDir}/trim_gehenna_{palette}_albedo.png";
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        if(albedo == null)
        {
            throw new FileNotFoundException($"{albedoPath} 없음 — trim_sheet.py -- gehenna:{palette} 로 구운 뒤 복사");
        }

        material = new Material(baseMaterial);
        material.SetTexture("_BaseMap", albedo);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // FBX는 재질 없이(기본 Lit) 들어온다 → 게헨나 트림 재질(보라 슬레이트 · 자홍/남보라 골조 아틀라스)을 하위 메시 전부에
    internal static void ApplyTrim(GameObject go, Material trim)
    {
        foreach(Renderer renderer in go.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = new Material[renderer.sharedMaterials.Length];
            for(int i = 0; i < materials.Length; i++)
            {
                materials[i] = trim;
            }

            renderer.sharedMaterials = materials;
        }
    }

    static List<Model> LoadModels()
    {
        List<Model> models = new List<Model>();
        foreach(string guid in AssetDatabase.FindAssets("gehenna_ t:Model", new[] { GehennaDir }))
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            string family = asset.name;
            string variant = "";
            if(family.EndsWith("_b") || family.EndsWith("_c"))
            {
                variant = family.Substring(family.Length - 1);
                family = family.Substring(0, family.Length - 2);
            }

            if(System.Array.IndexOf(NotNoble, family) >= 0)
            {
                continue;
            }

            // 범위 재기: 잠깐 세워서 렌더러 범위를 합친다 (FBX 기본 회전 · 0.67배 적용 상태)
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
            models.Add(new Model { Asset = asset, Local = bounds, Family = family, Variant = variant });
        }

        return models;
    }

    // 폭 차이 + 깊이가 넘치는 만큼(반만 셈)이 가장 작은 3개 중 하나 → 같은 건물만 줄지어 서지 않게
    static Model PickModel(List<Model> models, WorldImporter.ImportBuilding slot, System.Random random)
    {
        List<Model> sorted = new List<Model>(models);
        sorted.Sort((a, b) => Score(a, slot).CompareTo(Score(b, slot)));
        return sorted[random.Next(Mathf.Min(3, sorted.Count))];
    }

    static float Score(Model model, WorldImporter.ImportBuilding slot)
    {
        return Mathf.Abs(model.Local.size.x - slot.w) + 0.5f * Mathf.Max(0f, model.Local.size.z - slot.d);
    }

    // 바닥 사각형 네 꼭짓점 (xz) — 차양 · 처마 몫만큼 줄여서
    internal static Vector2[] Footprint(Bounds local, Quaternion yaw, Vector3 position)
    {
        float x0 = local.min.x + OverlapShrink, x1 = local.max.x - OverlapShrink;
        float z0 = local.min.z + OverlapShrink, z1 = local.max.z - OverlapShrink;
        Vector3[] corners = { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1) };
        Vector2[] result = new Vector2[4];
        for(int i = 0; i < 4; i++)
        {
            Vector3 p = position + yaw * corners[i];
            result[i] = new Vector2(p.x, p.z);
        }

        return result;
    }

    internal static bool OverlapsAny(Vector2[] footprint, List<Vector2[]> others)
    {
        foreach(Vector2[] other in others)
        {
            if(Overlaps(footprint, other))
            {
                return true;
            }
        }

        return false;
    }

    // 분리축 검사: 두 볼록 사각형의 변 방향 4개 중 하나라도 투영이 안 겹치면 떨어져 있다
    static bool Overlaps(Vector2[] a, Vector2[] b)
    {
        foreach(Vector2[] shape in new[] { a, b })
        {
            for(int i = 0; i < shape.Length; i++)
            {
                Vector2 edge = shape[(i + 1) % shape.Length] - shape[i];
                Vector2 axis = new Vector2(-edge.y, edge.x);
                Project(a, axis, out float minA, out float maxA);
                Project(b, axis, out float minB, out float maxB);
                if(maxA < minB || maxB < minA)
                {
                    return false;
                }
            }
        }

        return true;
    }

    static void Project(Vector2[] shape, Vector2 axis, out float min, out float max)
    {
        min = max = Vector2.Dot(shape[0], axis);
        for(int i = 1; i < shape.Length; i++)
        {
            float d = Vector2.Dot(shape[i], axis);
            min = Mathf.Min(min, d);
            max = Mathf.Max(max, d);
        }
    }

    // ───────────────────────── 도로 재질 ─────────────────────────
    // 처음 한 번만 만든다(이미 있으면 그대로 → 에디터에서 바꾼 값 유지). 셰이더 값은 게헨나 건물 재질을 복사
    internal static Material RoadMaterial(string name)
    {
        string path = $"{RoadDir}/M_Road_{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            return material;
        }

        string albedoPath = $"{RoadDir}/{name}_albedo.png";
        string normalPath = $"{RoadDir}/{name}_normal.png";
        if(File.Exists(albedoPath) == false || File.Exists(normalPath) == false)
        {
            throw new FileNotFoundException($"{albedoPath} 없음 — docs/08_Field/Concept/WorldArt/road_tiles.py 로 구운 뒤 복사");
        }

        TextureImporter normalImporter = (TextureImporter)AssetImporter.GetAtPath(normalPath);
        if(normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
        material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        material.SetTextureScale("_BaseMap", new Vector2(TileUvScale, TileUvScale));
        material.SetFloat("_UseNormalMap", 1f);
        material.EnableKeyword("_NORMALMAP");
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
