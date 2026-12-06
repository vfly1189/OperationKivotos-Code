using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 부품 추출의 "손" — 에셋 복사 · 프리팹 만들기 · 정면 돌리기.
// 창(MapPartExtractorWindow)과 인스펙터(MapPartDefEditor)가 같이 쓰므로 따로 뺐다.
//
// 에디터 전용 도구라 GameObject 생성 · DestroyImmediate를 직접 쓴다.
// (오브젝트 풀 규칙은 게임 실행 중 오브젝트 대상이다. 여기서 만든 건 프리팹 에셋이 되고 곧바로 지워진다.)
public static class MapPartBuilder
{
    public const string SourceRoot = "Assets/Map/BattleMap/";   // gitignore된 추출 원본
    public const string PartsRoot = "Assets/Map/Field/Parts";    // git에 들어가는 복사본
    public const string MeshChildName = "Mesh";

    public static string ThemeDir(string theme) => $"{PartsRoot}/{theme}";

    // 테마 카탈로그 = Parts/<테마>/<테마>_Catalog.asset. 부품 추출 · 블록 추출이 같이 쓴다.
    public static MapPartCatalog LoadCatalog(string theme, bool create)
    {
        string path = $"{ThemeDir(theme)}/{theme}_Catalog.asset";
        MapPartCatalog catalog = AssetDatabase.LoadAssetAtPath<MapPartCatalog>(path);
        if (catalog != null || !create) return catalog;

        EnsureDir(ThemeDir(theme));
        catalog = ScriptableObject.CreateInstance<MapPartCatalog>();
        catalog.EditorSetTheme(theme);
        AssetDatabase.CreateAsset(catalog, path);
        return catalog;
    }

    // ───────────────────────── 에셋 복사 ─────────────────────────
    // 원칙: 원본(BattleMap)을 가리키는 참조는 하나도 남기지 않는다 → 다른 PC에서 클론해도 부품이 안 깨진다.

    public static Mesh CopyMesh(Mesh src, string theme)
    {
        string srcPath = AssetDatabase.GetAssetPath(src);
        if (!srcPath.StartsWith(SourceRoot)) return src;   // 이미 추적 폴더에 있는 메시

        string dst = $"{EnsureDir(ThemeDir(theme) + "/Meshes")}/{Safe(src.name)}.asset";
        if (!File.Exists(dst))
        {
            if (AssetDatabase.IsMainAsset(src))
            {
                AssetDatabase.CopyAsset(srcPath, dst);              // .asset 메시 = 파일째 복사
            }
            else
            {
                Mesh clone = Object.Instantiate(src);              // FBX 안의 서브 에셋 = 메시만 떼서 새 에셋
                clone.name = src.name;
                AssetDatabase.CreateAsset(clone, dst);
            }
        }
        return AssetDatabase.LoadAssetAtPath<Mesh>(dst);
    }

    public static Material CopyMaterial(Material src, string theme)
    {
        string srcPath = AssetDatabase.GetAssetPath(src);
        if (!srcPath.StartsWith(SourceRoot)) return src;   // 프로젝트 공용 머티리얼은 그대로 쓴다

        string dst = $"{EnsureDir(ThemeDir(theme) + "/Materials")}/{Safe(src.name)}.mat";
        bool fresh = !File.Exists(dst);
        if (fresh) AssetDatabase.CopyAsset(srcPath, dst);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(dst);
        if (!fresh) return mat;   // 전에 복사하면서 텍스처도 이미 바꿔 끼웠다

        // 복사한 머티리얼은 아직 원본 텍스처를 가리킨다 → 텍스처도 복사해서 바꿔 끼운다.
        // 셰이더(MapSoft)는 Assets/Shaders에 있어 git에 들어 있으므로 그대로 둔다.
        foreach (string prop in mat.GetTexturePropertyNames())
        {
            Texture tex = mat.GetTexture(prop);
            if (tex == null) continue;
            mat.SetTexture(prop, CopyTexture(tex, theme));
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture CopyTexture(Texture src, string theme)
    {
        string srcPath = AssetDatabase.GetAssetPath(src);
        if (!srcPath.StartsWith(SourceRoot)) return src;

        // 확장자(.png · .tga)를 유지해야 임포트 설정(압축 · sRGB)이 그대로 따라온다.
        string dst = $"{EnsureDir(ThemeDir(theme) + "/Textures")}/{Path.GetFileName(srcPath)}";
        if (!File.Exists(dst)) AssetDatabase.CopyAsset(srcPath, dst);
        return AssetDatabase.LoadAssetAtPath<Texture>(dst);
    }

    // ───────────────────────── 프리팹 만들기 ─────────────────────────

    // meshRotation = 원작에서 그 부품이 놓였던 회전(대표 인스턴스), frontWorld = 그때 정면이 가리킨 월드 방향.
    // 정면이 +Z로 오도록 수평으로만 돌리고, 바닥 가운데를 루트에 맞춘 뒤 프리팹으로 저장한다.
    public static GameObject BuildPrefab(string theme, string partName, Mesh mesh, Material[] materials,
                                         Quaternion meshRotation, Vector3 meshScale, Vector3 frontWorld,
                                         bool addCollider)
    {
        // 열려 있는 씬을 더럽히지 않게 보이지 않는 미리보기 씬에서 조립한다.
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject root = new GameObject(partName);
            SceneManager.MoveGameObjectToScene(root, scene);

            GameObject child = new GameObject(MeshChildName);
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterials = materials;

            // 정면을 +Z로: 정면 방향의 수평 성분이 +Z에서 몇 도 틀어졌는지 재서 그만큼 반대로 돈다.
            Vector3 flat = new Vector3(frontWorld.x, 0f, frontWorld.z);
            Quaternion yawFix = flat.sqrMagnitude > 1e-4f
                ? Quaternion.Euler(0f, -Vector3.SignedAngle(Vector3.forward, flat, Vector3.up), 0f)
                : Quaternion.identity;   // 정면이 위/아래를 가리키는 이상한 경우 = 돌리지 않음(인스펙터에서 손으로)

            child.transform.localRotation = yawFix * meshRotation;
            child.transform.localScale = meshScale;

            if (addCollider)
            {
                // 메시 크기 그대로의 상자. NavMesh가 건물을 "못 지나가는 곳"으로 굽게 된다.
                BoxCollider box = child.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
            }

            Recenter(root.transform);

            string dst = $"{EnsureDir(ThemeDir(theme) + "/Prefabs")}/{partName}.prefab";
            return PrefabUtility.SaveAsPrefabAsset(root, dst);   // 같은 경로가 있으면 GUID를 유지한 채 덮어쓴다
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);   // 조립용 오브젝트까지 같이 사라진다
        }
    }

    // 메시 자식을 옮겨서 "바닥 가운데 = 루트 원점"으로 맞춘다.
    public static void Recenter(Transform root)
    {
        Transform child = root.Find(MeshChildName);
        Bounds b = LocalBounds(child);
        child.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
    }

    // 루트 기준 상자 크기. 렌더러 없이 메시 bounds의 꼭짓점 8개를 직접 옮겨서 구한다
    // (프리팹 내용물 · 미리보기 씬처럼 렌더러 bounds가 갱신되지 않는 곳에서도 맞게).
    public static Bounds LocalBounds(Transform meshChild)
    {
        Mesh mesh = meshChild.GetComponent<MeshFilter>().sharedMesh;
        Matrix4x4 m = Matrix4x4.TRS(meshChild.localPosition, meshChild.localRotation, meshChild.localScale);
        Bounds mb = mesh.bounds;

        Bounds result = new Bounds(m.MultiplyPoint3x4(mb.min), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? mb.min.x : mb.max.x,
                (i & 2) == 0 ? mb.min.y : mb.max.y,
                (i & 4) == 0 ? mb.min.z : mb.max.z);
            result.Encapsulate(m.MultiplyPoint3x4(corner));
        }
        return result;
    }

    // ───────────────────────── 정면 고치기 (인스펙터 버튼) ─────────────────────────

    // 부품을 루트 원점 기준으로 degrees만큼 돌려서 다시 저장 → 정면(+Z)에 오는 면이 바뀐다.
    public static void RotateFront(MapPartDef def, float degrees)
    {
        string path = AssetDatabase.GetAssetPath(def.Prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform child = root.transform.Find(MeshChildName);
            Quaternion rot = Quaternion.Euler(0f, degrees, 0f);
            child.localRotation = rot * child.localRotation;
            child.localPosition = rot * child.localPosition;
            Recenter(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, path);

            UpdateSize(def, child);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    public static void UpdateSize(MapPartDef def, Transform meshChild)
    {
        Bounds b = LocalBounds(meshChild);
        def.EditorSetSize(new Vector2(b.size.x, b.size.z), b.size.y);
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssetIfDirty(def);
    }

    // ───────────────────────── 기타 ─────────────────────────

    // 폴더가 없으면 한 단계씩 만든다 (AssetDatabase.CreateFolder는 한 번에 한 단계만 된다).
    public static string EnsureDir(string dir)
    {
        if (AssetDatabase.IsValidFolder(dir)) return dir;
        string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
        EnsureDir(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
        return dir;
    }

    static readonly HashSet<char> Bad = new HashSet<char>(Path.GetInvalidFileNameChars());

    public static string Safe(string name)
    {
        char[] chars = name.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Bad.Contains(chars[i])) chars[i] = '_';
        }
        return new string(chars);
    }
}
