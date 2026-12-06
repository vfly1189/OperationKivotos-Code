using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// 실험: 배경을 사실적으로(PBR) 가면 블루아카 톤에 가까운가 (12-06 유저: "블루아카는 배경은 현실적 · 캐릭터만 카툰인데 지금 배경까지 카툰이라 짜쳐 보임")
//  · 같은 v3 전시(MillenniumV3Set) · 같은 조명(Look_Millennium_Vivid) · 같은 구도에서 재질만 MapSoft ↔ URP Lit 로 바꿔 찍는다
//  · Lit 재질 = 텍스처는 v3 시트 그대로(albedo · normal) + 매끈함 맵(마스크 R = 유리 0.93, 나머지 0.29 ~ 0.45) + 발광 맵(albedo × 마스크 G)
//  · 반사 프로브 하나(상자 투영)를 전시 위에 구워 유리에 실제 하늘 · 옆 건물이 비치게 — MapSoft 는 프로브를 안 쓰므로 비교에 영향 없음
//  · 그림자 거리: 게임 설정(50)으로는 이 구도에서 그림자가 안 보여서, 찍는 동안만 300 으로 올렸다가 되돌린다(두 재질 모두 같은 조건)
//  쉽게 말하면: 같은 모형 · 같은 조명에 '그림 물감'(MapSoft)과 '실제 재료'(PBR)를 번갈아 칠해 사진을 찍어 비교하는 것
public static class LookDevMillenniumPbrTest
{
    const string Dir = "Assets/Map/World/Trim/MillenniumV3";
    const string ProbeDir = "Assets/Scenes/LookDev/LookDev_Millennium";
    const string ProbeName = "ReflectionProbe_MillenniumV3";
    static readonly string[] Palettes = { "b", "t", "d", "n" };
    static readonly Vector3 ProbeCenter = new Vector3(489f, 30f, -1440f);
    static readonly Vector3 ProbeSize = new Vector3(260f, 120f, 200f);

    // CLI: LookDevMillenniumPbrTest.Run() — 반사 프로브 굽기 → MapSoft 로 찍기 → Lit 로 찍기 → MapSoft 로 되돌림
    public static string Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject set = GameObject.Find("MillenniumV3Set");
        if(set == null)
        {
            throw new System.InvalidOperationException("MillenniumV3Set 없음 — LookDevMillenniumV3Scene.Setup(\"Vivid\") 먼저");
        }

        PrepareTextures();
        Dictionary<Material, Material> toLit = new Dictionary<Material, Material>();
        foreach(string palette in Palettes)
        {
            Material soft = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/M_Trim_Millennium_v3_{palette}.mat");
            toLit[soft] = LitMaterial(palette, soft);
        }

        UniversalRenderPipelineAsset pipeline = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        float shadowDistance = pipeline.shadowDistance;
        string result;
        try
        {
            pipeline.shadowDistance = 300f;
            BakeProbe();
            string soft = LookDevMillenniumV3Scene.Capture("pbrtest_mapsoft");
            Swap(set, toLit);
            LookDevMillenniumV3Scene.Capture("pbrtest_lit");   // 첫 장은 Lit 셰이더 변형이 덜 준비돼 건물이 빠짐 → 한 번 버리고 다시
            string lit = LookDevMillenniumV3Scene.Capture("pbrtest_lit");
            SetMetalSmooth(toLit.Values, "metalsmooth_coated");   // 코팅 유리: 유리 금속도 0.75 → 반사 프로브가 유리색으로 물들어 비침
            string coated = LookDevMillenniumV3Scene.Capture("pbrtest_coated");
            result = $"{soft} · {lit} · {coated}";
        }
        finally
        {
            SetMetalSmooth(toLit.Values, "metalsmooth");
            Dictionary<Material, Material> back = new Dictionary<Material, Material>();
            foreach(var pair in toLit)
            {
                back[pair.Value] = pair.Key;
            }

            Swap(set, back);
            pipeline.shadowDistance = shadowDistance;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[PBR 실험] {result} · 그림자 거리 되돌림 {pipeline.shadowDistance} · 전시는 MapSoft 로 되돌림";
    }

    static void SetMetalSmooth(IEnumerable<Material> materials, string name)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_v3_{name}.png");
        foreach(Material material in materials)
        {
            material.SetTexture("_MetallicGlossMap", texture);
        }
    }

    static void Swap(GameObject set, Dictionary<Material, Material> map)
    {
        foreach(Renderer renderer in set.GetComponentsInChildren<Renderer>())
        {
            if(renderer.sharedMaterial != null && map.TryGetValue(renderer.sharedMaterial, out Material next))
            {
                renderer.sharedMaterial = next;
            }
        }
    }

    // 매끈함 · 발광 텍스처: 값이라 sRGB 끔(매끈함), 4096
    static void PrepareTextures()
    {
        foreach(string name in new[] { "metalsmooth", "metalsmooth_coated", "emission" })
        {
            string path = $"{Dir}/trim_millennium_v3_{name}.png";
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if(importer == null)
            {
                throw new FileNotFoundException($"{path} 없음 — 마스크 · albedo 로 만든 PBR 용 텍스처 복사");
            }

            bool srgb = name == "emission";
            if(importer.sRGBTexture == srgb && importer.maxTextureSize == 4096 && importer.alphaSource == TextureImporterAlphaSource.FromInput)
            {
                continue;
            }

            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 4096;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.SaveAndReimport();
        }
    }

    // URP Lit 재질(팔레트별): albedo 는 MapSoft 재질에서 그대로 가져옴
    static Material LitMaterial(string palette, Material soft)
    {
        string path = $"{Dir}/M_Lit_Millennium_v3_{palette}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool created = material == null;
        if(created)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        }

        material.SetTexture("_BaseMap", soft.GetTexture("_BaseMap"));
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BumpMap", soft.GetTexture("_BumpMap"));
        material.SetFloat("_BumpScale", 1f);
        material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_v3_metalsmooth.png"));
        material.SetFloat("_Smoothness", 1f);
        material.SetFloat("_SmoothnessTextureChannel", 0f);   // 매끈함 = 금속 맵 알파
        material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/trim_millennium_v3_emission.png"));
        material.SetColor("_EmissionColor", Color.white * 1.5f);
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if(created)
        {
            AssetDatabase.CreateAsset(material, path);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    // 반사 프로브: 전시를 덮는 상자 하나, 상자 투영. 지금 씬(MapSoft 재질)을 그대로 구움
    static void BakeProbe()
    {
        GameObject go = GameObject.Find(ProbeName);
        if(go == null)
        {
            go = new GameObject(ProbeName, typeof(ReflectionProbe));   // 에디터 도구의 씬 구성
        }

        go.transform.position = ProbeCenter;
        ReflectionProbe probe = go.GetComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
        probe.size = ProbeSize;
        probe.boxProjection = true;
        probe.resolution = 512;
        probe.importance = 1;
        Directory.CreateDirectory(ProbeDir);
        string path = $"{ProbeDir}/{ProbeName}.exr";
        Lightmapping.BakeReflectionProbe(probe, path);
        AssetDatabase.ImportAsset(path);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }
}
