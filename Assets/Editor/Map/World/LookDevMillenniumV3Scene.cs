using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// 밀레니엄 전용 룩데브 씬 + 톤 시안 (12-06 유저: "블루아카 톤이 아님 → 조명 · 유리 둘 다, 채도 올려 찐하게 / 아니면 파스텔에 색감 눈에 띄게")
//  · LookDev_Trim 은 게헨나 룩데브 조명(안개 · 노출 −0.35 · 낮고 따뜻한 해)이라 밀레니엄이 뿌옇게 보였음 → 밀레니엄만 따로 씬을 둔다
//  · 씬 = LookRig 프리팹(해 · 볼륨 · LookSettings) + 카메라 + v3 전시(LookDevMillenniumV3Builder) · 볼륨 프로필은 씬 전용 복사본
//  · 톤 시안 = 지역 조명(RegionLook) 두 벌 + 유리 재질 값 두 벌. Look_Millennium(실제 지역 값)은 건드리지 않고, 고른 시안을 나중에 옮긴다
//      Vivid  = 찐하게: 채도 · 대비 ↑, 그림자도 채도 높은 파랑, 유리는 진한 하늘색 반사
//      Pastel = 파스텔: 밝고 대비 ↓, 그림자는 연한 라벤더, 유리는 밝은 하늘색 반사(안쪽 무늬가 덜 보임)
//  · 두 시안 공통 유리 수정: 흰 사선 줄 0.6 → 0.12 (흔한 CG 유리 느낌의 주범)
//  쉽게 말하면: 밀레니엄 전용 사진 스튜디오를 하나 차리고, 조명 세트를 두 가지로 바꿔 끼우며 같은 구도로 찍어 비교하는 것
public static class LookDevMillenniumV3Scene
{
    const string ScenePath = "Assets/Scenes/LookDev/LookDev_Millennium.unity";
    const string RigPath = "Assets/Scenes/LookDev/LookRig.prefab";
    const string BaseProfile = "Assets/Scenes/LookDev/LookDev_Trim_Profile.asset";
    const string ProfilePath = "Assets/Scenes/LookDev/LookDev_Millennium_Profile.asset";
    const string LookDir = "Assets/Map/World/Look";
    const string BaseSky = "Assets/Map/World/Look/M_Sky_Gehenna_Clear.mat";
    const string SkyPath = "Assets/Map/World/Look/M_Sky_Millennium_Clear.mat";
    const string GroundBase = "Assets/Map/World/Trim/Road/M_Road_noble_c1_ground.mat";
    const string LawnPath = "Assets/Map/World/Trim/MillenniumV3/M_LookDev_Lawn.mat";
    const string MaterialDir = "Assets/Map/World/Trim/MillenniumV3";
    const string CaptureDir = "docs/08_Field/Concept/WorldArt/Buildings";

    class Variant
    {
        public string Name;
        public Color Sun; public float SunIntensity; public float SunPitch;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public float MapSaturation, MapShadowSaturation; public Color MapShadowColor;
        public float Exposure, Contrast, Saturation; public Color Filter;
        public Color GlassTop, GlassHorizon, GlassGround; public float ReflectMin, Streak;
    }

    static readonly Variant[] Variants =
    {
        new Variant
        {
            Name = "Vivid",
            Sun = new Color(1f, 0.98f, 0.94f), SunIntensity = 1.45f, SunPitch = 52f,
            AmbientSky = new Color(0.62f, 0.78f, 1f), AmbientEquator = new Color(0.66f, 0.76f, 0.9f), AmbientGround = new Color(0.5f, 0.56f, 0.62f),
            MapSaturation = 1.35f, MapShadowSaturation = 1.5f, MapShadowColor = new Color(0.45f, 0.58f, 0.9f),
            Exposure = 0.1f, Contrast = 18f, Saturation = 25f, Filter = Color.white,
            GlassTop = new Color(0.18f, 0.52f, 1f), GlassHorizon = new Color(0.62f, 0.88f, 1f), GlassGround = new Color(0.3f, 0.48f, 0.72f),
            ReflectMin = 0.25f, Streak = 0.12f,
        },
        new Variant
        {
            Name = "Pastel",
            Sun = new Color(1f, 0.99f, 0.97f), SunIntensity = 1.5f, SunPitch = 60f,
            AmbientSky = new Color(0.86f, 0.9f, 1f), AmbientEquator = new Color(0.84f, 0.86f, 0.94f), AmbientGround = new Color(0.7f, 0.72f, 0.8f),
            MapSaturation = 1.1f, MapShadowSaturation = 1.4f, MapShadowColor = new Color(0.78f, 0.76f, 1f),
            Exposure = 0.35f, Contrast = -12f, Saturation = 15f, Filter = new Color(1f, 0.98f, 1f),
            GlassTop = new Color(0.55f, 0.82f, 1f), GlassHorizon = new Color(0.9f, 0.97f, 1f), GlassGround = new Color(0.68f, 0.78f, 0.92f),
            ReflectMin = 0.5f, Streak = 0.1f,
        },
        new Variant
        {
            // 사실풍 시험(LookDevRealismTest)용: 후처리 거의 중립 · 해는 약간 따뜻 · 그림자 안은 하늘빛(물리에 가깝게)
            Name = "Natural",
            Sun = new Color(1f, 0.95f, 0.88f), SunIntensity = 1.25f, SunPitch = 48f,
            AmbientSky = new Color(0.52f, 0.63f, 0.84f), AmbientEquator = new Color(0.5f, 0.55f, 0.6f), AmbientGround = new Color(0.34f, 0.32f, 0.3f),
            MapSaturation = 1f, MapShadowSaturation = 1f, MapShadowColor = Color.white,
            Exposure = -0.1f, Contrast = 8f, Saturation = 4f, Filter = Color.white,
            GlassTop = new Color(0.18f, 0.52f, 1f), GlassHorizon = new Color(0.62f, 0.88f, 1f), GlassGround = new Color(0.3f, 0.48f, 0.72f),
            ReflectMin = 0.25f, Streak = 0.12f,
        },
        new Variant
        {
            // 사실풍 + 블아 대화 배경처럼 밝고 맑게: 높은 해 · 진한 파란 하늘빛이 그림자를 채움 · 노출 ↑ · 대비 약간 ↑ (후처리 채도는 캐릭터에도 먹으므로 작게)
            Name = "Bright",
            Sun = new Color(1f, 0.97f, 0.91f), SunIntensity = 1.45f, SunPitch = 56f,
            AmbientSky = new Color(0.56f, 0.72f, 1f), AmbientEquator = new Color(0.62f, 0.68f, 0.76f), AmbientGround = new Color(0.44f, 0.42f, 0.39f),
            MapSaturation = 1f, MapShadowSaturation = 1f, MapShadowColor = Color.white,
            Exposure = 0.1f, Contrast = 14f, Saturation = 10f, Filter = Color.white,
            GlassTop = new Color(0.18f, 0.52f, 1f), GlassHorizon = new Color(0.62f, 0.88f, 1f), GlassGround = new Color(0.3f, 0.48f, 0.72f),
            ReflectMin = 0.25f, Streak = 0.12f,
        },
    };

    // 캡처 구도 (전시 위치 LookDevMillenniumV3Builder.RootPosition 기준 월드 좌표)
    static readonly (string Name, Vector3 Position, Vector3 Target, float Fov)[] Shots =
    {
        ("overview", new Vector3(405f, 48f, -1330f), new Vector3(492f, 4f, -1445f), 52f),
        ("quarter", new Vector3(400f, 62f, -1352f), new Vector3(450f, 14f, -1412f), 38f),
        ("eye", new Vector3(428f, 1.6f, -1386f), new Vector3(452f, 22f, -1420f), 62f),
        ("domes", new Vector3(470f, 32f, -1420f), new Vector3(500f, 4f, -1464f), 42f),
    };

    [MenuItem("Kivotos/Map/LookDev/밀레니엄 룩데브 씬 (v3 · 찐하게)")]
    static void VividMenu()
    {
        GameLog.Log(Setup("Vivid"));
    }

    [MenuItem("Kivotos/Map/LookDev/밀레니엄 룩데브 씬 (v3 · 파스텔)")]
    static void PastelMenu()
    {
        GameLog.Log(Setup("Pastel"));
    }

    // CLI: LookDevMillenniumV3Scene.Setup("Vivid") — 씬이 없으면 만들고(있으면 연다) · 시안 적용 · 전시 다시 세움 · 저장
    public static string Setup(string variant)
    {
        Scene scene = OpenOrCreate();
        string applied = Apply(variant);
        string built = LookDevMillenniumV3Builder.Build();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"{applied} · {built}";
    }

    // CLI: LookDevMillenniumV3Scene.CaptureAll() — 두 시안을 차례로 적용해 같은 구도로 찍음(마지막에 Vivid 로 되돌려 저장)
    public static string CaptureAll()
    {
        Scene scene = OpenOrCreate();
        if(GameObject.Find("MillenniumV3Set") == null)
        {
            LookDevMillenniumV3Builder.Build();
        }

        string result = "";
        foreach(Variant variant in Variants)
        {
            Apply(variant.Name);
            result += Capture(variant.Name.ToLowerInvariant()) + " ";
        }

        Apply(Variants[0].Name);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"[밀레니엄 톤 캡처] {result}→ {CaptureDir}/unity_mil3tone_<시안>_<구도>.png";
    }

    static Scene OpenOrCreate()
    {
        Scene active = SceneManager.GetActiveScene();
        if(active.path == ScenePath)
        {
            return active;
        }

        if(File.Exists(ScenePath))
        {
            return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));   // 에디터 도구의 씬 구성
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if(profile == null)
        {
            AssetDatabase.CopyAsset(BaseProfile, ProfilePath);
            profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        }

        rig.GetComponentInChildren<Volume>().sharedProfile = profile;

        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.farClipPlane = 2000f;
        camera.fieldOfView = Shots[1].Fov;
        camera.transform.position = Shots[1].Position;
        camera.transform.LookAt(Shots[1].Target);
        cameraObject.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        EditorSceneManager.SaveScene(scene, ScenePath);
        return scene;
    }

    // 시안 적용: 지역 조명 에셋(Look_Millennium_<시안>, 없으면 Look_Millennium 복사로 만듦) → 씬 해 · 환경광 · 볼륨 · 맵 그림자 + 유리 재질 값
    internal static string Apply(string name)
    {
        Variant variant = System.Array.Find(Variants, v => v.Name == name);
        if(variant == null)
        {
            throw new System.ArgumentException($"시안 이름 {name} 없음 (Vivid · Pastel)");
        }

        RegionLook look = LookAsset(variant);
        GameObject rig = GameObject.Find("LookRig");
        Light sun = rig.GetComponentInChildren<Light>();
        LookSettings settings = rig.GetComponentInChildren<LookSettings>();
        VolumeProfile profile = rig.GetComponentInChildren<Volume>().sharedProfile;
        look.Apply(sun, settings, profile);
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(profile);

        foreach(string palette in new[] { "b", "t", "d", "n" })
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/M_Trim_Millennium_v3_{palette}.mat");
            if(material == null)
            {
                continue;
            }

            material.SetColor("_GlassSkyTop", variant.GlassTop);
            material.SetColor("_GlassSkyHorizon", variant.GlassHorizon);
            material.SetColor("_GlassGround", variant.GlassGround);
            material.SetFloat("_GlassReflectMin", variant.ReflectMin);
            material.SetFloat("_GlassStreak", variant.Streak);
            EditorUtility.SetDirty(material);
        }

        AssetDatabase.SaveAssets();
        return $"[밀레니엄 톤 {variant.Name}] {AssetDatabase.GetAssetPath(look)}";
    }

    // 지역 조명 시안 에셋: 처음 한 번만 Look_Millennium 을 복사해 값을 넣는다(있으면 그대로 → 에디터에서 바꾼 값 유지)
    static RegionLook LookAsset(Variant variant)
    {
        string path = $"{LookDir}/Look_Millennium_{variant.Name}.asset";
        RegionLook look = AssetDatabase.LoadAssetAtPath<RegionLook>(path);
        if(look != null)
        {
            return look;
        }

        AssetDatabase.CopyAsset($"{LookDir}/Look_Millennium.asset", path);
        look = AssetDatabase.LoadAssetAtPath<RegionLook>(path);
        SerializedObject so = new SerializedObject(look);
        so.FindProperty("_sunColor").colorValue = variant.Sun;
        so.FindProperty("_sunIntensity").floatValue = variant.SunIntensity;
        so.FindProperty("_sunPitch").floatValue = variant.SunPitch;
        so.FindProperty("_ambientSky").colorValue = variant.AmbientSky;
        so.FindProperty("_ambientEquator").colorValue = variant.AmbientEquator;
        so.FindProperty("_ambientGround").colorValue = variant.AmbientGround;
        so.FindProperty("_mapSaturation").floatValue = variant.MapSaturation;
        so.FindProperty("_mapShadowSaturation").floatValue = variant.MapShadowSaturation;
        so.FindProperty("_mapShadowColor").colorValue = variant.MapShadowColor;
        so.FindProperty("_postExposure").floatValue = variant.Exposure;
        so.FindProperty("_contrast").floatValue = variant.Contrast;
        so.FindProperty("_saturation").floatValue = variant.Saturation;
        so.FindProperty("_colorFilter").colorValue = variant.Filter;
        so.FindProperty("_fog").boolValue = false;
        so.FindProperty("_skybox").objectReferenceValue = SkyMaterial();
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        return look;
    }

    // 밀레니엄 하늘: 게헨나 하늘(Procedural) 복사 → 하늘 더 파랗게, 지평선 아래(땅) 베이지 → 옅은 하늘색
    static Material SkyMaterial()
    {
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if(sky != null)
        {
            return sky;
        }

        sky = new Material(AssetDatabase.LoadAssetAtPath<Material>(BaseSky));
        sky.SetColor("_SkyTint", new Color(0.32f, 0.58f, 1f));
        sky.SetColor("_GroundColor", new Color(0.8f, 0.87f, 0.95f));
        AssetDatabase.CreateAsset(sky, SkyPath);
        return sky;
    }

    // 전시 바닥: 잔디 초록, 무늬 없음 — 컨셉 연두(#b6ea5a)는 시안의 채도 올림과 겹쳐 형광 노랑이 됐음 → 한 단계 차분한 초록
    static readonly Color LawnColor = new Color(0.56f, 0.72f, 0.45f);   // 찐하게 시안(채도 ×1.35 · +25)에서도 형광이 안 되게 차분하게

    internal static Material LawnMaterial()
    {
        Material lawn = AssetDatabase.LoadAssetAtPath<Material>(LawnPath);
        if(lawn != null)
        {
            return lawn;
        }

        lawn = new Material(AssetDatabase.LoadAssetAtPath<Material>(GroundBase));
        lawn.SetTexture("_BaseMap", null);
        lawn.SetColor("_BaseColor", LawnColor);
        AssetDatabase.CreateAsset(lawn, LawnPath);
        return lawn;
    }

    // 지금 씬을 Shots 구도로 찍어 PNG 로 (셰이더 비동기 컴파일을 잠깐 꺼서 청록 대기색이 찍히지 않게)
    internal static string Capture(string prefix)
    {
        return Capture(prefix, Shots);
    }

    // CLI: LookDevMillenniumV3Scene.CaptureCharacters() — 전시 캐릭터 둘(호시노 · 시로코) 옆 건물을 게임 카메라(오프셋 0,4,5 · FOV 60)와 대화 장면 구도로
    //  트림 시트의 디테일 밀도가 캐릭터와 나란히 놓였을 때 어떻게 보이는지 확인용 (12-06 유저: "단순한 트림 시트가 짜침의 원인 같다")
    public static string CaptureCharacters(string prefix = "char")
    {
        List<(string Name, Vector3 Position, Vector3 Target, float Fov)> shots = new List<(string, Vector3, Vector3, float)>();
        foreach(Transform child in GameObject.Find("MillenniumV3Set").transform)
        {
            if(child.name.EndsWith("_InGame") == false)
            {
                continue;
            }

            Vector3 c = child.position;
            string n = child.name.Replace("_InGame", "").ToLowerInvariant();
            shots.Add(($"{n}_game", c + new Vector3(0f, 4f, 5f), c + new Vector3(0f, 0.9f, 0f), 60f));
            shots.Add(($"{n}_talk", c + new Vector3(1.2f, 1.3f, 3.4f), c + new Vector3(-0.4f, 2.6f, -6f), 45f));
        }

        return Capture(prefix, shots.ToArray());
    }

    internal static string Capture(string prefix, (string Name, Vector3 Position, Vector3 Target, float Fov)[] shots)
    {
        bool async = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        GameObject go = new GameObject("__capture", typeof(Camera), typeof(UniversalAdditionalCameraData));
        Camera camera = go.GetComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.farClipPlane = 2000f;
        UniversalAdditionalCameraData data = go.GetComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        RenderTexture target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        int count = 0;
        try
        {
            foreach(var shot in shots)
            {
                camera.transform.position = shot.Position;
                camera.transform.LookAt(shot.Target);
                camera.fieldOfView = shot.Fov;
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                Texture2D texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
                texture.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes($"{CaptureDir}/unity_mil3tone_{prefix}_{shot.Name}.png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                count++;
            }
        }
        finally
        {
            camera.targetTexture = null;
            Object.DestroyImmediate(go);   // 에디터 캡처용 임시 카메라 — 런타임 풀 규칙 대상 아님
            target.Release();
            Object.DestroyImmediate(target);
            ShaderUtil.allowAsyncCompilation = async;
        }

        return $"{prefix} {count}장";
    }
}
