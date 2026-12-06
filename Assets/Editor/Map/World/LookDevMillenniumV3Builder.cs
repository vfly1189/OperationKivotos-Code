using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 룩데브: 밀레니엄 v3 건물 키트 15종(bld_mil3.py → Trim/MillenniumV3/mil3_<nn>_<이름>.fbx)을 지금 열린 씬에 두 줄로 세운다 (12-06)
//  · v2 전시(LookDevMillenniumBuilder, MillenniumSet)와 같은 방식 — 건물 0.67배(월드 규칙), 정면(+Z)이 카메라 쪽
//  · 팔레트 = 건물마다 배치 시안(mil3_place) 기본값 고정: b 파랑 · t 청록 · d 짙은 파랑 · n 남색 (메시는 같고 재질만 다름)
//  · 7 사선 덩어리는 6 남색 탑과 같은 자리(같은 원점)에 겹쳐 놓아 맞물림, 14 모노레일 들보는 4칸 이어 붙이고 15 차량을 얹음
//  · 재질 = v2 밀레니엄 재질(M_Trim_Millennium_w)의 셰이더 값(유리 반사 · 해 세기) 복사 + v3 시트 albedo(팔레트별) · normal · mask(공유)
//  쉽게 말하면: v2 진열대 옆에 새 진열대를 하나 더 놓고, 새 시트로 만든 모형 15개를 올려 보는 것
public static class LookDevMillenniumV3Builder
{
    const string Dir = "Assets/Map/World/Trim/MillenniumV3";
    const string BaseMaterial = "Assets/Map/World/Trim/Millennium/M_Trim_Millennium_w.mat";
    const string RootName = "MillenniumV3Set";
    const float ModelScale = 1f / 1.5f;
    const float Gap = 10f;         // 전시 칸 사이(유닛)
    const float RowGap = 55f;      // 앞줄 앞면 → 뒷줄 앞면
    const float RailStep = 16f * ModelScale;
    const int RailCount = 4;
    const int TextureSize = 4096;
    static readonly Vector3 RootPosition = new Vector3(400f, 0f, -1400f);   // v2 조각(z -900 ~ -1100) 남쪽
    static readonly string[] Palettes = { "b", "t", "d", "n" };

    // 전시 칸: (건물 번호들, 팔레트) — 한 칸에 여럿이면 같은 원점에 겹쳐 놓음(6 + 7)
    static readonly (int[] Types, string[] Palette)[] FrontRow =
    {
        (new[] { 1 }, new[] { "b" }), (new[] { 2 }, new[] { "t" }), (new[] { 3 }, new[] { "b" }),
        (new[] { 4 }, new[] { "t" }), (new[] { 5 }, new[] { "d" }), (new[] { 6, 7 }, new[] { "n", "b" }),
    };
    static readonly (int[] Types, string[] Palette)[] BackRow =
    {
        (new[] { 8 }, new[] { "b" }), (new[] { 9 }, new[] { "b" }), (new[] { 10 }, new[] { "b" }),
        (new[] { 11 }, new[] { "b" }), (new[] { 12 }, new[] { "b" }), (new[] { 13 }, new[] { "b" }),
    };

    [MenuItem("Kivotos/Map/LookDev/밀레니엄 v3 키트 줄 세우기")]
    static void BuildMenu()
    {
        GameLog.Log(Build());
    }

    // CLI: LookDevMillenniumV3Builder.Build()
    public static string Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject old = GameObject.Find(RootName);
        if(old != null)
        {
            Object.DestroyImmediate(old);
        }

        PrepareImports();
        Dictionary<int, GameObject> assets = LoadAssets();
        Dictionary<string, Material> trims = new Dictionary<string, Material>();
        foreach(string palette in Palettes)
        {
            trims[palette] = TrimMaterial(palette);
        }

        Transform root = new GameObject(RootName).transform;
        root.position = RootPosition;

        int placed = 0;
        float width = 0f;
        float z = 0f;
        foreach(var row in new[] { FrontRow, BackRow })
        {
            float x = 0f;
            foreach(var slot in row)
            {
                // 칸 안 건물들의 합친 범위(같은 원점) → 칸 폭
                Bounds bounds = BoundsOf(assets[slot.Types[0]]);
                for(int i = 1; i < slot.Types.Length; i++)
                {
                    bounds.Encapsulate(BoundsOf(assets[slot.Types[i]]));
                }

                Vector3 position = new Vector3(x - bounds.min.x, 0f, z - bounds.max.z);
                for(int i = 0; i < slot.Types.Length; i++)
                {
                    Place(assets[slot.Types[i]], root, position, trims[slot.Palette[i]], slot.Palette[i]);
                    placed++;
                }

                x += bounds.size.x + Gap;
            }

            width = Mathf.Max(width, x);
            z -= RowGap;
        }

        placed += BuildMonorail(assets, root, trims["b"], -RowGap + 15f, width);   // 앞줄 뒤(깊이 최대 24) ~ 뒷줄 앞(−55) 사이 통로
        LookDevMillenniumBuilder.BuildGround(root, -20f, width + 20f, z - 20f, 40f);
        root.Find("Ground").GetComponent<MeshRenderer>().sharedMaterial = LookDevMillenniumV3Scene.LawnMaterial();   // 컨셉 v3 처럼 연두 잔디 바탕
        int characters = LookDevMillenniumBuilder.BuildCharacters(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[밀레니엄 v3 줄 세우기] 놓은 메시 {placed} · 종류 {assets.Count} · 줄 폭 {width:F0} · 캐릭터 {characters} · 위치 {RootPosition}";
    }

    // 모노레일: 두 줄 사이 통로 위로 들보 RailCount 칸을 x 방향으로 이어 붙이고, 가운데 칸 위에 차량 한 량
    static int BuildMonorail(Dictionary<int, GameObject> assets, Transform root, Material trim, float z, float width)
    {
        float x0 = width * 0.5f - RailStep * (RailCount - 1) * 0.5f;
        for(int i = 0; i < RailCount; i++)
        {
            Place(assets[14], root, new Vector3(x0 + i * RailStep, 0f, z), trim, "b");
        }

        Place(assets[15], root, new Vector3(width * 0.5f, 0f, z), trim, "b");
        return RailCount + 1;
    }

    static void Place(GameObject asset, Transform root, Vector3 localPosition, Material trim, string palette)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);   // 에디터 도구의 씬 배치 — 런타임 풀 규칙 대상 아님
        LookDevCropBuilder.ApplyTrim(go, trim);
        go.name = $"{asset.name}_{palette}";
        go.transform.localScale *= ModelScale;
        go.transform.localPosition = localPosition;
    }

    // 0.67배로 원점에 둘 때의 범위(렌더러 합)
    static Bounds BoundsOf(GameObject asset)
    {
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
        return bounds;
    }

    static Dictionary<int, GameObject> LoadAssets()
    {
        Dictionary<int, GameObject> assets = new Dictionary<int, GameObject>();
        foreach(string guid in AssetDatabase.FindAssets("mil3_ t:Model", new[] { Dir }))
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            assets[int.Parse(asset.name.Split('_')[1])] = asset;   // mil3_<nn>_<이름>
        }

        if(assets.Count < 15)
        {
            throw new FileNotFoundException($"{Dir} 에 mil3_ FBX 가 {assets.Count}개 — bld_mil3.py 로 뽑은 15개를 복사");
        }

        return assets;
    }

    // FBX = 재질 · 카메라 · 빛 · 애니메이션 없이. 텍스처 = 4096(시트 해상도 그대로), normal = NormalMap, mask = 값(sRGB 끔)
    static void PrepareImports()
    {
        foreach(string guid in AssetDatabase.FindAssets("mil3_ t:Model", new[] { Dir }))
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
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

        foreach(string guid in AssetDatabase.FindAssets("trim_millennium_v3 t:Texture2D", new[] { Dir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter texture = (TextureImporter)AssetImporter.GetAtPath(path);
            bool isNormal = path.EndsWith("_normal.png");
            bool isMask = path.EndsWith("_mask.png");
            TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = !isNormal && !isMask;
            if(texture.textureType == type && texture.sRGBTexture == srgb && texture.maxTextureSize == TextureSize)
            {
                continue;
            }

            texture.textureType = type;
            texture.sRGBTexture = srgb;
            texture.maxTextureSize = TextureSize;
            texture.SaveAndReimport();
        }
    }

    // 팔레트 재질: 처음 한 번만 만든다(있으면 그대로 → 에디터에서 바꾼 값 유지)
    static Material TrimMaterial(string palette)
    {
        string path = $"{Dir}/M_Trim_Millennium_v3_{palette}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(material != null)
        {
            return material;
        }

        string albedoPath = palette == Palettes[0] ? $"{Dir}/trim_millennium_v3_albedo.png" : $"{Dir}/trim_millennium_v3_{palette}_albedo.png";
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_v3_normal.png");
        Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_v3_mask.png");
        if(albedo == null || normal == null || mask == null)
        {
            throw new FileNotFoundException($"{Dir} 텍스처 없음 — trim_sheet.py -- millennium_v3:{palette} 로 구운 albedo · normal · mask 복사");
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(BaseMaterial));   // 유리 반사 · 해 세기 값을 v2 재질에서 그대로
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_BumpMap", normal);
        material.SetTexture("_MaskMap", mask);
        material.SetFloat("_UseGlassMask", 1f);
        material.EnableKeyword("_GLASSMASK");
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
