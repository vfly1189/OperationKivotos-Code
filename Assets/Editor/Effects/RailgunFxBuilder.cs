using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static FxKit;

// 레일건 이펙트 (12-11, 아리스) — 메뉴 Tools/Effects/Build Railgun FX
//  1. 텍스처 임포트 설정 (gen_fx_railgun.py가 만든 흑백 6장: R 한 채널 · sRGB 끔)
//  2. 재질 10개 FX_M_RG_* (전부 FX/Particle 셰이더. 재질 색은 흰색, 색은 파티클 · 선 정점 색이 입힌다)
//  3. 프리팹 3개
//     FX_Beam_Railgun   빔 (BeamTracer: 번짐 · 흐르는 에너지 · 심 · 번개 2줄 · 반짝이 · 고리)
//     FX_Muzzle_Railgun 총구 (섬광 · 심 · 고리 2 · 앞으로 뻗는 분사 · 불꽃 · 전기 · 잔광)
//     FX_Hit_Railgun    맞은 곳 (섬광 · 심 · 충격파 고리 2 · 불꽃 · 전기 · 불씨 · 연기 · 잔광)
//  4. WeaponType_RG의 이펙트 칸 3개를 이것으로 바꾼다
//  색은 캐릭터 색 (12-11): 섬광 · 불꽃 등은 흰 틀로 만들고 FxTint가 꺼낼 때마다 고유 무기 색을 입힌다. 부품 함수는 FxKit
//  여러 번 돌려도 같은 결과 (재질 · 프리팹은 덮어쓰기, GUID 유지)
//  쉽게 말하면: 레일건 한 발에 필요한 이펙트 부품을 전부 코드로 조립하는 공장
public static class RailgunFxBuilder
{
    const string TypePath = "Assets/Resources_moved/Data/WeaponTypes/WeaponType_RG.asset";

    // 색 — 캐릭터 색(WeaponData.FxColor)을 FxTint가 입힌다. 여기선 흰 틀 + 얼마나 흰색으로 남길지만
    static readonly Color White = Color.white;

    [MenuItem("Tools/Effects/Build Railgun FX")]
    public static string Build()
    {
        Unit = 1f;
        foreach (string name in new[] { "FX_T_BeamProfile", "FX_T_LineThin", "FX_T_Burst", "FX_T_RingSharp", "FX_T_Arc" }) ImportGray(name);
        ImportGray("FX_T_BeamStreak", repeatU: true);   // 줄기만 길이 방향으로 이어붙임

        var glow = MakeMaterial("FX_M_RG_Glow", "FX_T_Glow", 3f);
        var burst = MakeMaterial("FX_M_RG_Burst", "FX_T_Burst", 4f);
        var ring = MakeMaterial("FX_M_RG_Ring", "FX_T_RingSharp", 3f);
        var spark = MakeMaterial("FX_M_RG_Spark", "FX_T_Spark", 4f);
        var arc = MakeMaterial("FX_M_RG_Arc", "FX_T_Arc", 5f);
        var haze = MakeMaterial("FX_M_RG_Haze", "FX_T_SmokeToon", 1f, additive: 0f);
        var beamGlow = MakeMaterial("FX_M_RG_BeamGlow", "FX_T_BeamProfile", 2.2f);
        var beamCore = MakeMaterial("FX_M_RG_BeamCore", "FX_T_LineThin", 7f);
        var bolt = MakeMaterial("FX_M_RG_Bolt", "FX_T_LineThin", 5f);
        var flow = MakeMaterial("FX_M_RG_BeamFlow", "FX_T_BeamStreak", 3.5f, extra: m =>
        {
            m.SetVector("_BaseScroll", new Vector4(-10f, 0f, 0f, 0f));   // 총구 → 목표 쪽으로 흐름
            m.SetTexture("_MaskMap", Load<Texture2D>(Tex + "FX_T_BeamProfile.png"));
            m.SetTexture("_NoiseMap", Load<Texture2D>(Tex + "FX_T_Noise.png"));
            m.SetVector("_NoiseScroll", new Vector4(-3f, 0.7f, 0f, 0f));
            m.SetFloat("_NoiseStrength", 0.03f);
        });
        // 연기 텍스처는 ToonStep용 RGB라 R만 쓰면 부드러운 덩어리가 된다 — 쓰는 건 R(모양)뿐

        GameObject beam = BuildBeam(beamGlow, flow, beamCore, bolt, glow, ring);
        GameObject muzzle = BuildMuzzle(burst, glow, ring, spark, arc);
        GameObject hit = BuildHit(burst, glow, ring, spark, arc, haze);
        Wire(beam, muzzle, hit);

        AssetDatabase.SaveAssets();
        return "Railgun FX: 재질 10 · 프리팹 3 · WeaponType_RG 연결";
    }

    // ───────── 빔 ─────────

    static GameObject BuildBeam(Material glow, Material flow, Material core, Material bolt, Material sparkle, Material ring)
    {
        var root = new GameObject("FX_Beam_Railgun");
        try
        {
            // 양 끝을 살짝 가늘게 — 총구 · 맞은 곳 이펙트가 끝을 덮는다
            var taper = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.04f, 1f), new Keyframe(0.96f, 1f), new Keyframe(1f, 0.5f));
            LineRenderer glowLine = Line(root.transform, "Glow", glow, LineTextureMode.Stretch, taper);
            LineRenderer flowLine = Line(root.transform, "Flow", flow, LineTextureMode.Tile, taper);
            flowLine.textureScale = new Vector2(0.15f, 1f);   // 줄기 텍스처 한 장 = 약 6.7m
            LineRenderer coreLine = Line(root.transform, "Core", core, LineTextureMode.Stretch, taper);
            LineRenderer bolt0 = Line(root.transform, "Bolt0", bolt, LineTextureMode.Stretch, null);
            LineRenderer bolt1 = Line(root.transform, "Bolt1", bolt, LineTextureMode.Stretch, null);
            foreach (LineRenderer b in new[] { bolt0, bolt1 }) b.positionCount = 0;

            // 반짝이 — BeamTracer가 직접 Emit (월드 공간, 저절로 안 나옴)
            ParticleSystem sparkles = Ps(root.transform, "Sparkles", sparkle);
            {
                var main = sparkles.main;
                main.playOnAwake = false;
                main.duration = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 400;
                SizeCurve(sparkles, new Keyframe(0f, 1f), new Keyframe(0.2f, 0.8f), new Keyframe(1f, 0f));
                Fade(sparkles, White, White, 0.4f);
                Drag(sparkles, 2.5f);
                var noise = sparkles.noise;
                noise.enabled = true;
                noise.strength = 0.8f;
                noise.frequency = 1.2f;
                noise.scrollSpeed = 1.5f;
            }

            // 고리 — 빔을 바라보는 판(렌더러 정렬 Local, BeamTracer가 방향을 돌린다)
            ParticleSystem rings = Ps(root.transform, "Rings", ring);
            {
                var main = rings.main;
                main.playOnAwake = false;
                main.duration = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 16;
                SizeCurve(rings, new Keyframe(0f, 0.55f, 0f, 3f), new Keyframe(1f, 1.4f));
                Fade(rings, White, White, 0f);
                rings.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            }

            root.AddComponent<Poolable>();
            var tracer = root.AddComponent<BeamTracer>();
            var so = new SerializedObject(tracer);
            so.FindProperty("_glow").objectReferenceValue = glowLine;
            so.FindProperty("_flow").objectReferenceValue = flowLine;
            so.FindProperty("_core").objectReferenceValue = coreLine;
            SerializedProperty bolts = so.FindProperty("_bolts");
            bolts.arraySize = 2;
            bolts.GetArrayElementAtIndex(0).objectReferenceValue = bolt0;
            bolts.GetArrayElementAtIndex(1).objectReferenceValue = bolt1;
            so.FindProperty("_sparkles").objectReferenceValue = sparkles;
            so.FindProperty("_rings").objectReferenceValue = rings;
            so.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, Pre + "FX_Beam_Railgun.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────── 총구 (루트 +Z = 쏘는 방향) ─────────

    static GameObject BuildMuzzle(Material burst, Material glow, Material ring, Material spark, Material arc)
    {
        // 루트 = 섬광 (FxAutoReturn이 루트의 ParticleSystem을 본다)
        BeginTint();
        ParticleSystem flash = Ps(null, "FX_Muzzle_Railgun", burst);
        GameObject root = flash.gameObject;
        try
        {
            Once(flash, 1, 0.09f, 0.11f, 1.3f, 1.6f, White);
            Tint(flash, 0.55f);
            Spin(flash);
            SizeCurve(flash, new Keyframe(0f, 0.6f, 0f, 6f), new Keyframe(0.3f, 1.1f), new Keyframe(1f, 0.9f));
            Fade(flash, White, White, 0.2f);

            ParticleSystem core = Ps(root.transform, "Core", glow);
            Once(core, 1, 0.16f, 0.16f, 0.75f, 0.75f, White);
            Tint(core, 0.9f);
            SizeCurve(core, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
            Fade(core, White, White, 0.3f);

            ParticleSystem ringA = Ps(root.transform, "Ring", ring);
            Once(ringA, 1, 0.2f, 0.2f, 1.5f, 1.5f, White);
            Tint(ringA, 0.55f);
            Facing(ringA);
            SizeCurve(ringA, new Keyframe(0f, 0.2f, 0f, 4f), new Keyframe(1f, 1.1f));
            Fade(ringA, White, White, 0f);

            ParticleSystem ringB = Ps(root.transform, "RingFront", ring);
            ringB.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            Once(ringB, 1, 0.16f, 0.16f, 0.9f, 0.9f, White, 0.025f);
            Tint(ringB, 0f);
            Facing(ringB);
            SizeCurve(ringB, new Keyframe(0f, 0.25f, 0f, 4f), new Keyframe(1f, 1.2f));
            Fade(ringB, White, White, 0f);

            // 앞으로 뻗는 분사 — 빔 시작부를 두껍게
            ParticleSystem jet = Ps(root.transform, "Jet", spark);
            Once(jet, 3, 0.06f, 0.1f, 0.18f, 0.28f, White);
            Tint(jet, 0.55f);
            Cone(jet, 3f, 0.02f);
            Speed(jet, 25f, 45f);
            Stretch(jet, 0.035f, 2f);
            Fade(jet, White, White, 0.3f);

            ParticleSystem sparks = Ps(root.transform, "Sparks", spark);
            Once(sparks, 26, 0.12f, 0.3f, 0.05f, 0.1f, White);
            Tint(sparks, 0.55f);
            Cone(sparks, 32f, 0.05f);
            Speed(sparks, 7f, 18f);
            Stretch(sparks, 0.03f, 1.5f);
            Drag(sparks, 4f);
            Fade(sparks, White, White, 0.5f);
            SizeCurve(sparks, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));

            ParticleSystem arcs = Ps(root.transform, "Arcs", arc);
            Repeat(arcs, 2, 3, 0.035f, 0.06f, 0.1f, 0.55f, 0.95f, White);
            Tint(arcs, 0.55f);
            Sphere(arcs, 0.12f);
            Spin(arcs);
            RandomFrame(arcs);
            Fade(arcs, White, White, 0.5f);

            ParticleSystem after = Ps(root.transform, "Afterglow", glow);
            Once(after, 1, 0.45f, 0.45f, 0.6f, 0.6f, White);
            Tint(after, 0f);
            SizeCurve(after, new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.6f));
            Fade(after, White, White, 0.2f, 0.12f);

            return SaveOneShot(root, "FX_Muzzle_Railgun");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────── 맞은 곳 (루트 +Z = 표면 법선) ─────────

    static GameObject BuildHit(Material burst, Material glow, Material ring, Material spark, Material arc, Material haze)
    {
        BeginTint();
        ParticleSystem flash = Ps(null, "FX_Hit_Railgun", burst);
        GameObject root = flash.gameObject;
        try
        {
            Once(flash, 1, 0.11f, 0.13f, 2.4f, 2.8f, White);
            Tint(flash, 0.55f);
            Spin(flash);
            SizeCurve(flash, new Keyframe(0f, 0.5f, 0f, 6f), new Keyframe(0.3f, 1.1f), new Keyframe(1f, 0.85f));
            Fade(flash, White, White, 0.2f);

            ParticleSystem core = Ps(root.transform, "Core", glow);
            Once(core, 1, 0.22f, 0.22f, 1.3f, 1.3f, White);
            Tint(core, 0.9f);
            SizeCurve(core, new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            Fade(core, White, White, 0.3f);

            // 충격파 — 표면에 눕는 고리 (렌더러 정렬 Local = 루트 Z를 바라봄)
            ParticleSystem shock = Ps(root.transform, "Shockwave", ring);
            shock.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            Once(shock, 1, 0.35f, 0.35f, 3.4f, 3.4f, White);
            Tint(shock, 0.55f);
            Facing(shock);
            SizeCurve(shock, new Keyframe(0f, 0.1f, 0f, 5f), new Keyframe(0.4f, 0.8f), new Keyframe(1f, 1f));
            Fade(shock, White, White, 0f);

            ParticleSystem shock2 = Ps(root.transform, "Shockwave2", ring);
            shock2.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            Once(shock2, 1, 0.22f, 0.22f, 1.8f, 1.8f, White, 0.04f);
            Tint(shock2, 0f);
            Facing(shock2);
            SizeCurve(shock2, new Keyframe(0f, 0.15f, 0f, 4f), new Keyframe(1f, 1f));
            Fade(shock2, White, White, 0f);

            // 위로 솟는 빛기둥 — 표면에서 법선 방향으로 짧게
            ParticleSystem pillar = Ps(root.transform, "Pillar", spark);
            Once(pillar, 2, 0.08f, 0.12f, 0.35f, 0.5f, White);
            Tint(pillar, 0.55f);
            Cone(pillar, 6f, 0.03f);
            Speed(pillar, 10f, 18f);
            Stretch(pillar, 0.06f, 2.5f);
            Fade(pillar, White, White, 0.2f);

            ParticleSystem sparks = Ps(root.transform, "Sparks", spark);
            Once(sparks, 42, 0.25f, 0.6f, 0.05f, 0.11f, White);
            Tint(sparks, 0.55f);
            Cone(sparks, 60f, 0.1f);
            Speed(sparks, 6f, 20f);
            Stretch(sparks, 0.035f, 1.5f);
            Drag(sparks, 3f);
            var sparkMain = sparks.main;
            sparkMain.gravityModifier = 1.4f;
            Fade(sparks, White, White, 0.5f);
            SizeCurve(sparks, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));

            ParticleSystem arcs = Ps(root.transform, "Arcs", arc);
            Repeat(arcs, 2, 4, 0.04f, 0.07f, 0.12f, 0.8f, 1.4f, White);
            Tint(arcs, 0.55f);
            Sphere(arcs, 0.25f);
            Spin(arcs);
            RandomFrame(arcs);
            Fade(arcs, White, White, 0.5f);

            ParticleSystem embers = Ps(root.transform, "Embers", glow);
            Once(embers, 16, 0.6f, 1.2f, 0.06f, 0.12f, White);
            Tint(embers, 0.55f);
            Cone(embers, 70f, 0.2f);
            Speed(embers, 0.8f, 3.5f);
            Drag(embers, 1.5f);
            var emberNoise = embers.noise;
            emberNoise.enabled = true;
            emberNoise.strength = 1.2f;
            emberNoise.frequency = 1.5f;
            emberNoise.scrollSpeed = 1f;
            Fade(embers, White, White, 0.5f);
            SizeCurve(embers, new Keyframe(0f, 1f), new Keyframe(1f, 0f));

            ParticleSystem smoke = Ps(root.transform, "Haze", haze);
            Once(smoke, 4, 0.8f, 1.3f, 0.9f, 1.4f, new Color(0.62f, 0.72f, 0.82f, 0.4f), 0.05f);
            Cone(smoke, 40f, 0.2f);
            Speed(smoke, 0.4f, 1.4f);
            Spin(smoke);
            Drag(smoke, 1f);
            SizeCurve(smoke, new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f));
            Fade(smoke, White, White, 0.3f, 0.15f);

            ParticleSystem after = Ps(root.transform, "Afterglow", glow);
            Once(after, 1, 0.6f, 0.6f, 1.1f, 1.1f, White);
            Tint(after, 0f);
            SizeCurve(after, new Keyframe(0f, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.5f));
            Fade(after, White, White, 0.2f, 0.12f);

            return SaveOneShot(root, "FX_Hit_Railgun");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────── RG 연결 ─────────

    static void Wire(GameObject beam, GameObject muzzle, GameObject hit)
    {
        var type = Load<WeaponTypeData>(TypePath);
        if (type == null) { GameLog.LogError("[RailgunFx] WeaponType_RG 없음: " + TypePath); return; }
        var so = new SerializedObject(type);
        so.FindProperty("_tracerFx").objectReferenceValue = beam;
        so.FindProperty("_muzzleFx").objectReferenceValue = muzzle;
        so.FindProperty("_hitFx").objectReferenceValue = hit;
        so.FindProperty("_tracerWidth").floatValue = 0.1f;   // 빔 기준 굵기 (번짐 = × 5 = 0.5m)
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(type);
    }
}
