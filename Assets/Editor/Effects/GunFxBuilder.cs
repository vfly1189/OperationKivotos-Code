using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static FxKit;
using Object = UnityEngine.Object;

// 총 5종 이펙트 (12-11) — 메뉴 Tools/Effects/Build Gun FX
//  모양은 무기 종류별(AR · MG · HG · SG · SR), 색은 캐릭터별 (WeaponData.FxColor → FxTint · 탄 Launch)
//  1. 텍스처 임포트 (gen_fx_guns.py가 만든 6장)
//  2. 재질 FX_M_Gun_* 11개
//  3. 탄 2개: FX_Tracer_Bullet(번짐 + 하얀 심) · FX_Tracer_Sniper(+ 지나간 흔적)
//  4. 종류마다 총구 · 맞은 곳 FX_Muzzle_{종류} · FX_Hit_{종류} — 수치는 아래 표 (Muzzles · Hits)
//     크기는 "화면에 보일 최종 크기(m)"로 적고, 종류의 FxScale만큼 FxKit.Unit으로 되돌려 만든다
//  5. WeaponType_{종류}의 이펙트 칸 3개 연결 (탄 속도 · 길이 · 굵기 값은 건드리지 않음)
//  방향: 연사(AR · MG)는 가볍게(입자 적고 0.05초 안팎), 샷건 · 저격은 크고 연기 · 파편까지
//  여러 번 돌려도 같은 결과 (덮어쓰기, GUID 유지)
public static class GunFxBuilder
{
    const string TypeDir = "Assets/Resources_moved/Data/WeaponTypes/";

    // 총구 표 — 길이 단위 m, 시간 단위 초
    struct MuzzleSpec
    {
        public float Petal, FlameLength, FlameWidth, Life, Glow;
        public int SparksMin, SparksMax; public float SparkSpeed, SparkCone, SparkLife;
        public int Smoke; public float SmokeChance, SmokeSize, SmokeLife, SmokeSpeed;
        public int Embers; public bool Ring, Vents;
    }

    // 맞은 곳 표
    struct HitSpec
    {
        public float Flash, Life, Glow, Ring;
        public int SparksMin, SparksMax; public float SparkSpeed, SparkLife, SparkSize;
        public int DustMin, DustMax; public float DustChance, DustSize, DustLife;
        public int DebrisMin, DebrisMax; public float DebrisSize, DebrisSpeed;
    }

    static readonly Dictionary<WeaponType, MuzzleSpec> Muzzles = new Dictionary<WeaponType, MuzzleSpec>
    {
        { WeaponType.AR, new MuzzleSpec { Petal = 0.38f, FlameLength = 0.5f, FlameWidth = 0.17f, Life = 0.05f, Glow = 0.55f,
            SparksMin = 3, SparksMax = 5, SparkSpeed = 10f, SparkCone = 18f, SparkLife = 0.14f,
            Smoke = 1, SmokeChance = 0.5f, SmokeSize = 0.4f, SmokeLife = 0.45f, SmokeSpeed = 0.8f } },
        { WeaponType.MG, new MuzzleSpec { Petal = 0.42f, FlameLength = 0.6f, FlameWidth = 0.19f, Life = 0.045f, Glow = 0.6f,
            SparksMin = 2, SparksMax = 4, SparkSpeed = 11f, SparkCone = 20f, SparkLife = 0.14f,
            Smoke = 1, SmokeChance = 0.3f, SmokeSize = 0.45f, SmokeLife = 0.45f, SmokeSpeed = 0.9f } },
        { WeaponType.HG, new MuzzleSpec { Petal = 0.32f, FlameLength = 0.38f, FlameWidth = 0.15f, Life = 0.05f, Glow = 0.45f,
            SparksMin = 3, SparksMax = 5, SparkSpeed = 8f, SparkCone = 18f, SparkLife = 0.14f,
            Smoke = 1, SmokeChance = 1f, SmokeSize = 0.35f, SmokeLife = 0.5f, SmokeSpeed = 0.7f } },
        { WeaponType.SG, new MuzzleSpec { Petal = 0.8f, FlameLength = 1f, FlameWidth = 0.36f, Life = 0.07f, Glow = 1.1f,
            SparksMin = 12, SparksMax = 16, SparkSpeed = 14f, SparkCone = 26f, SparkLife = 0.28f,
            Smoke = 4, SmokeChance = 1f, SmokeSize = 0.9f, SmokeLife = 0.85f, SmokeSpeed = 1.8f, Embers = 6 } },
        { WeaponType.SR, new MuzzleSpec { Petal = 0.85f, FlameLength = 1.2f, FlameWidth = 0.3f, Life = 0.065f, Glow = 1f,
            SparksMin = 8, SparksMax = 10, SparkSpeed = 16f, SparkCone = 14f, SparkLife = 0.25f,
            Smoke = 3, SmokeChance = 1f, SmokeSize = 0.8f, SmokeLife = 1.2f, SmokeSpeed = 1.5f, Ring = true, Vents = true } },
    };

    static readonly Dictionary<WeaponType, HitSpec> Hits = new Dictionary<WeaponType, HitSpec>
    {
        { WeaponType.AR, new HitSpec { Flash = 0.34f, Life = 0.05f, Glow = 0.4f,
            SparksMin = 4, SparksMax = 6, SparkSpeed = 7f, SparkLife = 0.25f, SparkSize = 0.025f,
            DustMin = 1, DustMax = 2, DustChance = 1f, DustSize = 0.4f, DustLife = 0.5f,
            DebrisMin = 0, DebrisMax = 2, DebrisSize = 0.035f, DebrisSpeed = 4f } },
        { WeaponType.MG, new HitSpec { Flash = 0.36f, Life = 0.05f, Glow = 0.4f,
            SparksMin = 3, SparksMax = 5, SparkSpeed = 7f, SparkLife = 0.25f, SparkSize = 0.025f,
            DustMin = 1, DustMax = 1, DustChance = 1f, DustSize = 0.4f, DustLife = 0.5f,
            DebrisMin = 0, DebrisMax = 2, DebrisSize = 0.035f, DebrisSpeed = 4f } },
        { WeaponType.HG, new HitSpec { Flash = 0.42f, Life = 0.055f, Glow = 0.5f, Ring = 0.5f,
            SparksMin = 5, SparksMax = 7, SparkSpeed = 8f, SparkLife = 0.3f, SparkSize = 0.028f,
            DustMin = 2, DustMax = 2, DustChance = 1f, DustSize = 0.5f, DustLife = 0.6f,
            DebrisMin = 1, DebrisMax = 3, DebrisSize = 0.04f, DebrisSpeed = 4.5f } },
        { WeaponType.SG, new HitSpec { Flash = 0.26f, Life = 0.045f, Glow = 0.3f,            // 한 발에 8개씩 → 하나하나는 작게
            SparksMin = 2, SparksMax = 3, SparkSpeed = 6f, SparkLife = 0.2f, SparkSize = 0.022f,
            DustMin = 1, DustMax = 1, DustChance = 0.7f, DustSize = 0.35f, DustLife = 0.45f,
            DebrisMin = 0, DebrisMax = 1, DebrisSize = 0.035f, DebrisSpeed = 3.5f } },
        { WeaponType.SR, new HitSpec { Flash = 0.9f, Life = 0.07f, Glow = 0.9f, Ring = 1.3f,
            SparksMin = 12, SparksMax = 16, SparkSpeed = 12f, SparkLife = 0.45f, SparkSize = 0.035f,
            DustMin = 3, DustMax = 4, DustChance = 1f, DustSize = 1.1f, DustLife = 1f,
            DebrisMin = 5, DebrisMax = 8, DebrisSize = 0.06f, DebrisSpeed = 7f } },
    };

    static readonly Color Smoke = new Color(0.78f, 0.78f, 0.8f, 0.32f);
    static readonly Color Dust = new Color(0.62f, 0.6f, 0.57f, 0.4f);
    static readonly Color Rock = new Color(0.2f, 0.19f, 0.18f, 1f);

    // 재질 (Build에서 채움)
    static Material _petal, _flame, _glow, _glowSoft, _spark, _star, _ring, _puff, _debris;

    [MenuItem("Tools/Effects/Build Gun FX")]
    public static string Build()
    {
        foreach (string name in new[] { "FX_T_BulletStreak", "FX_T_FlashPetal", "FX_T_FlameSide", "FX_T_Puff", "FX_T_Debris" }) ImportGray(name);
        ImportGray("FX_T_SmokeTrail", repeatU: true);

        _petal = MakeMaterial("FX_M_Gun_Petal", "FX_T_FlashPetal", 4f);
        _flame = MakeMaterial("FX_M_Gun_Flame", "FX_T_FlameSide", 4f);
        _glow = MakeMaterial("FX_M_Gun_Glow", "FX_T_Glow", 3f);
        _glowSoft = MakeMaterial("FX_M_Gun_GlowSoft", "FX_T_Glow", 1.2f);
        _spark = MakeMaterial("FX_M_Gun_Spark", "FX_T_Spark", 4f);
        _star = MakeMaterial("FX_M_Gun_Star", "FX_T_Burst", 4f);
        _ring = MakeMaterial("FX_M_Gun_Ring", "FX_T_RingSharp", 2.5f);
        _puff = MakeMaterial("FX_M_Gun_Smoke", "FX_T_Puff", 1f, additive: 0f);
        _debris = MakeMaterial("FX_M_Gun_Debris", "FX_T_Debris", 1f, additive: 0f);
        Material streak = MakeMaterial("FX_M_Gun_Streak", "FX_T_BulletStreak", 3f);
        Material streakCore = MakeMaterial("FX_M_Gun_StreakCore", "FX_T_BulletStreak", 6f);
        Material trail = MakeMaterial("FX_M_Gun_Trail", "FX_T_SmokeTrail", 1f, additive: 0f, extra: m =>
        {
            m.SetVector("_BaseScroll", new Vector4(0.25f, 0f, 0f, 0f));   // 흔적이 천천히 흘러 연기처럼
            m.SetTexture("_NoiseMap", Load<Texture2D>(Tex + "FX_T_Noise.png"));
            m.SetVector("_NoiseScroll", new Vector4(0.2f, 0.4f, 0f, 0f));
            m.SetFloat("_NoiseStrength", 0.06f);
        });

        Unit = 1f;
        GameObject bullet = BuildTracer("FX_Tracer_Bullet", streak, streakCore, null);
        GameObject sniper = BuildTracer("FX_Tracer_Sniper", streak, streakCore, trail);

        var report = new List<string>();
        foreach (WeaponType type in Muzzles.Keys)
        {
            var data = Load<WeaponTypeData>(TypeDir + "WeaponType_" + type + ".asset");
            if (data == null) { report.Add(type + ": 종류 에셋 없음"); continue; }
            Unit = 1f / Mathf.Max(0.01f, data.FxScale);   // 계층 크기로 FxScale이 곱해지니 미리 나눠 둔다
            GameObject muzzle = BuildMuzzle(type, Muzzles[type]);
            GameObject hit = BuildHit(type, Hits[type]);
            Wire(data, muzzle, type == WeaponType.SR ? sniper : bullet, hit);
            report.Add(type.ToString());
        }
        Unit = 1f;
        AssetDatabase.SaveAssets();
        return "Gun FX: " + string.Join(" · ", report);
    }

    // ───────── 탄 ─────────

    static GameObject BuildTracer(string name, Material glow, Material core, Material trail)
    {
        var root = new GameObject(name);
        try
        {
            SetupLine(root.AddComponent<LineRenderer>(), glow, LineTextureMode.Stretch, null);
            LineRenderer coreLine = Line(root.transform, "Core", core, LineTextureMode.Stretch, null);
            LineRenderer trailLine = null;
            if (trail != null)
            {
                // 총구 쪽은 가늘게 시작 (총구 연기와 겹침)
                var taper = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.1f, 1f), new Keyframe(1f, 1f));
                trailLine = Line(root.transform, "Trail", trail, LineTextureMode.Tile, taper);
                trailLine.textureScale = new Vector2(0.25f, 1f);   // 연기 결 한 장 = 4m
            }
            root.AddComponent<Poolable>();
            var tracer = root.AddComponent<BulletTracer>();
            var so = new SerializedObject(tracer);
            so.FindProperty("_core").objectReferenceValue = coreLine;
            so.FindProperty("_trail").objectReferenceValue = trailLine;
            so.FindProperty("_glowWidth").floatValue = 4f;     // 번짐 = 무기 굵기 × 4
            so.FindProperty("_coreWidth").floatValue = 1f;     // 심 = 무기 굵기
            so.FindProperty("_coreWhiten").floatValue = 0.85f;
            so.FindProperty("_trailWidth").floatValue = 3f;
            so.FindProperty("_trailSpread").floatValue = 3f;
            so.FindProperty("_trailTime").floatValue = 0.9f;
            so.FindProperty("_trailColor").colorValue = new Color(0.85f, 0.88f, 0.93f, 0.3f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, Pre + name + ".prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────── 총구 (루트 +Z = 쏘는 방향) ─────────

    static GameObject BuildMuzzle(WeaponType type, MuzzleSpec m)
    {
        BeginTint();
        // 루트 = 정면 꽃잎 섬광 (FxAutoReturn이 루트의 ParticleSystem을 본다)
        ParticleSystem front = Ps(null, "FX_Muzzle_" + type, _petal);
        GameObject root = front.gameObject;
        try
        {
            Once(front, 1, m.Life, m.Life * 1.2f, m.Petal * 0.85f, m.Petal * 1.1f, Color.white);
            Spin(front);
            SizeCurve(front, new Keyframe(0f, 0.6f, 0f, 6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.85f));
            Fade(front, Color.white, Color.white, 0.35f);
            Tint(front, 0.35f);

            ParticleSystem core = Ps(root.transform, "Core", _glow);
            Once(core, 1, m.Life * 1.3f, m.Life * 1.3f, m.Petal * 0.6f, m.Petal * 0.6f, Color.white);
            SizeCurve(core, new Keyframe(0f, 1f), new Keyframe(1f, 0.4f));
            Fade(core, Color.white, Color.white, 0.2f);
            Tint(core, 0.85f);

            // 옆 화염 두 판 (세로 · 가로) — 옆이나 위에서 봐도 불이 앞으로 뻗어 보이게
            foreach ((string name, Quaternion rot) in new[] { ("FlameV", FlameVertical), ("FlameH", FlameHorizontal) })
            {
                ParticleSystem flame = Flame(root.transform, name, _flame, rot,
                    m.FlameLength * 0.85f, m.FlameLength * 1.15f, m.FlameWidth, m.Life, m.Life * 1.2f);
                SizeCurve(flame, new Keyframe(0f, 0.5f, 0f, 5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.9f));
                Fade(flame, Color.white, Color.white, 0.4f);
                Tint(flame, 0.4f);
            }

            ParticleSystem glow = Ps(root.transform, "Glow", _glowSoft);
            Once(glow, 1, m.Life * 2.2f, m.Life * 2.2f, m.Glow, m.Glow, Color.white);
            Fade(glow, Color.white, Color.white, 0f, 0.1f);
            Tint(glow, 0.1f);

            ParticleSystem sparks = Ps(root.transform, "Sparks", _spark);
            Once(sparks, 1, m.SparkLife * 0.4f, m.SparkLife, 0.02f, m.Embers > 0 ? 0.045f : 0.035f, Color.white);
            Count(sparks, m.SparksMin, m.SparksMax);
            Cone(sparks, m.SparkCone, 0.01f);
            Speed(sparks, m.SparkSpeed * 0.5f, m.SparkSpeed);
            Stretch(sparks, 0.02f, 1.2f);
            Drag(sparks, 3f);
            Fade(sparks, Color.white, Color.white, 0.5f);
            SizeCurve(sparks, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
            Tint(sparks, 0.5f);

            ParticleSystem smoke = Ps(root.transform, "Smoke", _puff);
            Once(smoke, 1, m.SmokeLife * 0.8f, m.SmokeLife * 1.2f, m.SmokeSize * 0.4f, m.SmokeSize * 0.55f, Smoke);
            Count(smoke, m.Smoke, m.Smoke, m.SmokeChance);
            Cone(smoke, 12f, 0.02f);
            Speed(smoke, m.SmokeSpeed * 0.35f, m.SmokeSpeed);
            SmokeMotion(smoke);

            if (m.Embers > 0)
            {
                ParticleSystem embers = Ps(root.transform, "Embers", _glow);
                Once(embers, 1, 0.3f, 0.6f, 0.02f, 0.04f, Color.white);
                Count(embers, m.Embers - 1, m.Embers + 1);
                Cone(embers, 30f, 0.02f);
                Speed(embers, 3f, 7f);
                Gravity(embers, 0.6f);
                Drag(embers, 2f);
                Fade(embers, Color.white, Color.white, 0.5f);
                SizeCurve(embers, new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                Tint(embers, 0.3f);
            }

            if (m.Ring)
            {
                // 총구 충격파 — 쏘는 방향을 바라보는 고리
                ParticleSystem ring = Ps(root.transform, "Ring", _ring);
                ring.transform.localPosition = Vector3.forward * 0.15f * Unit;
                Once(ring, 1, 0.12f, 0.12f, 0.9f, 0.9f, new Color(1f, 1f, 1f, 0.7f));
                Facing(ring);
                SizeCurve(ring, new Keyframe(0f, 0.25f, 0f, 4f), new Keyframe(1f, 1f));
                Fade(ring, Color.white, Color.white, 0f);
                Tint(ring, 0.4f);
            }

            if (m.Vents)
            {
                // 소염기 옆구멍으로 터지는 연기 (좌우)
                foreach ((string name, Vector3 dir) in new[] { ("VentL", Vector3.left), ("VentR", Vector3.right) })
                {
                    ParticleSystem vent = Ps(root.transform, name, _puff);
                    vent.transform.localRotation = Quaternion.LookRotation(dir);
                    vent.transform.localPosition = Vector3.forward * 0.05f * Unit;
                    Once(vent, 2, 0.5f, 0.8f, 0.12f, 0.18f, Smoke);
                    Cone(vent, 15f, 0.01f);
                    Speed(vent, 1.5f, 3.5f);
                    SmokeMotion(vent, 3f);
                }
            }

            return SaveOneShot(root, "FX_Muzzle_" + type);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────── 맞은 곳 (루트 +Z = 표면 법선) ─────────

    static GameObject BuildHit(WeaponType type, HitSpec h)
    {
        BeginTint();
        ParticleSystem flash = Ps(null, "FX_Hit_" + type, _star);
        GameObject root = flash.gameObject;
        try
        {
            Once(flash, 1, h.Life, h.Life * 1.2f, h.Flash * 0.9f, h.Flash * 1.1f, Color.white);
            Spin(flash);
            SizeCurve(flash, new Keyframe(0f, 0.5f, 0f, 6f), new Keyframe(0.3f, 1.1f), new Keyframe(1f, 0.85f));
            Fade(flash, Color.white, Color.white, 0.25f);
            Tint(flash, 0.4f);

            ParticleSystem core = Ps(root.transform, "Core", _glow);
            Once(core, 1, h.Life * 1.5f, h.Life * 1.5f, h.Flash * 0.55f, h.Flash * 0.55f, Color.white);
            SizeCurve(core, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
            Fade(core, Color.white, Color.white, 0.25f);
            Tint(core, 0.85f);

            if (h.Ring > 0f)
            {
                // 표면에 눕는 고리 (렌더러 정렬 Local = 루트 Z를 바라봄)
                ParticleSystem ring = Ps(root.transform, "Ring", _ring);
                ring.transform.localPosition = Vector3.forward * 0.02f * Unit;
                float life = type == WeaponType.SR ? 0.22f : 0.14f;
                Once(ring, 1, life, life, h.Ring, h.Ring, Color.white);
                Facing(ring);
                SizeCurve(ring, new Keyframe(0f, 0.15f, 0f, 5f), new Keyframe(0.5f, 0.85f), new Keyframe(1f, 1f));
                Fade(ring, Color.white, Color.white, 0f);
                Tint(ring, 0.45f);
            }

            ParticleSystem sparks = Ps(root.transform, "Sparks", _spark);
            Once(sparks, 1, h.SparkLife * 0.4f, h.SparkLife, h.SparkSize * 0.7f, h.SparkSize * 1.3f, Color.white);
            Count(sparks, h.SparksMin, h.SparksMax);
            Cone(sparks, 55f, 0.02f);
            Speed(sparks, h.SparkSpeed * 0.4f, h.SparkSpeed);
            Stretch(sparks, 0.025f, 1.2f);
            Gravity(sparks, 1.5f);
            Drag(sparks, 2f);
            Fade(sparks, Color.white, Color.white, 0.5f);
            SizeCurve(sparks, new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
            Tint(sparks, 0.5f);

            ParticleSystem dust = Ps(root.transform, "Dust", _puff);
            Once(dust, 1, h.DustLife * 0.8f, h.DustLife * 1.2f, h.DustSize * 0.4f, h.DustSize * 0.55f, Dust);
            Count(dust, h.DustMin, h.DustMax, h.DustChance);
            Cone(dust, 35f, 0.03f);
            Speed(dust, h.DustSize * 1f, h.DustSize * 2.5f);
            SmokeMotion(dust);

            if (h.DebrisMax > 0)
            {
                ParticleSystem debris = Ps(root.transform, "Debris", _debris);
                float life = type == WeaponType.SR ? 1.1f : 0.8f;
                Once(debris, 1, life * 0.6f, life, h.DebrisSize * 0.6f, h.DebrisSize * 1.2f, Rock);
                Count(debris, h.DebrisMin, h.DebrisMax);
                Cone(debris, 45f, 0.02f);
                Speed(debris, h.DebrisSpeed * 0.4f, h.DebrisSpeed);
                Gravity(debris, 2.5f);
                Spin(debris);
                Tumble(debris, 10f);
                RandomFrame(debris);
                Fade(debris, Color.white, Color.white, 0.75f);
            }

            ParticleSystem glow = Ps(root.transform, "Glow", _glowSoft);
            float glowLife = type == WeaponType.SR ? 0.3f : 0.15f;
            Once(glow, 1, glowLife, glowLife, h.Glow, h.Glow, Color.white);
            Fade(glow, Color.white, Color.white, 0f, 0.1f);
            Tint(glow, 0.1f);

            return SaveOneShot(root, "FX_Hit_" + type);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // 연기 · 먼지 공통 움직임: 커지며 느려지고, 천천히 돌고, 살짝 일렁임. 반투명이라 색을 안 물들인다
    static void SmokeMotion(ParticleSystem ps, float drag = 2f)
    {
        Drag(ps, drag);
        Spin(ps);
        Tumble(ps, 0.8f);
        Turbulence(ps, 0.3f, 1f);
        SizeCurve(ps, new Keyframe(0f, 1f), new Keyframe(1f, 2.4f));
        Fade(ps, Color.white, Color.white, 0.15f, 0.08f);
    }

    static void Wire(WeaponTypeData data, GameObject muzzle, GameObject tracer, GameObject hit)
    {
        var so = new SerializedObject(data);
        so.FindProperty("_muzzleFx").objectReferenceValue = muzzle;
        so.FindProperty("_tracerFx").objectReferenceValue = tracer;
        so.FindProperty("_hitFx").objectReferenceValue = hit;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
    }
}
