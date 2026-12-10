using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 조준 IK 준비 — 12-10 아리스 시범 → 같은 날 인게임 12명 전부 (캐릭터_InGame 프리팹마다)
//  1. 컨트롤러: MoveSpeed 파라미터(기본 1) + Move 상태 재생 속도에 연결 → 조준 중 뒷걸음 = −1로 거꾸로 재생
//     (AimLayerBuilder를 다시 돌리면 Move 연결이 풀린다 → 그 뒤엔 이것도 다시 돌릴 것)
//     + 세리카 · OwnLegs 말고 전원 AimLegs 동기화 레이어(조준 중 세리카 Move의 다리, LegsDonor)
//  2. AimProfile 굽기: Attack_Ing 첫 프레임(= 겨눈 자세)에서 Spine · 가슴 · 총 · 양손 · 팔꿈치 · 액세서리 자리를 숫자로
//     + 총을 안 쥔 손 찾기(→ 그 팔을 상체 마스크에서 뺌) + 골반에 붙은 위쪽 보조 뼈 찾기(→ 하체 비틀기를 안 따라가게)
//     이미 있으면 구운 값만 덮고 보정 값(Tuning)은 그대로 둔다 → 캐릭터별로 맞춘 값이 다시 돌려도 안 날아감
//  2-1. 사격(12-10): 반동 크기 · 돌아오는 시간(BakeRecoil). 옛 Aim_Stand 상태는 지운다(서서 쏠 때도 Idle). 공속 · 탄 · 소리는 WeaponBuilder
//  3. 프리팹: CharacterAimRig 붙이고 뼈 · 프로필 연결 → Character._aimRig 연결, CharacterAimPose는 끈다(지우지 않음 = 되돌리기 쉽게)
//  전제: AimLayerBuilder가 먼저 돌아 UpperBody 레이어가 있어야 한다 (손가락 · 쇄골을 사격 자세로 깔아 줌)
//  여러 번 돌려도 같은 결과
public static class AimRigBuilder
{
    const string PrefabRoot = "Assets/Resources_moved/Prefabs/Characters";
    const string ProfileFolder = "Assets/Resources_moved/Data/Aim";
    const string MoveSpeedParam = "MoveSpeed";
    const string MaskFolder = "Assets/Resources/AnimationControllers/InGameCharacterController/Masks";
    const float FreeHandDistance = 0.4f;   // 사격 자세에서 총과 이만큼 떨어진 손 = 총을 안 쥔 손 (12명 중 최대 28cm, 토키 가방 손 56cm)
    const string LegsLayer = "AimLegs";
    const string AimStandState = "Aim_Stand";
    const int RecoilFrames = 3;              // 발사 뒤 이 프레임 안의 최대 = 한 발 반동 (그 뒤는 장전 · 총 내리기가 섞임)
    const int ReturnFrames = 10;             // 반동이 절반으로 돌아오는 걸 찾는 최대 프레임
    const float MinRecoilBack = 0.02f;       // 원작에 총 반동이 거의 없는 클립(아리스 레일건 0cm)도 쏜 티는 나게
    const float MinRecoilPitch = 3f;

    // 조준하며 걸을 때 모두 이 캐릭터의 Move 다리를 쓴다 (본인은 자기 클립 그대로)
    //  12-10 유저: 아스나 보폭이 좁아(30cm, 다리의 95%) 옆걸음이 종종걸음 → 조준 걷기 하체를 세리카(36cm, 113%)로 통일
    //  12명 모두 Bip001 · 커브 경로 bone_root/Bip001/... 같음
    //  Bip001(몸 높이)까지 빌려야 발이 땅에 맞는다: 발 최저 높이 차 −1.4 ~ +3.1cm (Bip001을 빼면 −11cm까지 묻힘, 12-10 측정)
    const string LegsDonor = "Serika";
    // 세리카 다리 대신 자기 Move 다리를 쓰는 캐릭터 (12-10 유저: 아리스 · 노노미 · 아코는 자기 걸음이 낫다)
    static readonly HashSet<string> OwnLegs = new HashSet<string> { "Aris", "Nonomi", "Ako" };

    [MenuItem("Tools/Character/Build Aim Rigs")]
    public static string BuildAll()
    {
        var log = new System.Text.StringBuilder();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith("_InGame.prefab")) continue;
            log.AppendLine(Build(path));
        }

        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static string Build(string prefabPath)
    {
        string name = Path.GetFileNameWithoutExtension(prefabPath);
        string key = name.Replace("_InGame", "");
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Animator animator = root.GetComponentInChildren<Animator>(true);
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) return $"{key}: 컨트롤러 없음 — 건너뜀";

            Transform t = animator.transform;
            Transform pelvis = Find(t, "Bip001 Pelvis");
            Transform spine = Find(t, "Bip001 Spine");
            Transform gun = Find(t, "Bip001_Weapon");
            Transform rUpper = Find(t, "Bip001 R UpperArm"), rFore = Find(t, "Bip001 R Forearm"), rHand = Find(t, "Bip001 R Hand");
            Transform lUpper = Find(t, "Bip001 L UpperArm"), lFore = Find(t, "Bip001 L Forearm"), lHand = Find(t, "Bip001 L Hand");
            if (pelvis == null || spine == null || gun == null || rUpper == null || rFore == null || rHand == null
                || lUpper == null || lFore == null || lHand == null)
                return $"{key}: 뼈 못 찾음 — 건너뜀";

            Transform spine1 = Find(t, "Bip001 Spine1"), neck = Find(t, "Bip001 Neck"), head = Find(t, "Bip001 Head");
            if (spine1 == null || neck == null || head == null) return $"{key}: Spine1/Neck/Head 없음 — 건너뜀";

            var attached = new List<Transform>();
            Transform acc = Find(t, "bone_AccRoot");
            if (acc != null) attached.Add(acc);

            AnimationClip aimClip = FindState(controller, "Attack_Ing")?.motion as AnimationClip;
            AnimationClip idleClip = FindState(controller, "Idle")?.motion as AnimationClip;
            if (aimClip == null || idleClip == null) return $"{key}: Attack_Ing/Idle 클립 없음 — 건너뜀";
            if (controller.layers.Length < 2) return $"{key}: UpperBody 레이어 없음 — AimLayerBuilder 먼저";

            SetupMoveSpeed(controller);
            RemoveAimStand(controller);   // 동기화 레이어(AimLegs)를 다시 만들기 전에 — 지운 상태가 그 레이어 목록에 안 남게
            string borrowed = SetupBorrowedLegs(key, controller, t);
            AimProfile profile = LoadOrCreateProfile(key);
            List<string> twistKeep = Bake(prefabPath, profile, aimClip, idleClip, attached.Count > 0);
            FreeArmsInMask(key, profile);

            var rig = root.GetComponent<CharacterAimRig>();
            if (rig == null) rig = root.AddComponent<CharacterAimRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_motor").objectReferenceValue = root.GetComponent<CharacterMotor>();
            so.FindProperty("_profile").objectReferenceValue = profile;
            so.FindProperty("_pelvis").objectReferenceValue = pelvis;
            so.FindProperty("_spine").objectReferenceValue = spine;
            so.FindProperty("_spine1").objectReferenceValue = spine1;
            so.FindProperty("_neck").objectReferenceValue = neck;
            so.FindProperty("_head").objectReferenceValue = head;
            SerializedProperty keep = so.FindProperty("_twistKeep");
            keep.arraySize = twistKeep.Count;
            for (int i = 0; i < twistKeep.Count; i++) keep.GetArrayElementAtIndex(i).objectReferenceValue = Find(t, twistKeep[i]);
            so.FindProperty("_gun").objectReferenceValue = gun;
            SerializedProperty list = so.FindProperty("_attached");
            list.arraySize = attached.Count;
            for (int i = 0; i < attached.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = attached[i];
            so.FindProperty("_rightUpperArm").objectReferenceValue = rUpper;
            so.FindProperty("_rightForearm").objectReferenceValue = rFore;
            so.FindProperty("_rightHand").objectReferenceValue = rHand;
            so.FindProperty("_leftUpperArm").objectReferenceValue = lUpper;
            so.FindProperty("_leftForearm").objectReferenceValue = lFore;
            so.FindProperty("_leftHand").objectReferenceValue = lHand;
            so.FindProperty("_rightThigh").objectReferenceValue = Find(t, "Bip001 R Thigh");
            so.FindProperty("_rightCalf").objectReferenceValue = Find(t, "Bip001 R Calf");
            so.FindProperty("_rightFoot").objectReferenceValue = Find(t, "Bip001 R Foot");
            so.FindProperty("_leftThigh").objectReferenceValue = Find(t, "Bip001 L Thigh");
            so.FindProperty("_leftCalf").objectReferenceValue = Find(t, "Bip001 L Calf");
            so.FindProperty("_leftFoot").objectReferenceValue = Find(t, "Bip001 L Foot");
            so.ApplyModifiedPropertiesWithoutUndo();

            var aimPose = root.GetComponent<CharacterAimPose>();
            if (aimPose != null) aimPose.enabled = false;

            var character = root.GetComponent<Character>();
            if (character != null)
            {
                var cso = new SerializedObject(character);
                cso.FindProperty("_aimRig").objectReferenceValue = rig;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            string free = profile.RightHandFree ? " · 오른손 자유" : profile.LeftHandFree ? " · 왼손 자유" : "";
            string kept = twistKeep.Count > 0 ? $" · 상체 따라감={string.Join(",", twistKeep)}" : "";
            string fire = $" · 반동 {profile.RecoilBack * 100:F1}cm {profile.RecoilPitch:F0}° 복귀 {profile.RecoilReturn:F2}s";
            return $"{key}: 완료 · 액세서리={attached.Count}{free}{kept}{borrowed}{fire}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // 뒷걸음용 — Move 재생 속도 = MoveSpeed 파라미터 (기본 1 = 평소와 같음)
    static void SetupMoveSpeed(AnimatorController controller)
    {
        bool has = false;
        foreach (AnimatorControllerParameter parameter in controller.parameters)
            if (parameter.name == MoveSpeedParam) has = true;
        if (!has)
            controller.AddParameter(new AnimatorControllerParameter { name = MoveSpeedParam, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AnimatorState move = FindState(controller, "Move");
        if (move != null)
        {
            move.speedParameterActive = true;
            move.speedParameter = MoveSpeedParam;
            EditorUtility.SetDirty(move);
        }
        EditorUtility.SetDirty(controller);
    }

    // 다리 빌리기 = 베이스 레이어에 동기화된(Synced) 레이어 하나
    //  동기화 레이어는 베이스의 상태 · 전이 · 재생 속도(MoveSpeed = 뒷걸음)를 그대로 따르고 "모션만" 바꿔 낄 수 있다
    //  → Move 상태만 빌린 클립으로 바꿔 끼고, 마스크는 Bip001 · 골반 · 다리. 나머지 상태는 자기 클립 그대로라 켜져 있어도 차이 없음
    //  타이밍은 베이스를 따른다(syncedLayerAffectsTiming = false) → 빌린 클립이 자기 Move 길이에 맞춰 늘거나 줄어 같은 위상으로 돈다
    //  weight는 CharacterAimRig가 조준 세기로 → 평소 걷기는 자기 다리
    //  여러 번 돌려도 같은 결과 (있던 레이어는 지우고 다시 만듦, 빌려주는 본인 · OwnLegs는 지우기만)
    static string SetupBorrowedLegs(string key, AnimatorController controller, Transform animatorRoot)
    {
        for (int i = controller.layers.Length - 1; i >= 0; i--)
            if (controller.layers[i].name == LegsLayer) controller.RemoveLayer(i);
        string donor = LegsDonor;
        if (key == donor || OwnLegs.Contains(key)) return "";

        AnimationClip donorClip = null;
        foreach (string guid in AssetDatabase.FindAssets($"{donor}_InGame t:Prefab", new[] { PrefabRoot }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var donorController = prefab.GetComponentInChildren<Animator>(true)?.runtimeAnimatorController as AnimatorController;
            if (donorController != null) donorClip = FindState(donorController, "Move")?.motion as AnimationClip;
        }
        AnimatorState move = FindState(controller, "Move");
        if (donorClip == null || move == null) return $" · 다리 빌리기 실패({donor} Move 없음)";

        controller.AddLayer(LegsLayer);
        AnimatorControllerLayer[] layers = controller.layers;
        int index = layers.Length - 1;
        layers[index].syncedLayerIndex = 0;
        layers[index].syncedLayerAffectsTiming = false;
        layers[index].avatarMask = BuildLegsMask(key, animatorRoot);
        layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[index].defaultWeight = 0f;
        layers[index].SetOverrideMotion(move, donorClip);
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        return $" · 조준 다리={donor}({donorClip.name})";
    }

    // Bip001(몸 높이 · 흔들림) · 골반 · 양다리(허벅지 아래 전부). 치마 등 골반의 다른 자식은 자기 클립 그대로
    static AvatarMask BuildLegsMask(string key, Transform animatorRoot)
    {
        Transform[] all = animatorRoot.GetComponentsInChildren<Transform>(true);
        var mask = new AvatarMask { transformCount = all.Length };
        for (int i = 0; i < all.Length; i++)
        {
            mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(all[i], animatorRoot));
            mask.SetTransformActive(i, IsLegBone(all[i]));
        }

        string path = $"{MaskFolder}/{key}_AimLegs.mask";
        var existing = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mask, path);
            return mask;
        }
        EditorUtility.CopySerialized(mask, existing);
        Object.DestroyImmediate(mask);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static bool IsLegBone(Transform bone)
    {
        if (bone.name == "Bip001" || bone.name == "Bip001 Pelvis") return true;
        for (Transform t = bone; t != null; t = t.parent)
            if (t.name == "Bip001 L Thigh" || t.name == "Bip001 R Thigh") return true;
        return false;
    }

    static AimProfile LoadOrCreateProfile(string key)
    {
        string path = $"{ProfileFolder}/{key}_AimProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<AimProfile>(path);
        if (profile != null) return profile;

        if (!AssetDatabase.IsValidFolder("Assets/Resources_moved/Data"))
            AssetDatabase.CreateFolder("Assets/Resources_moved", "Data");
        if (!AssetDatabase.IsValidFolder(ProfileFolder))
            AssetDatabase.CreateFolder("Assets/Resources_moved/Data", "Aim");

        profile = ScriptableObject.CreateInstance<AimProfile>();
        AssetDatabase.CreateAsset(profile, path);
        return profile;
    }

    // 겨눈 자세를 복제본에 샘플링해서 읽고 버린다 (프리팹 자세는 안 건드림)
    //  Spine · Spine1 · 총 = Animator 루트 기준 / 손 · 액세서리 = 총 기준 (총이 어디로 가든 같은 자리를 쥐게) / 팔꿈치 = Spine1 기준
    //  얼굴 정면 = Idle 첫 프레임에서 루트 정면을 머리 뼈 기준으로 (사격 자세는 캐릭터마다 고개를 돌리고 있어서)
    //  돌려주는 값 = 골반에 붙었지만 상체를 따라갈 보조 뼈 이름 = 이름에 Wing · Tail · Ribbon (히나 날개 · 토키 꼬리 · 토키 뒤 리본 — 옆으로 걸을 때 앞으로 돌아 나오지 않게)
    //   높이로 고르면 사격 자세에서 치마가 들린 캐릭터(세리카)가 잘못 걸리고, 날개 끝은 가슴 높이와 비슷해서 기준이 흔들림 → 이름으로
    static List<string> Bake(string prefabPath, AimProfile profile, AnimationClip aimClip, AnimationClip idleClip, bool hasAccessory)
    {
        GameObject copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
        try
        {
            Animator animator = copy.GetComponentInChildren<Animator>(true);
            Transform t = animator.transform;
            Transform pelvis = Find(t, "Bip001 Pelvis");
            Transform spine = Find(t, "Bip001 Spine"), spine1 = Find(t, "Bip001 Spine1"), head = Find(t, "Bip001 Head");
            Transform gun = Find(t, "Bip001_Weapon");
            Transform rFore = Find(t, "Bip001 R Forearm"), rHand = Find(t, "Bip001 R Hand");
            Transform lFore = Find(t, "Bip001 L Forearm"), lHand = Find(t, "Bip001 L Hand");

            idleClip.SampleAnimation(animator.gameObject, 0f);
            profile.HeadForward = Quaternion.Inverse(head.rotation) * t.forward;

            aimClip.SampleAnimation(animator.gameObject, 0f);
            Quaternion toRoot = Quaternion.Inverse(t.rotation);
            Quaternion toGun = Quaternion.Inverse(gun.rotation);
            Quaternion toChest = Quaternion.Inverse(spine1.rotation);

            profile.SpineRotation = toRoot * spine.rotation;
            profile.Spine1Rotation = toRoot * spine1.rotation;
            profile.GunPosition = toRoot * (gun.position - spine.position);
            profile.GunRotation = toRoot * gun.rotation;
            profile.RightHandPosition = toGun * (rHand.position - gun.position);
            profile.RightHandRotation = toGun * rHand.rotation;
            profile.LeftHandPosition = toGun * (lHand.position - gun.position);
            profile.LeftHandRotation = toGun * lHand.rotation;
            profile.RightElbowPosition = toChest * (rFore.position - spine1.position);
            profile.LeftElbowPosition = toChest * (lFore.position - spine1.position);
            profile.RightHandFree = (rHand.position - gun.position).magnitude > FreeHandDistance;
            profile.LeftHandFree = (lHand.position - gun.position).magnitude > FreeHandDistance;

            Transform acc = hasAccessory ? Find(t, "bone_AccRoot") : null;
            profile.AttachedPositions = acc != null ? new[] { toGun * (acc.position - gun.position) } : new Vector3[0];
            profile.AttachedRotations = acc != null ? new[] { toGun * acc.rotation } : new Quaternion[0];
            BakeRecoil(profile, animator.gameObject, t, gun, aimClip);
            EditorUtility.SetDirty(profile);

            var keep = new List<string>();
            foreach (Transform child in pelvis)
            {
                if (child.name.StartsWith("Bip001")) continue;
                if (child.name.Contains("Wing") || child.name.Contains("Tail") || child.name.Contains("Ribbon")) keep.Add(child.name);
            }
            return keep;
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    // 한 발 반동 = 원작 Attack_Ing의 발사 표시(AbilityBeat 이벤트)마다 재서 평균
    //  기준 = 발사 한 프레임 전 총 자세 (루트 기준). 발사 뒤 RecoilFrames(3프레임 ≈ 0.1초) 안의 최대 뒤로 밀림 · 총구 들림
    //   3프레임만 보는 이유: 그 뒤는 반동이 아니라 다음 동작이 섞인다 (12-10 측정: 카린 8프레임 창 41° → 3프레임 32°, 토키 24° → 11°)
    //  총구 방향 = 0프레임에서 루트 정면과 가장 가까운 총 로컬 축 (노노미만 y축, 나머지 z축)
    //  돌아오는 시간 = 최대에서 절반 아래로 떨어지기까지(반감 시간) / ln2 = 지수 감쇠 시간 상수 (CharacterAimRig가 그대로 씀)
    static void BakeRecoil(AimProfile profile, GameObject animated, Transform t, Transform gun, AnimationClip aimClip)
    {
        float frame = 1f / aimClip.frameRate;
        aimClip.SampleAnimation(animated, 0f);
        Vector3 muzzleAxis = Vector3.forward;
        float best = -2f;
        foreach (Vector3 axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            float d = Vector3.Dot(gun.rotation * axis, t.forward);
            if (d > best) { best = d; muzzleAxis = axis; }
        }

        float sumBack = 0f, sumPitch = 0f, sumReturn = 0f;
        int count = 0, returnCount = 0;
        foreach (AnimationEvent e in AnimationUtility.GetAnimationEvents(aimClip))
        {
            if (e.functionName != "AbilityBeat") continue;
            aimClip.SampleAnimation(animated, Mathf.Max(0f, e.time - frame));
            Vector3 basePosition = t.InverseTransformPoint(gun.position);
            float basePitch = MuzzleUp(t, gun, muzzleAxis);

            float back = 0f, pitch = 0f;
            int peak = 0;
            for (int k = 1; k <= RecoilFrames; k++)
            {
                aimClip.SampleAnimation(animated, Mathf.Min(aimClip.length, e.time + k * frame));
                float b = -(t.InverseTransformPoint(gun.position) - basePosition).z;
                float u = MuzzleUp(t, gun, muzzleAxis) - basePitch;
                if (b + u * 0.01f > back + pitch * 0.01f) peak = k;   // 1° ≈ 1cm로 쳐서 가장 크게 튄 프레임
                back = Mathf.Max(back, b);
                pitch = Mathf.Max(pitch, u);
            }
            sumBack += back;
            sumPitch += pitch;
            count++;

            for (int k = peak + 1; k <= peak + ReturnFrames && peak > 0; k++)
            {
                aimClip.SampleAnimation(animated, Mathf.Min(aimClip.length, e.time + k * frame));
                float b = -(t.InverseTransformPoint(gun.position) - basePosition).z;
                float u = MuzzleUp(t, gun, muzzleAxis) - basePitch;
                if (b > back * 0.5f || u > pitch * 0.5f) continue;
                sumReturn += (k - peak) * frame / Mathf.Log(2f);
                returnCount++;
                break;
            }
        }

        profile.RecoilBack = Mathf.Max(MinRecoilBack, count > 0 ? sumBack / count : 0f);
        profile.RecoilPitch = Mathf.Max(MinRecoilPitch, count > 0 ? sumPitch / count : 0f);
        profile.RecoilReturn = Mathf.Clamp(returnCount > 0 ? sumReturn / returnCount : 0.12f, 0.04f, 0.4f);
    }

    // 총구가 수평에서 위로 든 각도 (도)
    static float MuzzleUp(Transform t, Transform gun, Vector3 muzzleAxis)
    {
        Vector3 muzzle = t.InverseTransformDirection(gun.rotation * muzzleAxis);
        return Mathf.Asin(Mathf.Clamp(muzzle.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    // 옛 Aim_Stand 상태(서서 쏠 때 사격 자세 첫 프레임에 멈춤) 지우기
    //  12-10 유저: 서서 쏠 때도 Idle로 숨 쉬게 → CharacterAnimator가 더 이상 안 씀. 다시 돌리면 남아 있던 상태가 정리된다
    static void RemoveAimStand(AnimatorController controller)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = FindState(controller, AimStandState);
        if (state == null) return;
        machine.RemoveState(state);
        EditorUtility.SetDirty(controller);
    }

    // 총을 안 쥔 손의 팔(쇄골부터)을 상체 마스크에서 뺀다 → Idle · Move대로 흔들림
    //  마스크는 AimLayerBuilder가 만든다. 그걸 다시 돌리면 팔이 돌아오므로 이것도 다시 돌릴 것
    static void FreeArmsInMask(string key, AimProfile profile)
    {
        if (!profile.RightHandFree && !profile.LeftHandFree) return;
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>($"{MaskFolder}/{key}_UpperBody.mask");
        if (mask == null) return;

        for (int i = 0; i < mask.transformCount; i++)
        {
            string path = mask.GetTransformPath(i);
            if ((profile.RightHandFree && path.Contains("Bip001 R Clavicle")) || (profile.LeftHandFree && path.Contains("Bip001 L Clavicle")))
                mask.SetTransformActive(i, false);
        }
        EditorUtility.SetDirty(mask);
    }

    static AnimatorState FindState(AnimatorController controller, string stateName)
    {
        foreach (var child in controller.layers[0].stateMachine.states)
            if (child.state.name == stateName) return child.state;
        return null;
    }

    static Transform Find(Transform root, string boneName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }
}
