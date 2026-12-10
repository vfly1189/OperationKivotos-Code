using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// 이펙트 빌더 공용 부품 (12-11) — RailgunFxBuilder · GunFxBuilder가 같이 쓴다
//  - 재질: FX/Particle 셰이더, 재질 색은 흰색 (색은 파티클 · 선 정점 색)
//  - 파티클: 한 번 재생 · 로컬 공간 · 계층 크기(FxScale 적용) · 그림자 없음이 기본
//  - Unit: 크기 · 속도 · 반경 · 위치에 곱하는 배율. 무기 종류의 FxScale을 되돌려서 "최종 화면 크기(m)"로 설계하게 한다
//  - 색 물들이기: BeginTint → Tint(ps, whiten) … → EndTint(root)가 FxTint 컴포넌트에 목록을 적는다
//  쉽게 말하면: 파티클 하나 만들 때마다 반복되는 설정을 한 줄씩으로 줄인 공구함
public static class FxKit
{
    public const string Tex = "Assets/Effects/Textures/";
    public const string Mat = "Assets/Effects/Materials/";
    public const string Pre = "Assets/Effects/Prefabs/";

    public static float Unit = 1f;

    static readonly List<ParticleSystem> TintSystems = new List<ParticleSystem>();
    static readonly List<float> TintWhiten = new List<float>();

    // ───────── 텍스처 · 재질 ─────────

    // 흑백 모양 텍스처: R 한 채널 · sRGB 끔 · 밉맵. repeatU = 가로로 이어붙여 흘려 쓰는 것
    public static void ImportGray(string name, bool repeatU = false)
    {
        string path = Tex + name + ".png";
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
        importer.textureType = TextureImporterType.SingleChannel;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        importer.SetTextureSettings(settings);
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.mipmapEnabled = true;
        importer.wrapModeU = repeatU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
    }

    // 있으면 값만 덮어쓰기 (GUID 유지)
    public static Material MakeMaterial(string name, string texture, float intensity, float additive = 1f, Action<Material> extra = null)
    {
        string path = Mat + name + ".mat";
        var material = Load<Material>(path);
        bool isNew = material == null;
        if (isNew) material = new Material(Shader.Find("OperationKivotos/FX/Particle"));
        material.SetTexture("_BaseMap", Load<Texture2D>(Tex + texture + ".png"));
        material.SetColor("_Color", Color.white);
        material.SetFloat("_Intensity", intensity);
        material.SetFloat("_Additive", additive);
        material.SetFloat("_UseCustomData", 0f);   // Custom1을 쓰지 않는다
        extra?.Invoke(material);
        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    public static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

    // ───────── 선 ─────────

    public static LineRenderer Line(Transform parent, string name, Material material, LineTextureMode mode, AnimationCurve width)
    {
        GameObject go = parent == null ? new GameObject(name) : Child(parent, name);
        LineRenderer line = go.AddComponent<LineRenderer>();
        SetupLine(line, material, mode, width);
        return line;
    }

    public static void SetupLine(LineRenderer line, Material material, LineTextureMode mode, AnimationCurve width)
    {
        line.sharedMaterial = material;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.alignment = LineAlignment.View;
        line.textureMode = mode;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.widthMultiplier = 0f;
        if (width != null) line.widthCurve = width;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = LightProbeUsage.Off;
        line.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // ───────── 파티클 ─────────

    public static GameObject Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    public static ParticleSystem Ps(Transform parent, string name, Material material)
    {
        GameObject go = parent == null ? new GameObject(name) : Child(parent, name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = true;
        main.startSpeed = 0f;
        main.startDelay = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 64;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[0]);
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.maxParticleSize = 5f;   // 카메라 가까이서도 화면을 다 덮지 않게 (화면 비율)
        return ps;
    }

    // 시작할 때 count개. 수명 · 크기(× Unit) · 색 · 지연
    public static void Once(ParticleSystem ps, int count, float life0, float life1, float size0, float size1, Color color, float delay = 0f)
    {
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSize = new ParticleSystem.MinMaxCurve(size0 * Unit, size1 * Unit);
        main.startColor = color;
        main.startDelay = delay;
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
    }

    // 개수를 범위로 · 확률로 (0이면 안 나올 때도 있음)
    public static void Count(ParticleSystem ps, int min, int max, float probability = 1f)
    {
        var burst = new ParticleSystem.Burst(0f, (short)min, (short)max) { probability = probability };
        ps.emission.SetBursts(new[] { burst });
    }

    // perBurst개씩 cycles번, interval 간격 (전기가 지직거리게)
    public static void Repeat(ParticleSystem ps, int perBurst, int cycles, float interval, float life0, float life1, float size0, float size1, Color color)
    {
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSize = new ParticleSystem.MinMaxCurve(size0 * Unit, size1 * Unit);
        main.startColor = color;
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)perBurst, (short)perBurst, cycles, interval) });
    }

    public static void Speed(ParticleSystem ps, float min, float max)
    {
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(min * Unit, max * Unit);
    }

    public static void Gravity(ParticleSystem ps, float gravity)
    {
        var main = ps.main;
        main.gravityModifier = gravity * Unit;   // 중력도 크기 배율을 되돌린다 (계층 크기로 줄어든 공간에서 같은 낙하)
    }

    public static void Spin(ParticleSystem ps)
    {
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
    }

    // 사는 동안 돌기 (파편)
    public static void Tumble(ParticleSystem ps, float radiansPerSecond)
    {
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-radiansPerSecond, radiansPerSecond);
    }

    public static void Cone(ParticleSystem ps, float angle, float radius)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = Mathf.Max(0.0001f, radius * Unit);
        shape.radiusThickness = 1f;
    }

    public static void Sphere(ParticleSystem ps, float radius)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius * Unit;
    }

    // 판이 부모 +Z를 바라보게 (고리 · 충격파)
    public static void Facing(ParticleSystem ps)
    {
        ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        Spin(ps);
    }

    // 속도 방향으로 늘린 줄 (불꽃)
    public static void Stretch(ParticleSystem ps, float velocityScale, float lengthScale)
    {
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = velocityScale;
        renderer.lengthScale = lengthScale;
    }

    public static void Drag(ParticleSystem ps, float drag)
    {
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = drag;
        limit.multiplyDragByParticleSize = false;
        limit.multiplyDragByParticleVelocity = true;
    }

    public static void Turbulence(ParticleSystem ps, float strength, float frequency)
    {
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = strength * Unit;
        noise.frequency = frequency;
        noise.scrollSpeed = 1f;
    }

    // 2×2 시트에서 칸 하나를 무작위로 (수명 동안 고정)
    public static void RandomFrame(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        sheet.cycleCount = 1;
    }

    public static void SizeCurve(ParticleSystem ps, params Keyframe[] keys)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
    }

    // 색: from → to, 알파는 hold(수명 비율)까지 유지했다가 0으로. fadeIn > 0이면 0에서 시작해 그 비율까지 켜지며 들어옴
    public static void Fade(ParticleSystem ps, Color from, Color to, float hold, float fadeIn = 0f)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        GradientAlphaKey[] alpha = fadeIn > 0f
            ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, Mathf.Max(hold, fadeIn + 0.01f)), new GradientAlphaKey(0f, 1f) }
            : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, Mathf.Clamp(hold, 0f, 0.95f)), new GradientAlphaKey(0f, 1f) };
        gradient.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, alpha);
        col.color = gradient;
    }

    // 옆 화염 판 — 부모 +Z로 뻗는 혀 모양. rotation = 판의 방향 (x축이 +Z를 향하게 빌더가 고른다)
    //  가로 크기(길이) · 세로 크기(굵기)를 따로 쓰고, 판 가운데가 길이 절반 앞에 오도록 자식 위치를 민다
    public static ParticleSystem Flame(Transform parent, string name, Material material, Quaternion rotation,
        float length0, float length1, float width, float life0, float life1)
    {
        ParticleSystem ps = Ps(parent, name, material);
        ps.transform.localRotation = rotation;
        ps.transform.localPosition = Vector3.forward * ((length0 + length1) * 0.25f * Unit);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(length0 * Unit, length1 * Unit);
        main.startSizeY = new ParticleSystem.MinMaxCurve(width * 0.8f * Unit, width * 1.2f * Unit);
        main.startSizeZ = 1f;
        main.startColor = Color.white;
        ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.alignment = ParticleSystemRenderSpace.Local;
        renderer.flip = new Vector3(0f, 0.5f, 0f);   // 절반은 위아래 뒤집어 모양이 매번 달라 보이게
        return ps;
    }

    // 총구 방향(+Z)을 품는 두 판: 세로판(x → +Z, y → +Y) · 가로판(x → +Z, y → −X)
    public static Quaternion FlameVertical => Quaternion.LookRotation(Vector3.left, Vector3.up);
    public static Quaternion FlameHorizontal => Quaternion.LookRotation(Vector3.down, Vector3.left);

    // ───────── 색 물들이기 ─────────

    public static void BeginTint()
    {
        TintSystems.Clear();
        TintWhiten.Clear();
    }

    // 이 파티클을 캐릭터 색으로. whiten 0 = 색 그대로, 1 = 흰색. 시작 색 RGB는 흰색으로 (알파는 둠)
    public static void Tint(ParticleSystem ps, float whiten)
    {
        var main = ps.main;
        Color c = main.startColor.color;
        main.startColor = new Color(1f, 1f, 1f, c.a);
        TintSystems.Add(ps);
        TintWhiten.Add(whiten);
    }

    public static void EndTint(GameObject root)
    {
        var tint = root.AddComponent<FxTint>();
        var so = new SerializedObject(tint);
        SerializedProperty systems = so.FindProperty("_systems");
        SerializedProperty whiten = so.FindProperty("_whiten");
        systems.arraySize = TintSystems.Count;
        whiten.arraySize = TintSystems.Count;
        for (int i = 0; i < TintSystems.Count; i++)
        {
            systems.GetArrayElementAtIndex(i).objectReferenceValue = TintSystems[i];
            whiten.GetArrayElementAtIndex(i).floatValue = TintWhiten[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 1회 재생 이펙트 루트 마무리: 풀 + 자동 반납 + 색 물들이기 → 프리팹 저장
    public static GameObject SaveOneShot(GameObject root, string prefabName)
    {
        root.AddComponent<Poolable>();
        root.AddComponent<FxAutoReturn>();
        EndTint(root);
        return PrefabUtility.SaveAsPrefabAsset(root, Pre + prefabName + ".prefab");
    }
}
