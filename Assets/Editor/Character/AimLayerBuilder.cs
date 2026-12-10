using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// 조준 애니메이션 준비 — 인게임 캐릭터 12명에게 한 번에 (12-10, 조준 · 사격 중 정지)
//  캐릭터마다 하는 일
//   1. 상체 마스크 만들기 = Bip001 Spine 아래 몸 뼈 + Bip001_Weapon(총) + bone_AccRoot(방패 · 권총 등)
//      Spine 자기 자신 · 보조 뼈(머리카락 · 리본 · 헤일로 등 Bip001이 아닌 뼈)는 뺀다 → 기본 레이어(Idle · Move)를 따라 움직인다
//        Spine = CharacterAimPose가 직접 정하고, 기본 레이어의 Spine 흔들림을 읽어 상체 흔들림으로 쓴다
//        보조 뼈 = 머리 기준 로컬 값이라 상체가 사격 자세여도 원래 애니대로 흩날린다 (팔 비틀림 Twist · 입 Mouth는 몸 뼈 취급)
//      뼈 경로를 프리팹에서 직접 뽑는다 → 히나처럼 앞 경로가 다른 캐릭터도 같은 코드로 처리
//      (총이 손 뼈 자식이 아니라 Pelvis 옆에 따로 있어서, 총을 마스크에 안 넣으면 상체만 겨누고 총은 뛰는 자세에 남는다)
//   2. 컨트롤러에 UpperBody 레이어(Override, 위 마스크, 기본 weight 0) + Aim 상태 = Attack_Ing 첫 프레임에 멈춤(재생 속도 0)
//      Attack_Delay를 안 쓰는 이유 (12-10 측정): 호시노 · 카린 · 아리스 등은 Delay 중간에 총을 16~27° 내리거나
//      방패를 40° 가까이 돌린다. Attack_Ing 첫 프레임은 12명 전부 총이 정면 ±1° → "계속 겨눈 자세"로 쓸 수 있는 유일한 공통 프레임
//      사격 = 기본 레이어가 Attack_Ing를 전신으로 튼다(CharacterAnimator) — 이 레이어는 그동안 weight 0
//   3. 예전 하체 비틀기용 MoveDir 파라미터 · Move 재생 속도 연결은 지운다 (조준 중 이동 없음)
//   4. 프리팹에 CharacterAimPose를 붙이고 뼈 참조를 채운다 → Character._aimPose에도 연결
//  여러 번 돌려도 같은 결과 (기존 UpperBody 레이어는 지우고 다시 만든다)
public static class AimLayerBuilder
{
    const string PrefabRoot = "Assets/Resources_moved/Prefabs/Characters";
    const string MaskFolder = "Assets/Resources/AnimationControllers/InGameCharacterController/Masks";
    const string LayerName = "UpperBody";
    const string AimState = "Aim";
    const string MoveDirParam = "MoveDir";   // 지울 옛 파라미터

    [MenuItem("Tools/Character/Build Aim Layers")]
    public static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(MaskFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(MaskFolder).Replace('\\', '/'), Path.GetFileName(MaskFolder));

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
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Animator animator = root.GetComponentInChildren<Animator>(true);
            var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) return $"{name}: 컨트롤러 없음 — 건너뜀";

            Transform pelvis = Find(animator.transform, "Bip001 Pelvis");
            Transform spine = Find(animator.transform, "Bip001 Spine");
            Transform weapon = Find(animator.transform, "Bip001_Weapon");
            Transform acc = Find(animator.transform, "bone_AccRoot");
            if (pelvis == null || spine == null) return $"{name}: Pelvis/Spine 뼈 없음 — 건너뜀";

            var upperRoots = new List<Transform> { spine };
            var attached = new List<Transform>();
            if (weapon != null) { upperRoots.Add(weapon); attached.Add(weapon); }
            if (acc != null) { upperRoots.Add(acc); attached.Add(acc); }

            AvatarMask mask = BuildMask(name, animator.transform, upperRoots);
            AnimationClip aimClip = FindAimClip(controller);
            if (aimClip == null) return $"{name}: Attack_Ing 클립 없음 — 건너뜀";

            SetupController(controller, mask, aimClip);

            // 프리팹 부품
            var aimPose = root.GetComponent<CharacterAimPose>();
            if (aimPose == null) aimPose = root.AddComponent<CharacterAimPose>();
            var so = new SerializedObject(aimPose);
            so.FindProperty("_animator").objectReferenceValue = animator;
            so.FindProperty("_spine").objectReferenceValue = spine;
            SerializedProperty list = so.FindProperty("_attached");
            list.arraySize = attached.Count;
            for (int i = 0; i < attached.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = attached[i];
            BakeAimPose(prefabPath, aimClip, so, attached.Count);
            so.ApplyModifiedPropertiesWithoutUndo();

            var character = root.GetComponent<Character>();
            if (character != null)
            {
                var cso = new SerializedObject(character);
                cso.FindProperty("_aimPose").objectReferenceValue = aimPose;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return $"{name}: 마스크 뼈 {CountActive(mask)}/{mask.transformCount} · Aim={aimClip.name} · 총={(weapon != null)} · 액세서리={(acc != null)}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // 모든 뼈 경로를 넣고, 상체 뿌리들 아래만 켠다 (Generic 리그 = 부위 대신 뼈 경로로 고르는 마스크)
    static AvatarMask BuildMask(string name, Transform animatorRoot, List<Transform> upperRoots)
    {
        Transform[] all = animatorRoot.GetComponentsInChildren<Transform>(true);
        var mask = new AvatarMask();
        mask.transformCount = all.Length;
        for (int i = 0; i < all.Length; i++)
        {
            mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(all[i], animatorRoot));
            mask.SetTransformActive(i, IsUpperBodyBone(all[i], upperRoots));
        }

        string key = name.Replace("_InGame", "");
        string maskPath = $"{MaskFolder}/{key}_UpperBody.mask";
        var existing = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mask, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        AssetDatabase.CreateAsset(mask, maskPath);
        return mask;
    }

    static void SetupController(AnimatorController controller, AvatarMask mask, AnimationClip aimClip)
    {
        // 옛 뒷걸음 파라미터 지우기
        foreach (var child in controller.layers[0].stateMachine.states)
        {
            if (child.state.name != "Move" || !child.state.speedParameterActive) continue;
            child.state.speedParameterActive = false;
            child.state.speedParameter = "";
            EditorUtility.SetDirty(child.state);
        }
        AnimatorControllerParameter[] parameters = controller.parameters;
        for (int i = parameters.Length - 1; i >= 0; i--)
            if (parameters[i].name == MoveDirParam) controller.RemoveParameter(i);

        // UpperBody 레이어 다시 만들기
        for (int i = controller.layers.Length - 1; i >= 0; i--)
            if (controller.layers[i].name == LayerName) controller.RemoveLayer(i);

        controller.AddLayer(LayerName);
        AnimatorControllerLayer[] layers = controller.layers;
        int index = layers.Length - 1;
        layers[index].avatarMask = mask;
        layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[index].defaultWeight = 0f;
        controller.layers = layers;

        AnimatorState aim = controller.layers[index].stateMachine.AddState(AimState);
        aim.motion = aimClip;
        aim.speed = 0f;   // 첫 프레임에 멈춤 = 겨눈 자세 유지
        controller.layers[index].stateMachine.defaultState = aim;
        EditorUtility.SetDirty(controller);
    }

    // 겨눈 자세(Attack_Ing 첫 프레임)를 숫자로 구워 둔다 — 런타임에서 척추 · 총 · 액세서리를 "캐릭터 기준"으로 고정하는 데 씀
    //  왜: 상체 레이어는 척추를 골반 기준(로컬)으로 덮어쓴다. 그런데 Move의 골반은 사격 자세 골반과 최대 80° 다르다(12-10 측정, 히나)
    //      → 달리는 골반 위에 사격 척추를 얹으면 상체가 통째로 틀어지고, 골반을 안 따르는 총 · 방패와 어긋난다
    //  - 척추: Animator 루트 기준 회전 / 총 · 액세서리: 척추 기준 위치 · 회전
    //  - 프리팹 자체 자세를 건드리지 않게 복제본에 샘플링하고 버린다
    static void BakeAimPose(string prefabPath, AnimationClip aimClip, SerializedObject so, int attachedCount)
    {
        GameObject copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
        try
        {
            Animator animator = copy.GetComponentInChildren<Animator>(true);
            Transform spine = Find(animator.transform, "Bip001 Spine");
            aimClip.SampleAnimation(animator.gameObject, 0f);

            Quaternion toRoot = Quaternion.Inverse(animator.transform.rotation);
            so.FindProperty("_aimSpineRotation").quaternionValue = toRoot * spine.rotation;

            SerializedProperty names = so.FindProperty("_attached");
            SerializedProperty positions = so.FindProperty("_aimAttachedPositions");
            SerializedProperty rotations = so.FindProperty("_aimAttachedRotations");
            positions.arraySize = attachedCount;
            rotations.arraySize = attachedCount;
            Quaternion toSpine = Quaternion.Inverse(spine.rotation);
            for (int i = 0; i < attachedCount; i++)
            {
                string boneName = ((Transform)names.GetArrayElementAtIndex(i).objectReferenceValue).name;
                Transform t = Find(animator.transform, boneName);
                positions.GetArrayElementAtIndex(i).vector3Value = toSpine * (t.position - spine.position);
                rotations.GetArrayElementAtIndex(i).quaternionValue = toSpine * t.rotation;
            }
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    // 기본 레이어 Attack_Ing 상태의 클립 (겨눈 자세 = 이 클립의 첫 프레임)
    static AnimationClip FindAimClip(AnimatorController controller)
    {
        foreach (var child in controller.layers[0].stateMachine.states)
            if (child.state.name == "Attack_Ing" && child.state.motion is AnimationClip clip) return clip;
        return null;
    }

    static Transform Find(Transform root, string boneName)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    // upperRoots[0] = Spine. 총 · 액세서리 뿌리 아래는 전부 상체, Spine 아래는 몸 뼈만
    static bool IsUpperBodyBone(Transform t, List<Transform> upperRoots)
    {
        Transform spine = upperRoots[0];
        for (int i = 1; i < upperRoots.Count; i++)
            if (IsUnder(t, upperRoots[i])) return true;

        if (t == spine || !IsUnder(t, spine)) return false;
        return t.name.StartsWith("Bip001") || t.name.Contains("Twist") || t.name.Contains("Mouth");
    }

    static bool IsUnder(Transform t, Transform root)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p == root) return true;
        return false;
    }

    static bool IsUnder(Transform t, List<Transform> roots)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (roots.Contains(p)) return true;
        return false;
    }

    static int CountActive(AvatarMask mask)
    {
        int n = 0;
        for (int i = 0; i < mask.transformCount; i++) if (mask.GetTransformActive(i)) n++;
        return n;
    }
}
