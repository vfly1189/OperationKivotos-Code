using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 사실풍 재질 만들기 도우미 (12-06) — 사진 재질 · 단색 · 발광 · 유리를 Kivotos/Map · Kivotos/MapGlass 로
//  · 사진 재질 = Poly Haven 2K(색 · 노멀 · 마스크) + 색 보정(목표 sRGB → LookDevRealismTest.CalibrationTint)
//  · 단색 = 텍스처 없이 색 + 디테일 노멀(잔결)만 → 페인트 · 금속 · 천
//  · 유리 = Kivotos/MapGlass 기본값에 재질마다 다른 값만 덮어씀
//  쉽게 말하면: 재료 견본표에서 이름 하나 부르면 그 재료 재질 파일을 만들어(또는 고쳐) 돌려줌
internal static class LookDevRealMaterials
{
    const string MatDir = "Assets/Map/World/Realistic/Materials";
    const string TexDir = "Assets/Map/World/Realistic/PolyHaven";
    const string DetailNormalPath = "Assets/Map/World/Realistic/Detail/detail_grain_normal.png";

    static readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();

    internal static int Count => _cache.Count;

    internal static void Clear()
    {
        _cache.Clear();
        if(AssetDatabase.IsValidFolder(MatDir) == false)
        {
            AssetDatabase.CreateFolder("Assets/Map/World/Realistic", "Materials");
        }
    }

    // 사진 재질. grime = 바닥 근처 때 세기(바닥 재질은 0) · chroma = 색 옮김 지수(1 = 평균색 = 목표색)
    internal static Material Photo(string key, string id, Color32 target, float grime = 0.5f, float chroma = 1f)
    {
        if(_cache.TryGetValue(key, out Material cached))
        {
            return cached;
        }

        Material m = LoadOrCreate(key, "Kivotos/Map");
        m.SetTexture("_BaseMap", Tex(id, "diff_2k.jpg"));
        // 보정 곱은 선형 값 — Unity 는 선형 색 공간에서 재질 색을 sRGB 로 보고 선형으로 한 번 더 바꾸므로(2.4 → 6.7배)
        //  감마로 되돌려 넣어야 GPU 에 계산한 곱 그대로 들어감
        m.SetColor("_BaseColor", LookDevRealismTest.CalibrationTint(id, target, chroma).gamma);
        m.SetFloat("_TileSize", LookDevRealismTest.Sizes[id]);
        m.SetTexture("_BumpMap", Tex(id, "nor_gl_2k.jpg"));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MaskMap", Tex(id, "mask_2k.png"));
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 1f);
        m.SetFloat("_OcclusionStrength", 1f);
        SetDetail(m, 0.5f);
        m.SetFloat("_GrimeStrength", grime);
        m.SetFloat("_AlbedoContrast", 1f);
        return Finish(key, m);
    }

    // 직접 만든 텍스처(모래 등) — 색은 텍스처에 이미 맞춰 두었으므로 보정 없이 tint 만 곱함
    internal static Material Custom(string key, string albedo, string normal, string mask, float tileSize, Color tint, float grime = 0f)
    {
        if(_cache.TryGetValue(key, out Material cached))
        {
            return cached;
        }

        Material m = LoadOrCreate(key, "Kivotos/Map");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_TileSize", tileSize);
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 1f);
        m.SetFloat("_OcclusionStrength", 0f);
        SetDetail(m, 0f);
        m.SetFloat("_GrimeStrength", grime);
        m.SetFloat("_AlbedoContrast", 1f);
        m.SetFloat("_SandWall", 0f);   // 모래 자체 — 모래 덮임 계산 안 받음
        m.SetFloat("_SandTop", 0f);
        return Finish(key, m);
    }

    // 단색(페인트 · 금속 · 천). 텍스처 없음 → 마스크 흰색 = 금속 · 매끈함은 값 그대로, 디테일 노멀로 잔결만
    internal static Material Plain(string key, Color color, float smoothness, float metallic = 0f, float detail = 0.35f, float grime = 0.3f)
    {
        if(_cache.TryGetValue(key, out Material cached))
        {
            return cached;
        }

        Material m = LoadOrCreate(key, "Kivotos/Map");
        m.SetTexture("_BaseMap", null);
        m.SetTexture("_BumpMap", null);
        m.DisableKeyword("_NORMALMAP");
        m.SetTexture("_MaskMap", null);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_TileSize", 1f);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        SetDetail(m, detail);
        m.SetFloat("_GrimeStrength", grime);
        m.SetFloat("_UseEmission", 0f);
        m.DisableKeyword("_EMISSION");
        return Finish(key, m);
    }

    internal static Material Emissive(string key, Color color, Color emission)
    {
        Material m = Plain(key, color, 0.6f, 0f, 0f, 0f);
        m.SetFloat("_UseEmission", 1f);
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", null);
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    // 유리: Kivotos/MapGlass 셰이더 기본값에서 set 으로 이 재질만의 값 덮어쓰기
    internal static Material Glass(string key, Action<Material> set)
    {
        if(_cache.TryGetValue(key, out Material cached))
        {
            return cached;
        }

        Material m = LoadOrCreate(key, "Kivotos/MapGlass");
        Material defaults = new Material(Shader.Find("Kivotos/MapGlass"));
        m.CopyPropertiesFromMaterial(defaults);   // 다시 돌릴 때 예전 값이 남지 않게 기본값부터
        UnityEngine.Object.DestroyImmediate(defaults);
        set(m);
        return Finish(key, m);
    }

    static void SetDetail(Material m, float scale)
    {
        m.SetTexture("_DetailNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailNormalPath));
        m.SetFloat("_DetailNormalScale", scale);
        m.SetFloat("_UseDetail", scale > 0f ? 1f : 0f);
        if(scale > 0f)
        {
            m.EnableKeyword("_DETAIL_NORMAL");
        }
        else
        {
            m.DisableKeyword("_DETAIL_NORMAL");
        }
    }

    static Material LoadOrCreate(string key, string shader)
    {
        string path = $"{MatDir}/M_{key}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        else if(m.shader.name != shader)
        {
            m.shader = Shader.Find(shader);
        }

        return m;
    }

    static Material Finish(string key, Material m)
    {
        EditorUtility.SetDirty(m);
        _cache[key] = m;
        return m;
    }

    static Texture2D Tex(string id, string suffix)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{id}/{id}_{suffix}");
    }
}
