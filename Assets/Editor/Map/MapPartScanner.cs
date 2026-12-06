using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// 부품 스캔 · 추출 로직 — 부품 추출기 창(MapPartExtractorWindow)과 CLI가 같이 쓴다.
//
//  Scan    = 스테이지 프리팹을 펼쳐 "메시 + 머티리얼 한 조합 = 부품 후보 하나"로 묶는다 (읽기만, 에셋 변화 없음)
//  Extract = 고른 후보를 Assets/Map/Field/Parts/<테마>/ 로 복사해 프리팹 + MapPartDef + 카탈로그를 만든다
//
// 정면 추정: 원작은 고정 카메라라 건물이 늘 카메라를 향해 놓여 있다. 인스턴스마다 "카메라를 향한 방향"이
// 메시의 어느 축이었는지 한 표씩 던지고, 다수결로 정면 축을 고른다.
public static class MapPartScanner
{
    // 원작 고정 카메라가 어느 쪽을 보고 있었나. 이걸로 "카메라를 향한 면 = 정면"을 추정한다.
    public enum CameraLook { Auto, PlusZ, MinusZ, PlusX, MinusX }

    // 스캔 결과 한 줄 = 부품 후보 하나
    public class Entry
    {
        public string Key;
        public string Name;
        public MapPartCategory Category;
        public Mesh Mesh;
        public Material[] Materials;
        public int Count;                       // 원작에서 쓰인 횟수
        public int[] Votes = new int[6];        // 메시 로컬 축(±X ±Y ±Z)마다 "카메라를 향했던" 횟수
        public Quaternion[] RotBySide = new Quaternion[6];   // 축마다 처음 본 인스턴스의 회전 · 크기
        public Vector3[] ScaleBySide = new Vector3[6];
        public Vector3[] FrontBySide = new Vector3[6];
        public bool Selected;
        public MapPartDef Existing;

        public int FrontSide => System.Array.IndexOf(Votes, Votes.Max());   // 다수결
        public bool FrontSure => Votes.Max() * 2 > Count;                    // 과반이면 믿을 만함
    }

    static readonly Vector3[] Sides =
        { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

    // 스캔에서 뺄 원본 오브젝트 (충돌 큐브 · 라이트 · 작업용)
    static readonly HashSet<string> SkipRoots = new HashSet<string> { "Collision", "Lights", "Bake_Lights", "Temp" };

    // ───────────────────────── 스캔 (읽기만) ─────────────────────────

    // report에는 스테이지마다 한 줄(렌더러 수 · 카메라 방향)을 채운다.
    public static List<Entry> Scan(IEnumerable<GameObject> stages, string theme, CameraLook look, List<string> report)
    {
        MapPartCatalog catalog = MapPartBuilder.LoadCatalog(theme, false);
        Dictionary<string, Entry> byKey = new Dictionary<string, Entry>();

        foreach (GameObject stage in stages.Where(s => s != null))
        {
            // 프리팹을 보이지 않는 곳에 펼쳐서 월드 회전 · 위치를 그대로 읽는다.
            string path = AssetDatabase.GetAssetPath(stage);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                List<MeshRenderer> renderers = root.GetComponentsInChildren<MeshRenderer>(false)
                    .Where(r => r.enabled && !UnderSkipRoot(r.transform, root.transform))
                    .ToList();

                Vector3 cameraForward = ResolveCameraForward(look, renderers);
                Vector3 frontWorld = -cameraForward;   // 카메라를 마주 보는 방향 = 정면
                report?.Add($"{stage.name}: 렌더러 {renderers.Count}개 · 카메라가 보는 쪽 {AxisName(cameraForward)}");

                foreach (MeshRenderer r in renderers) Collect(r, frontWorld, catalog, byKey);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // 자주 쓰인 부품이 위로 — 원작 아티스트가 많이 쓴 것 = 무난하게 어울리는 부품
        List<Entry> entries = byKey.Values.OrderBy(e => e.Category).ThenByDescending(e => e.Count).ToList();
        MakeNamesUnique(entries, theme);
        return entries;
    }

    static void Collect(MeshRenderer r, Vector3 frontWorld, MapPartCatalog catalog, Dictionary<string, Entry> byKey)
    {
        MeshFilter mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        Material[] mats = r.sharedMaterials;
        string key = MakeKey(mf.sharedMesh, mats);
        if (!byKey.TryGetValue(key, out Entry e))
        {
            string name = CleanName(r.gameObject.name);
            e = new Entry
            {
                Key = key,
                Name = name,
                Category = GuessCategory(name),
                Mesh = mf.sharedMesh,
                Materials = mats,
                Existing = catalog != null ? catalog.FindBySourceKey(key) : null,
            };
            e.Selected = e.Existing == null && e.Category == MapPartCategory.Building;   // 기본 체크 = 새 건물만
            byKey.Add(key, e);
        }
        e.Count++;

        // 이 인스턴스에서 "카메라를 향한 방향"이 메시의 어느 축이었나 → 그 축에 한 표.
        Transform t = r.transform;
        Vector3 localFront = Quaternion.Inverse(t.rotation) * frontWorld;
        int side = NearestSide(localFront);
        if (e.Votes[side] == 0)
        {
            e.RotBySide[side] = t.rotation;
            e.ScaleBySide[side] = t.lossyScale;
            e.FrontBySide[side] = t.rotation * Sides[side];
        }
        e.Votes[side]++;
    }

    static Vector3 ResolveCameraForward(CameraLook look, List<MeshRenderer> renderers)
    {
        switch (look)
        {
            case CameraLook.PlusZ: return Vector3.forward;
            case CameraLook.MinusZ: return Vector3.back;
            case CameraLook.PlusX: return Vector3.right;
            case CameraLook.MinusX: return Vector3.left;
        }

        // Auto: 원작 스테이지는 건물이 카메라 반대편(화면 안쪽)에 몰려 있다고 가정.
        // 전체 중심 → 건물 중심 방향을 가장 가까운 수평 축으로 맞춘다.
        List<Vector3> buildings = renderers
            .Where(r => GuessCategory(CleanName(r.gameObject.name)) == MapPartCategory.Building)
            .Select(r => r.bounds.center).ToList();
        if (buildings.Count == 0 || renderers.Count == 0) return Vector3.forward;

        Vector3 all = Average(renderers.Select(r => r.bounds.center));
        Vector3 dir = Average(buildings) - all;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) return Vector3.forward;
        return Mathf.Abs(dir.x) > Mathf.Abs(dir.z)
            ? (dir.x > 0 ? Vector3.right : Vector3.left)
            : (dir.z > 0 ? Vector3.forward : Vector3.back);
    }

    // ───────────────────────── 추출 (Parts 폴더에 쓰기) ─────────────────────────

    public static MapPartCatalog Extract(IList<Entry> picked, string theme)
    {
        MapPartCatalog catalog = MapPartBuilder.LoadCatalog(theme, true);
        string defDir = MapPartBuilder.EnsureDir(MapPartBuilder.ThemeDir(theme) + "/Defs");

        try
        {
            for (int i = 0; i < picked.Count; i++)
            {
                Entry e = picked[i];
                EditorUtility.DisplayProgressBar("부품 추출", e.Name, (float)i / picked.Count);

                // 1. 메시 · 머티리얼(+텍스처)을 추적 폴더로 복사
                Mesh mesh = MapPartBuilder.CopyMesh(e.Mesh, theme);
                Material[] mats = e.Materials.Select(m => m != null ? MapPartBuilder.CopyMaterial(m, theme) : null).ToArray();

                // 2. 다수결로 고른 정면 축의 대표 인스턴스 회전으로 프리팹 조립
                int side = e.FrontSide;
                GameObject prefab = MapPartBuilder.BuildPrefab(theme, e.Name, mesh, mats,
                    e.RotBySide[side], e.ScaleBySide[side], e.FrontBySide[side],
                    addCollider: e.Category == MapPartCategory.Building);

                // 3. MapPartDef 만들기(또는 갱신) + 카탈로그 등록
                MapPartDef def = e.Existing;
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<MapPartDef>();
                    AssetDatabase.CreateAsset(def, $"{defDir}/{e.Name}.asset");
                }
                def.EditorSetSource(prefab, theme, e.Category, e.Name, e.Key, e.Count);
                GameObject contents = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prefab));
                MapPartBuilder.UpdateSize(def, contents.transform.Find(MapPartBuilder.MeshChildName));
                PrefabUtility.UnloadPrefabContents(contents);

                catalog.EditorAdd(def);
                e.Existing = def;
                e.Selected = false;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
        return catalog;
    }

    // ───────────────────────── 작은 도우미 ─────────────────────────

    // 부품 식별값 = 메시 GUID+로컬 ID + 머티리얼 GUID들. 같은 메시라도 머티리얼이 다르면 다른 부품.
    static string MakeKey(Mesh mesh, Material[] mats)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id);
        IEnumerable<string> matIds = mats.Select(m => m != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m)) : "-");
        return $"{guid}:{id}|{string.Join(",", matIds)}";
    }

    // "sb_city_01_building_02 (3)" → "sb_city_01_building_02"
    static string CleanName(string name) => Regex.Replace(name, @"\s*\(\d+\)$", "");

    public static MapPartCategory GuessCategory(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("building_prop")) return MapPartCategory.BuildingProp;
        if (n.Contains("building")) return MapPartCategory.Building;
        if (n.Contains("tree")) return MapPartCategory.Tree;
        if (n.Contains("prop")) return MapPartCategory.Prop;
        if (n.Contains("ground") || n.Contains("road") || n.Contains("floor")) return MapPartCategory.Ground;
        return MapPartCategory.Etc;
    }

    // 같은 이름인데 머티리얼만 다른 부품 → 뒤에 _m2, _m3 를 붙여 파일 이름이 겹치지 않게.
    static void MakeNamesUnique(List<Entry> entries, string theme)
    {
        foreach (IGrouping<string, Entry> g in entries.GroupBy(e => e.Name).Where(g => g.Count() > 1))
        {
            int n = 1;
            foreach (Entry e in g.Skip(1)) e.Name = $"{e.Name}_m{++n}";
        }
        foreach (Entry e in entries) e.Name = MapPartBuilder.Safe(e.Name);

        // 디스크와도 겹치지 않게: 이미 등록된 부품은 원래 파일 이름을 그대로 쓰고(덮어쓰기),
        // 새 부품이 다른 부품의 파일 이름과 겹치면 _b, _c … 를 붙인다.
        string prefabDir = MapPartBuilder.ThemeDir(theme) + "/Prefabs";
        foreach (Entry e in entries.Where(e => e.Existing != null && e.Existing.Prefab != null))
        {
            e.Name = e.Existing.Prefab.name;
        }
        foreach (Entry e in entries.Where(e => e.Existing == null))
        {
            string baseName = e.Name;
            for (char c = 'b'; System.IO.File.Exists($"{prefabDir}/{e.Name}.prefab") && c <= 'z'; c++)
            {
                e.Name = $"{baseName}_{c}";
            }
        }
    }

    static bool UnderSkipRoot(Transform t, Transform root)
    {
        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            if (SkipRoots.Contains(p.name)) return true;
        }
        return false;
    }

    static int NearestSide(Vector3 v)
    {
        int best = 0;
        for (int i = 1; i < Sides.Length; i++)
        {
            if (Vector3.Dot(v, Sides[i]) > Vector3.Dot(v, Sides[best])) best = i;
        }
        return best;
    }

    static Vector3 Average(IEnumerable<Vector3> points)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (Vector3 p in points) { sum += p; n++; }
        return n > 0 ? sum / n : Vector3.zero;
    }

    static string AxisName(Vector3 v)
    {
        if (v == Vector3.forward) return "+Z";
        if (v == Vector3.back) return "-Z";
        if (v == Vector3.right) return "+X";
        return "-X";
    }
}
