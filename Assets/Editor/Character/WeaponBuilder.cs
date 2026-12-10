using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 사격 준비 (12-10, docs/09_Combat C1) — 메뉴 Tools/Character/Build Weapons
//  1. 탄 궤적: 재질 FX_M_Tracer(FX/Particle 셰이더 + 글로우 텍스처, 더하기) + 프리팹 FX_Tracer_Basic(LineRenderer + Poolable + BulletTracer)
//  2. 무기 종류 6개 WeaponTypeData (Data/WeaponTypes/WeaponType_종류) — 없을 때만 만들고 시작값을 넣는다
//     이미 있으면 이펙트 연결만 채우고 값은 그대로 (인스펙터에서 다듬은 값이 안 날아가게)
//  3. 캐릭터_InGame 12명: CharacterWeapon 붙이고 리그 · 총구(fire_01) 연결 → Character._weapon
//     무기 데이터는 연결하지 않는다 — 캐릭터의 무기는 CharacterData._weapon(고유 무기 → 종류) 한 곳에 있고, 런타임에 Character가 넘긴다 (12-11, docs/10_Character)
//     고유 무기 에셋(Data/Weapons)은 여기서 만들지 않는다 — 캐릭터 정의 쪽 데이터라 인스펙터에서 만든다
//  레일건(RG) 전용 이펙트는 Tools/Effects/Build Railgun FX(RailgunFxBuilder)가 채운다 — 여기선 비어 있을 때만 채우므로 덮지 않음
//  여러 번 돌려도 같은 결과
public static class WeaponBuilder
{
    const string PrefabRoot = "Assets/Resources_moved/Prefabs/Characters";
    const string DataFolder = "Assets/Resources_moved/Data/WeaponTypes";
    const string FxFolder = "Assets/Effects";
    const string TracerMaterialPath = FxFolder + "/Materials/FX_M_Tracer.mat";
    const string TracerPrefabPath = FxFolder + "/Prefabs/FX_Tracer_Basic.prefab";
    const string MuzzlePrefabPath = FxFolder + "/Prefabs/FX_Muzzle_Basic.prefab";
    const string HitPrefabPath = FxFolder + "/Prefabs/FX_Hit_Basic.prefab";
    const string GlowTexturePath = FxFolder + "/Textures/FX_T_Glow.png";

    // 무기 종류별 시작값 (12-10 유저: 샷건 · 저격 · 레일건 느리게, AR · 기관총 빠르게)
    struct Preset
    {
        public float Interval; public bool Semi; public int Pellets; public float Spread, AimSpread, Range;
        public float FxScale, TracerSpeed, TracerLength, TracerWidth;
        public string[] Sounds; public string Last; public float Volume;   // Last = 연발 마지막 발 (없으면 null)
    }

    // 12-10 Assets/Sounds — 원작 SE를 잘라 만든 연발용 한 발 + 마지막 발
    const string Cut = "Assets/Sounds/";

    static readonly Dictionary<WeaponType, Preset> Presets = new Dictionary<WeaponType, Preset>
    {
        { WeaponType.AR, new Preset { Interval = 0.1f, Pellets = 1, Spread = 1.5f, AimSpread = 0.5f, Range = 60f,
            FxScale = 0.6f, TracerSpeed = 220f, TracerLength = 2f, TracerWidth = 0.025f,
            Sounds = new[] { Cut + "AR_Shot.wav" }, Last = Cut + "AR_Shot_Last.wav", Volume = 0.6f } },   // 원본 SE_Shot_02 (12-10 유저)
        { WeaponType.MG, new Preset { Interval = 0.064f, Pellets = 1, Spread = 2.5f, AimSpread = 1.2f, Range = 60f,   // 간격 = 소리 원본(SE_MGShot_03) 발 간격
            FxScale = 0.7f, TracerSpeed = 220f, TracerLength = 2.2f, TracerWidth = 0.03f,
            Sounds = new[] { Cut + "MG_Shot_01.wav", Cut + "MG_Shot_02.wav", Cut + "MG_Shot_03.wav" }, Last = Cut + "MG_Shot_Last.wav", Volume = 0.5f } },
        { WeaponType.HG, new Preset { Interval = 0.25f, Pellets = 1, Spread = 1f, AimSpread = 0.3f, Range = 40f,
            FxScale = 0.5f, TracerSpeed = 160f, TracerLength = 1.2f, TracerWidth = 0.02f,
            Sounds = new[] { "Assets/Resources/Sounds/CommonSounds/Hand Gun 2.wav" }, Volume = 0.8f } },
        { WeaponType.SG, new Preset { Interval = 0.9f, Pellets = 8, Spread = 6f, AimSpread = 4f, Range = 25f,
            FxScale = 1.1f, TracerSpeed = 150f, TracerLength = 1f, TracerWidth = 0.02f,
            Sounds = new[] { "Assets/Resources/Sounds/SFX/GunShot/SE_Shot_01.wav" }, Volume = 1f } },
        { WeaponType.SR, new Preset { Interval = 1.3f, Semi = true, Pellets = 1, Spread = 0f, AimSpread = 0f, Range = 120f,
            FxScale = 1f, TracerSpeed = 320f, TracerLength = 4f, TracerWidth = 0.04f,
            Sounds = new[] { Cut + "SE_Shot_02a.wav", Cut + "SE_Shot_02b.wav" }, Volume = 1f } },   // 단발이라 Last 없음
        { WeaponType.RG, new Preset { Interval = 2f, Pellets = 1, Spread = 0f, AimSpread = 0f, Range = 120f,
            FxScale = 1.3f, TracerSpeed = 400f, TracerLength = 8f, TracerWidth = 0.08f,
            Sounds = new[] { Cut + "Aris_Ex_Shot.wav" }, Volume = 1f } },   // 레일건 = 아리스 Ex 끝 발사음 (12-11 유저: 공용 Railgun 소리가 안 맞음)
    };

    [MenuItem("Tools/Character/Build Weapons")]
    public static string BuildAll()
    {
        var log = new System.Text.StringBuilder();
        GameObject tracer = BuildTracer();
        foreach (WeaponType type in Presets.Keys) LoadOrCreateType(type, tracer);

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith("_InGame.prefab")) continue;
            log.AppendLine(BuildCharacter(path));
        }
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static string BuildCharacter(string prefabPath)
    {
        string key = Path.GetFileNameWithoutExtension(prefabPath).Replace("_InGame", "");

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // 총구 = 총 뼈(Bip001_Weapon) 밑 어딘가의 fire_01 (카린은 bone_fire_01 밑에 한 단 더 있음)
            Transform muzzle = null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "fire_01" && t.parent != null && HasAncestor(t, "Bip001_Weapon")) muzzle = t;
            if (muzzle == null) return $"{key}: 총구(Bip001_Weapon 밑 fire_01) 없음 — 건너뜀";

            var character = root.GetComponent<Character>();
            WeaponTypeData data = character != null && character.Data != null && character.Data.Weapon != null ? character.Data.Weapon.Type : null;
            if (data == null) return $"{key}: CharacterData → 고유 무기 → 종류 중 비어 있는 곳이 있음 — 건너뜀";

            var weapon = root.GetComponent<CharacterWeapon>();
            if (weapon == null) weapon = root.AddComponent<CharacterWeapon>();
            var so = new SerializedObject(weapon);
            so.FindProperty("_aimRig").objectReferenceValue = root.GetComponent<CharacterAimRig>();
            so.FindProperty("_muzzle").objectReferenceValue = muzzle;
            so.ApplyModifiedPropertiesWithoutUndo();

            var cso = new SerializedObject(character);
            cso.FindProperty("_weapon").objectReferenceValue = weapon;
            cso.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return $"{key}: {character.Data.Weapon.name} → {data.Type} · {data.FireInterval:F2}s{(data.SemiAuto ? " 단발" : "")} · 소리 {data.ShotSounds?.Count ?? 0}개";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static bool HasAncestor(Transform t, string name)
    {
        for (Transform p = t.parent; p != null; p = p.parent)
            if (p.name == name) return true;
        return false;
    }

    static WeaponTypeData LoadOrCreateType(WeaponType type, GameObject tracer)
    {
        if (!AssetDatabase.IsValidFolder(DataFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(DataFolder).Replace('\\', '/'), Path.GetFileName(DataFolder));

        string path = $"{DataFolder}/WeaponType_{type}.asset";
        var data = AssetDatabase.LoadAssetAtPath<WeaponTypeData>(path);
        bool created = data == null;
        if (created)
        {
            data = ScriptableObject.CreateInstance<WeaponTypeData>();
            AssetDatabase.CreateAsset(data, path);
        }

        // 필드가 감춰져 있어서(읽기 전용) SerializedObject로 쓴다
        var so = new SerializedObject(data);
        if (created)
        {
            Preset p = Presets[type];
            so.FindProperty("_type").enumValueIndex = (int)type;
            so.FindProperty("_fireInterval").floatValue = p.Interval;
            so.FindProperty("_semiAuto").boolValue = p.Semi;
            so.FindProperty("_pellets").intValue = p.Pellets;
            so.FindProperty("_spread").floatValue = p.Spread;
            so.FindProperty("_aimSpread").floatValue = p.AimSpread;
            so.FindProperty("_range").floatValue = p.Range;
            so.FindProperty("_fxScale").floatValue = p.FxScale;
            so.FindProperty("_tracerSpeed").floatValue = p.TracerSpeed;
            so.FindProperty("_tracerLength").floatValue = p.TracerLength;
            so.FindProperty("_tracerWidth").floatValue = p.TracerWidth;
            SerializedProperty sounds = so.FindProperty("_shotSounds");
            sounds.arraySize = p.Sounds.Length;
            for (int i = 0; i < p.Sounds.Length; i++)
                sounds.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(p.Sounds[i]);
            so.FindProperty("_lastShotSound").objectReferenceValue = p.Last != null ? AssetDatabase.LoadAssetAtPath<AudioClip>(p.Last) : null;
            so.FindProperty("_shotVolume").floatValue = p.Volume;
        }

        // 이펙트 연결은 비어 있을 때만 채운다 (다른 이펙트로 바꿔 끼운 건 그대로)
        FillIfEmpty(so, "_muzzleFx", AssetDatabase.LoadAssetAtPath<GameObject>(MuzzlePrefabPath));
        FillIfEmpty(so, "_hitFx", AssetDatabase.LoadAssetAtPath<GameObject>(HitPrefabPath));
        FillIfEmpty(so, "_tracerFx", tracer);
        so.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    static void FillIfEmpty(SerializedObject so, string field, Object value)
    {
        SerializedProperty prop = so.FindProperty(field);
        if (prop.objectReferenceValue == null) prop.objectReferenceValue = value;
    }

    // 탄 궤적 재질 + 프리팹. 있으면 그대로 쓴다
    static GameObject BuildTracer()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(TracerMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("OperationKivotos/FX/Particle"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexturePath));
            material.SetFloat("_Additive", 1f);
            material.SetFloat("_Intensity", 1f);
            material.SetFloat("_UseCustomData", 0f);   // LineRenderer는 파티클 Custom1이 없다
            AssetDatabase.CreateAsset(material, TracerMaterialPath);
        }

        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(TracerPrefabPath);
        if (existing != null) return existing;

        var go = new GameObject("FX_Tracer_Basic");
        try
        {
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;   // 글로우 하나를 선 길이로 늘림 → 양 끝이 부드러운 빛 막대
            line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            go.AddComponent<Poolable>();
            go.AddComponent<BulletTracer>();
            return PrefabUtility.SaveAsPrefabAsset(go, TracerPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
