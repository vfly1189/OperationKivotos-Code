using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 블록 추출 — 원작 스테이지 프리팹 한 판을 "놓을 수 있는 블록"으로 정리해서 Parts/<테마>/Blocks/에 저장한다.
//
//  1. 펼치기   : 보이지 않는 씬에 스테이지를 놓고 프리팹 연결을 완전히 푼다(Unpack), 깨진 스크립트를 뗀다
//  2. 맞추기   : 긴 축을 Z로 → 충돌체를 붙이고 광선으로 "걷는 길"을 잰다 → 걷는 면 높이 = 0, 출입구 가운데 = x 0
//               출입구를 막는 Collision 벽은 Gate_PlusZ / Gate_MinusZ 묶음으로 옮긴다 (블록을 이을 때 그 묶음만 끈다)
//  3. 정리     : 라이트 · 빈 Animator · 깨진 메시/애니 빼기 · 자르기 상자 밖 배경 지우기
//  4. 저장     : 블록 프리팹 저장
//  5. 복사     : 프리팹이 쓰는 원본 에셋을 추적 폴더로 복사
//  6. 주소 교체: 복사본 파일 안의 "원본 GUID"를 "복사본 GUID"로 바꿔 쓴다 → 원본 참조 0개
//  7. 기록     : MapBlockDef 만들기/갱신 + 카탈로그 등록
//
// 에디터 전용 도구라 GameObject를 직접 만들고 DestroyImmediate로 지운다 (오브젝트 풀 규칙은 게임 실행 중 대상).
public static class MapBlockBuilder
{
    public const float CellSize = 2f;        // 격자 칸 = 2유닛 (캐릭터 두 명 폭)
    public const float DefaultMargin = 8f;   // 자르기 상자 기본 = 바닥 + 사방 8유닛
    public const string StageChildName = "Stage";
    const float CropHeight = 10000f;         // 자르기는 높이를 안 본다 (위로 솟은 고층 건물은 남긴다)

    // 걷는 길 재기
    const float SampleStep = 0.25f;   // 광선 간격 (출입구 가운데 오차 ≈ 이 값의 절반)
    const float WalkStep = 0.35f;     // 걷는 면 ± 이 높이까지 = 같은 바닥 (경계석 · 턱은 넘는다)
    const float HeadHeight = 1.8f;    // 걷는 면 위로 이 높이 안에 충돌체가 있으면 못 지나감 (캐릭터 키 ≈ 1.05)
    const float EndDepth = 10f;       // 출입구 폭 = 길 끝에서 이 깊이 안쪽 줄 중 가장 넓은 줄
    public const string GatePrefix = "Gate_";

    public class Report
    {
        public string Name;
        public string Error;
        public Vector2Int Cells;
        public int RemovedObjects, RemovedLights, RemovedMissingScripts, RemovedAnimators, AddedColliders;
        public int RemovedBrokenMeshes, RemovedBrokenAnimations;   // 원본부터 에셋이 빠져 있던 껍데기
        public string Alignment;   // 걷는 면 높이 · 출입구 가운데 · 남은 어긋남 · 막는 벽 수
        public int Copied, Reused;
        public List<string> Leftover = new List<string>();   // 복사 후에도 원본을 가리키는 에셋 (0이어야 정상)
        public MapBlockDef Def;
    }

    // cropOverride = 블록 배치 도구에서 손으로 조절한 자르기 상자. null이면 기존 값 → 없으면 기본값.
    public static Report Extract(GameObject stagePrefab, string theme, Bounds? cropOverride = null)
    {
        Report report = new Report { Name = stagePrefab.name };
        string blockDir = MapPartBuilder.EnsureDir(MapPartBuilder.ThemeDir(theme) + "/Blocks");
        string prefabPath = $"{blockDir}/{MapPartBuilder.Safe(stagePrefab.name)}.prefab";
        string defPath = $"{blockDir}/{MapPartBuilder.Safe(stagePrefab.name)}_Block.asset";
        MapBlockDef def = AssetDatabase.LoadAssetAtPath<MapBlockDef>(defPath);

        Vector2 floorSize;
        Vector2Int sizeCells;
        Bounds crop;
        List<MapBlockEntrance> measured;

        // ── 1~4. 보이지 않는 씬에서 정리하고 프리팹으로 저장 ──
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject stage = (GameObject)PrefabUtility.InstantiatePrefab(stagePrefab, scene);
            PrefabUtility.UnpackPrefabInstance(stage, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            stage.name = StageChildName;

            // 원작 스크립트(Scripts~ 폴더라 유니티가 안 읽음)가 붙어 있던 자리 = 깨진 스크립트 → 떼야 저장된다
            foreach (Transform t in stage.GetComponentsInChildren<Transform>(true))
            {
                report.RemovedMissingScripts += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            }

            GameObject root = new GameObject(stagePrefab.name);
            SceneManager.MoveGameObjectToScene(root, scene);
            stage.transform.SetParent(root.transform, true);

            // ── 2. 맞추기: 긴 축 = Z, 걷는 면 = y 0, 출입구 가운데 = x 0 ──
            Transform terrain = stage.transform.Find("Terrain");
            Transform collision = stage.transform.Find("Collision");
            if (!TryFloorBounds(stage.transform, terrain, collision, out Bounds floor))
            {
                report.Error = "바닥(Terrain · Collision · 렌더러)을 못 찾음";
                return report;
            }
            if (floor.size.x > floor.size.z)
            {
                Quaternion yaw = Quaternion.Euler(0f, 90f, 0f);   // 원점 기준으로 통째로 90° — 긴 축이 Z로 간다
                stage.transform.SetPositionAndRotation(yaw * stage.transform.position, yaw * stage.transform.rotation);
                TryFloorBounds(stage.transform, terrain, collision, out floor);
            }

            // 광선으로 재려면 바닥 · 벽에 충돌체가 먼저 있어야 한다
            report.AddedColliders = MakeColliders(collision, hideRenderers: true)
                                  + MakeColliders(terrain, hideRenderers: false);

            Walkway walk = MeasureWalkway(scene, floor, terrain);
            if (walk == null)
            {
                report.Error = "걷는 길을 못 찾음 (바닥 충돌체에 광선이 안 맞음)";
                return report;
            }
            string gatePlus = MakeGate(collision, MapBlockSide.PlusZ, walk, out int gatesPlus);
            string gateMinus = MakeGate(collision, MapBlockSide.MinusZ, walk, out int gatesMinus);

            Vector3 shift = new Vector3(-walk.AlignX, -walk.Height, -floor.center.z);
            stage.transform.position += shift;
            floor.center += shift;
            floorSize = new Vector2(floor.size.x, floor.size.z);

            // 폭 = 루트(x 0)에서 바닥 끝까지 먼 쪽 기준으로 양쪽 같은 칸 → 짝수. 칸 사각형 가운데 = 격자 줄 = 출입구 가운데
            int halfCells = Mathf.CeilToInt(Mathf.Max(-floor.min.x, floor.max.x) / CellSize - 0.01f);
            sizeCells = new Vector2Int(halfCells * 2, Mathf.CeilToInt(floorSize.y / CellSize - 0.01f));

            measured = new List<MapBlockEntrance>
            {
                MakeEntrance(MapBlockSide.PlusZ, walk.PlusZ, walk.AlignX, gatePlus),
                MakeEntrance(MapBlockSide.MinusZ, walk.MinusZ, walk.AlignX, gateMinus),
            };
            report.Alignment =
                $"걷는 면 {walk.Height:F2}→0 · 길 가운데 +Z {walk.PlusZ.Center:F2} / −Z {walk.MinusZ.Center:F2} → 기준 {walk.AlignX:F2} " +
                $"(남은 어긋남 ±{Mathf.Abs(walk.PlusZ.Center - walk.MinusZ.Center) * 0.5f:F2}) · 폭 {walk.PlusZ.Width:F2} / {walk.MinusZ.Width:F2} · " +
                $"막는 벽 +Z {gatesPlus} / −Z {gatesMinus}";

            crop = cropOverride
                ?? (def != null && def.Crop.size != Vector3.zero ? def.Crop
                    : new Bounds(new Vector3(floor.center.x, 0f, 0f),
                                 new Vector3(floorSize.x + DefaultMargin * 2f, CropHeight, floorSize.y + DefaultMargin * 2f)));

            // ── 3. 정리 ──
            report.RemovedLights = RemoveLights(stage.transform);
            report.RemovedAnimators = RemoveEmptyAnimators(stage.transform);
            RemoveBroken(stage.transform, report);
            report.RemovedObjects = CropOutside(stage.transform, crop, terrain, collision);

            // ── 4. 저장 (아직 원본 에셋을 가리키는 상태) ──
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        // ── 5~6. 복사 + 주소 교체 ──
        CopyAndRemap(prefabPath, theme, report);

        // ── 7. 기록 ──
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        bool fresh = def == null;
        if (fresh)
        {
            def = ScriptableObject.CreateInstance<MapBlockDef>();
            AssetDatabase.CreateAsset(def, defPath);
        }
        // Z 양 끝 출입구는 매번 새로 잰 값. 옆변(±X)에 손으로 추가한 출입구만 유지한다.
        List<MapBlockEntrance> entrances = measured;
        if (!fresh) entrances.AddRange(def.Entrances.Where(e => e.Side == MapBlockSide.PlusX || e.Side == MapBlockSide.MinusX));
        string sourceGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(stagePrefab));
        def.EditorSet(prefab, theme, stagePrefab.name, sourceGuid, floorSize, sizeCells, CellSize, crop, entrances);
        EditorUtility.SetDirty(def);

        MapPartCatalog catalog = MapPartBuilder.LoadCatalog(theme, true);
        catalog.EditorAddBlock(def);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        report.Cells = def.SizeCells;
        report.Def = def;
        return report;
    }

    // ───────────────────────── 2. 바닥 ─────────────────────────

    // 걷는 바닥 = Terrain 렌더러 범위. 없으면 Collision 범위, 그것도 없으면 전체 렌더러.
    static bool TryFloorBounds(Transform stage, Transform terrain, Transform collision, out Bounds floor)
    {
        if (TryBounds(terrain, out floor)) return true;
        if (TryBounds(collision, out floor)) return true;
        return TryBounds(stage, out floor);
    }

    static bool TryBounds(Transform t, out Bounds result)
    {
        result = default;
        if (t == null) return false;
        bool any = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            Bounds b = WorldBounds(r);
            if (!any) { result = b; any = true; }
            else result.Encapsulate(b);
        }
        foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
        {
            Bounds b = ColliderWorldBounds(c);
            if (!any) { result = b; any = true; }
            else result.Encapsulate(b);
        }
        return any;
    }

    // 렌더러 bounds는 보이지 않는 씬에서 막 옮긴 직후 갱신이 늦을 수 있다 → 메시 꼭짓점 8개를 직접 옮겨서 잰다.
    static Bounds WorldBounds(Renderer r)
    {
        MeshFilter mf = r.GetComponent<MeshFilter>();
        if (r is MeshRenderer && mf != null && mf.sharedMesh != null)
        {
            return Transform(mf.sharedMesh.bounds, r.transform.localToWorldMatrix);
        }
        return r.bounds;
    }

    static Bounds ColliderWorldBounds(Collider c)
    {
        if (c is BoxCollider box) return Transform(new Bounds(box.center, box.size), c.transform.localToWorldMatrix);
        if (c is MeshCollider mc && mc.sharedMesh != null) return Transform(mc.sharedMesh.bounds, c.transform.localToWorldMatrix);
        return c.bounds;
    }

    static Bounds Transform(Bounds local, Matrix4x4 m)
    {
        Bounds result = new Bounds(m.MultiplyPoint3x4(local.min), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            result.Encapsulate(m.MultiplyPoint3x4(new Vector3(
                (i & 1) == 0 ? local.min.x : local.max.x,
                (i & 2) == 0 ? local.min.y : local.max.y,
                (i & 4) == 0 ? local.min.z : local.max.z)));
        }
        return result;
    }

    // ───────────────────────── 2. 걷는 길 재기 ─────────────────────────

    struct Span
    {
        public float Min, Max;   // x 범위 (원본 좌표)
        public float Center => (Min + Max) * 0.5f;
        public float Width => Max - Min;
    }

    class Walkway
    {
        public float Height;             // 걷는 면 높이 (원본 좌표)
        public float ReachMinZ, ReachMaxZ; // 걸어서 닿는 범위의 z 양 끝 (가장자리)
        public Span PlusZ, MinusZ;       // 각 끝의 걷는 폭
        public float AlignX;             // 루트로 삼을 x = 두 출입구 가운데의 평균
    }

    // 바닥을 SampleStep 간격 격자로 나눠서
    //  ① 위에서 광선 → 맞은 바닥(Terrain) 높이 중 가장 많은 값 = 걷는 면
    //  ② 걷는 면이고 그 위 머리 높이까지 충돌체가 없는 칸 = 걸을 수 있는 칸
    //  ③ 바닥 가운데에서 물 채우듯 퍼진다 → 닿는 칸 = 걷는 길 (벽 뒤 막힌 인도는 빠진다)
    //  ④ 길의 +Z / −Z 끝에서 EndDepth 안쪽 줄 중 가장 넓은 줄 = 출입구 폭
    static Walkway MeasureWalkway(Scene scene, Bounds floor, Transform terrain)
    {
        Physics.SyncTransforms();   // 막 붙인 충돌체 · 막 돌린 위치를 물리 쪽에 반영
        PhysicsScene physics = scene.GetPhysicsScene();
        RaycastHit[] hits = new RaycastHit[32];
        Collider[] overlaps = new Collider[1];
        bool IsGround(Collider c) => terrain == null || c.transform.IsChildOf(terrain);

        int nx = Mathf.CeilToInt(floor.size.x / SampleStep), nz = Mathf.CeilToInt(floor.size.z / SampleStep);
        float X(int i) => floor.min.x + (i + 0.5f) * SampleStep;
        float Z(int j) => floor.min.z + (j + 0.5f) * SampleStep;
        float top = floor.max.y + 10f;

        // ① 바닥 높이 + 투표
        float[,] ground = new float[nx, nz];
        Dictionary<int, int> votes = new Dictionary<int, int>();
        for (int i = 0; i < nx; i++)
        for (int j = 0; j < nz; j++)
        {
            ground[i, j] = float.NaN;
            int count = physics.Raycast(new Vector3(X(i), top, Z(j)), Vector3.down, hits, top - floor.min.y + 10f,
                                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int k = 0; k < count; k++)
            {
                if (!IsGround(hits[k].collider) || hits[k].distance >= best) continue;
                best = hits[k].distance;
                ground[i, j] = hits[k].point.y;
            }
            if (float.IsNaN(ground[i, j])) continue;
            int key = Mathf.RoundToInt(ground[i, j] * 20f);   // 0.05 단위로 묶어서 센다
            votes[key] = votes.TryGetValue(key, out int v) ? v + 1 : 1;
        }
        if (votes.Count == 0) return null;
        float height = votes.OrderByDescending(kv => kv.Value).First().Key / 20f;

        // ② 걸을 수 있는 칸: 머리 공간(걷는 면+턱 ~ 머리 높이)에 겹치는 충돌체가 없어야 한다
        //    (광선은 벽 윗면만 맞으므로 높은 벽을 못 거른다 → 상자 겹침으로 본다)
        Vector3 half = new Vector3(SampleStep * 0.5f, (HeadHeight - WalkStep) * 0.5f, SampleStep * 0.5f);
        float boxY = height + (WalkStep + HeadHeight) * 0.5f;
        bool[,] walkable = new bool[nx, nz];
        for (int i = 0; i < nx; i++)
        for (int j = 0; j < nz; j++)
        {
            if (float.IsNaN(ground[i, j]) || Mathf.Abs(ground[i, j] - height) > WalkStep) continue;
            walkable[i, j] = physics.OverlapBox(new Vector3(X(i), boxY, Z(j)), half, overlaps, Quaternion.identity,
                                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) == 0;
        }

        // ③ 바닥 가운데에서 가장 가까운 걸을 수 있는 칸부터 퍼지기
        int si = -1, sj = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < nx; i++)
        for (int j = 0; j < nz; j++)
        {
            if (!walkable[i, j]) continue;
            float d = new Vector2(X(i) - floor.center.x, Z(j) - floor.center.z).sqrMagnitude;
            if (d < bestDist) { bestDist = d; si = i; sj = j; }
        }
        if (si < 0) return null;

        bool[,] reach = new bool[nx, nz];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        reach[si, sj] = true;
        queue.Enqueue(new Vector2Int(si, sj));
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        int minJ = sj, maxJ = sj;
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            minJ = Mathf.Min(minJ, c.y);
            maxJ = Mathf.Max(maxJ, c.y);
            foreach (Vector2Int d in dirs)
            {
                Vector2Int n = c + d;
                if (n.x < 0 || n.y < 0 || n.x >= nx || n.y >= nz || reach[n.x, n.y] || !walkable[n.x, n.y]) continue;
                reach[n.x, n.y] = true;
                queue.Enqueue(n);
            }
        }

        // ④ 끝에서 EndDepth 안쪽 줄 중 가장 넓은 줄 (같으면 끝에 가까운 줄)
        Span WidestRow(int from, int step)
        {
            Span best = default;
            int rows = Mathf.RoundToInt(EndDepth / SampleStep);
            for (int r = 0, j = from; r <= rows && j >= 0 && j < nz; r++, j -= step)
            {
                int lo = -1, hi = -1;
                for (int i = 0; i < nx; i++)
                {
                    if (!reach[i, j]) continue;
                    if (lo < 0) lo = i;
                    hi = i;
                }
                if (lo < 0) continue;
                Span s = new Span { Min = X(lo) - SampleStep * 0.5f, Max = X(hi) + SampleStep * 0.5f };
                if (s.Width > best.Width + 0.001f) best = s;
            }
            return best;
        }

        Walkway w = new Walkway
        {
            Height = height,
            ReachMinZ = Z(minJ) - SampleStep * 0.5f,
            ReachMaxZ = Z(maxJ) + SampleStep * 0.5f,
            PlusZ = WidestRow(maxJ, 1),
            MinusZ = WidestRow(minJ, -1),
        };
        w.AlignX = (w.PlusZ.Center + w.MinusZ.Center) * 0.5f;
        return w;
    }

    // 길 끝 너머에 있으면서 출입구 폭과 겹치는 Collision 벽 = 출입구를 막는 벽 → Gate_<변> 묶음으로 옮긴다.
    // 블록끼리 이을 때 이 묶음만 끄면 길이 트인다. 돌려주는 값 = 묶음 경로 (Stage 기준, 없으면 빈 문자열)
    static string MakeGate(Transform collision, MapBlockSide side, Walkway walk, out int count)
    {
        count = 0;
        if (collision == null) return "";

        bool plus = side == MapBlockSide.PlusZ;
        Span span = plus ? walk.PlusZ : walk.MinusZ;
        List<Transform> walls = new List<Transform>();
        foreach (Collider c in collision.GetComponentsInChildren<Collider>(true))
        {
            Bounds b = ColliderWorldBounds(c);
            bool beyond = plus ? b.min.z >= walk.ReachMaxZ - SampleStep : b.max.z <= walk.ReachMinZ + SampleStep;
            bool across = b.max.x > span.Min && b.min.x < span.Max;
            bool blocks = b.max.y > walk.Height + WalkStep && b.min.y < walk.Height + HeadHeight;
            if (beyond && across && blocks && !c.transform.name.StartsWith(GatePrefix)) walls.Add(c.transform);
        }
        if (walls.Count == 0) return "";

        string name = GatePrefix + side;
        GameObject gate = new GameObject(name);
        gate.transform.SetParent(collision, false);
        foreach (Transform t in walls.Distinct()) t.SetParent(gate.transform, true);
        count = walls.Count;
        return $"{collision.name}/{name}";
    }

    // 실측 폭을 루트 기준으로 옮겨 적는다. 칸 값은 도로 단계에서 쓰는 격자용 근삿값.
    static MapBlockEntrance MakeEntrance(MapBlockSide side, Span span, float alignX, string gate)
    {
        float center = span.Center - alignX;
        return new MapBlockEntrance
        {
            Side = side,
            OffsetCells = Mathf.RoundToInt(center / CellSize),
            WidthCells = Mathf.CeilToInt(span.Width / CellSize - 0.01f),
            MeasuredCenter = center,
            MeasuredWidth = span.Width,
            GatePath = gate,
        };
    }

    // ───────────────────────── 3. 정리 ─────────────────────────

    // 전체 조명은 LookRig가 맡는다(낮/밤 포함) → 스테이지 안 라이트 · 굽기용 라이트 묶음은 뺀다.
    static int RemoveLights(Transform stage)
    {
        int count = 0;
        foreach (Light light in stage.GetComponentsInChildren<Light>(true))
        {
            Object.DestroyImmediate(light);
            count++;
        }
        Transform bake = stage.Find("Bake_Lights");
        if (bake != null) Object.DestroyImmediate(bake.gameObject);
        return count;
    }

    // 원작 내보내기 때 메시마다 붙은 Animator 중 컨트롤러가 없는 것 = 아무 일도 안 하는 컴포넌트 → 뺀다.
    // 실제로 움직이는 것(컨트롤러가 있는 Animator, 레거시 Animation)은 남는다.
    static int RemoveEmptyAnimators(Transform stage)
    {
        int count = 0;
        foreach (Animator animator in stage.GetComponentsInChildren<Animator>(true))
        {
            if (animator.runtimeAnimatorController != null) continue;
            Object.DestroyImmediate(animator);
            count++;
        }
        return count;
    }

    // 원본 추출 때 못 뽑은 에셋은 가짜 GUID(0000000deadbeef15deadf00d0000000)로 남아 있다 → 불러오면 null.
    // 메시가 없는 렌더러 = 안 보이는 껍데기, 클립이 하나도 없는 Animation = 안 움직이는 껍데기 → 뺀다.
    // (BattleMap 전체: 메시 빠진 MeshFilter 3915 · 클립 빠진 Animation 315)
    static void RemoveBroken(Transform stage, Report report)
    {
        foreach (MeshFilter mf in stage.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);   // 렌더러가 MeshFilter를 요구하므로 렌더러부터
            Object.DestroyImmediate(mf);
            report.RemovedBrokenMeshes++;
        }
        foreach (SkinnedMeshRenderer smr in stage.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh != null) continue;
            Object.DestroyImmediate(smr);
            report.RemovedBrokenMeshes++;
        }
        foreach (Animation anim in stage.GetComponentsInChildren<Animation>(true))
        {
            if (AnimationUtility.GetAnimationClips(anim.gameObject).Any(c => c != null)) continue;
            Object.DestroyImmediate(anim);
            report.RemovedBrokenAnimations++;
        }
    }

    // Collision: 테마마다 다르다. Mainstreet는 BoxCollider가 있고, Gehenna · Millenium은 렌더러만 있다.
    // → 충돌체가 없는 메시에는 MeshCollider를 붙이고, Collision 쪽 렌더러는 지운다(원래 안 보이는 벽).
    // Terrain: 걸을 바닥이므로 충돌체만 붙이고 렌더러는 그대로 둔다.
    static int MakeColliders(Transform group, bool hideRenderers)
    {
        if (group == null) return 0;
        int added = 0;
        foreach (MeshFilter mf in group.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            added++;
        }
        if (hideRenderers)
        {
            foreach (MeshRenderer mr in group.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(mr);
        }
        return added;
    }

    // 자르기 상자 밖에 중심이 있는 렌더러를 지운다. 바닥 · 충돌은 지키고,
    // 자식 중에 상자 안 렌더러가 하나라도 있으면 그 오브젝트는 남긴다(안쪽 것까지 같이 지워지지 않게).
    static int CropOutside(Transform stage, Bounds crop, Transform terrain, Transform collision)
    {
        bool Protected(Transform t) =>
            (terrain != null && t.IsChildOf(terrain)) || (collision != null && t.IsChildOf(collision));

        bool Inside(Renderer r)
        {
            Vector3 c = r is ParticleSystemRenderer ? r.transform.position : WorldBounds(r).center;
            return c.x >= crop.min.x && c.x <= crop.max.x && c.z >= crop.min.z && c.z <= crop.max.z;
        }

        List<GameObject> doomed = stage.GetComponentsInChildren<Renderer>(true)
            .Where(r => !Protected(r.transform) && !Inside(r))
            .Select(r => r.gameObject)
            .Distinct()
            .Where(go => go.GetComponentsInChildren<Renderer>(true).All(r => !Inside(r)))
            .OrderByDescending(go => Depth(go.transform))   // 깊은 것부터 — 부모를 먼저 지우면 자식 참조가 죽는다
            .ToList();

        int removed = 0;
        foreach (GameObject go in doomed)
        {
            if (go == null) continue;
            Object.DestroyImmediate(go);
            removed++;
        }
        return removed;
    }

    static int Depth(Transform t)
    {
        int d = 0;
        for (; t.parent != null; t = t.parent) d++;
        return d;
    }

    // ───────────────────────── 5~6. 복사 + 주소(GUID) 교체 ─────────────────────────

    static readonly Regex GuidPattern = new Regex(@"guid: ([0-9a-f]{32})");
    static readonly HashSet<string> TextExtensions = new HashSet<string>
        { ".prefab", ".mat", ".asset", ".controller", ".overrideController", ".anim", ".mask", ".playable", ".physicMaterial" };

    static void CopyAndRemap(string prefabPath, string theme, Report report)
    {
        CopyLedger ledger = CopyLedger.Load(theme);
        Dictionary<string, string> guidMap = new Dictionary<string, string>();   // 원본 GUID → 복사본 GUID
        List<string> rewrite = new List<string> { prefabPath };

        foreach (string src in AssetDatabase.GetDependencies(prefabPath, true))
        {
            if (!src.StartsWith(MapPartBuilder.SourceRoot)) continue;   // 셰이더 · 패키지는 이미 추적 중

            string srcGuid = AssetDatabase.AssetPathToGUID(src);
            string dst = ledger.Find(srcGuid);
            if (dst == null)
            {
                string folder = MapPartBuilder.EnsureDir($"{MapPartBuilder.ThemeDir(theme)}/{FolderFor(src)}");
                dst = $"{folder}/{Path.GetFileName(src)}";
                if (File.Exists(dst))
                {
                    report.Reused++;   // 같은 이름이 이미 있다 = 부품 추출기 등이 먼저 복사한 것 → 그대로 쓴다
                }
                else
                {
                    AssetDatabase.CopyAsset(src, dst);
                    report.Copied++;
                    if (TextExtensions.Contains(Path.GetExtension(dst))) rewrite.Add(dst);   // 새 복사본도 안쪽 참조를 바꿔야 함
                }
                ledger.Add(srcGuid, dst);
            }
            else
            {
                report.Reused++;
            }
            guidMap[srcGuid] = AssetDatabase.AssetPathToGUID(dst);
        }
        ledger.Save(theme);

        // 파일 텍스트에서 "guid: 원본"을 "guid: 복사본"으로 통째로 바꾼다.
        // 메시 · 머티리얼 · 컨트롤러 · 클립 등 종류와 상관없이 한 번에 처리된다 (프로젝트가 Force Text 직렬화라 가능).
        foreach (string path in rewrite)
        {
            string text = File.ReadAllText(path);
            string replaced = GuidPattern.Replace(text, m =>
                guidMap.TryGetValue(m.Groups[1].Value, out string to) ? $"guid: {to}" : m.Value);
            if (replaced == text) continue;
            File.WriteAllText(path, replaced);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        // 검증: 이제 원본을 가리키는 의존이 하나도 없어야 한다.
        report.Leftover = AssetDatabase.GetDependencies(prefabPath, true)
            .Where(d => d.StartsWith(MapPartBuilder.SourceRoot)).ToList();
    }

    static string FolderFor(string path)
    {
        System.Type t = AssetDatabase.GetMainAssetTypeAtPath(path);
        if (t == typeof(Mesh)) return "Meshes";
        if (typeof(Material).IsAssignableFrom(t)) return "Materials";
        if (typeof(Texture).IsAssignableFrom(t)) return "Textures";
        if (typeof(Shader).IsAssignableFrom(t)) return "Shaders";
        if (t == typeof(AnimationClip) || typeof(RuntimeAnimatorController).IsAssignableFrom(t) || t == typeof(Avatar))
            return "Animations";
        return "Etc";
    }

    // 원본 GUID → 복사본 경로 기록. 블록 여러 개가 같은 아틀라스를 써도 한 번만 복사하게 한다.
    // Parts/<테마>/_CopyLedger.json 에 저장 (git에 들어가므로 다른 PC에서 다시 추출해도 같은 복사본을 쓴다).
    [System.Serializable]
    class CopyLedger
    {
        public List<string> Sources = new List<string>();
        public List<string> Targets = new List<string>();

        static string PathOf(string theme) => $"{MapPartBuilder.ThemeDir(theme)}/_CopyLedger.json";

        public static CopyLedger Load(string theme)
        {
            string path = PathOf(theme);
            return File.Exists(path) ? JsonUtility.FromJson<CopyLedger>(File.ReadAllText(path)) : new CopyLedger();
        }

        public void Save(string theme)
        {
            File.WriteAllText(PathOf(theme), JsonUtility.ToJson(this, true));
            AssetDatabase.ImportAsset(PathOf(theme));
        }

        // 기록이 있어도 복사본이 지워졌으면 없는 것으로 친다
        public string Find(string sourceGuid)
        {
            int i = Sources.IndexOf(sourceGuid);
            return i >= 0 && File.Exists(Targets[i]) ? Targets[i] : null;
        }

        public void Add(string sourceGuid, string target)
        {
            int i = Sources.IndexOf(sourceGuid);
            if (i >= 0) Targets[i] = target;
            else { Sources.Add(sourceGuid); Targets.Add(target); }
        }
    }
}
