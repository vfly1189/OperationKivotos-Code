using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 편집 씬 조명 = 켠 지역의 분위기(RegionLook) (2026-12-05)
//  편집 씬은 한 지역씩 띄우므로(다섯 지역 동시 = GPU 멈춤) 첫 번째로 켠 지역의 조명을 쓴다.
//  대상: 씬의 방향광(해) · LookSettings · 전역 볼륨 프로필. 전부 Undo로 되돌릴 수 있다.
//  ※ 볼륨 프로필은 에셋이라 다른 씬과 같이 쓰면 그 씬도 바뀐다 → World_Edit 전용 프로필을 쓴다.
public static class WorldLookSync
{
    public static RegionLook ApplyEditRegion(WorldRoot root)
    {
        if (root == null || root.World == null || root.EditRegions.Count == 0) return null;
        int index = root.EditRegions[0];
        if (index < 0 || index >= root.World.Regions.Count) return null;
        RegionLook look = root.World.Regions[index].Look;
        if (look == null) return null;

        Light sun = RenderSettings.sun != null ? RenderSettings.sun
            : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        LookSettings settings = Object.FindAnyObjectByType<LookSettings>();
        Volume volume = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal);
        VolumeProfile profile = volume != null ? volume.sharedProfile : null;

        if (sun != null) { Undo.RecordObject(sun, "지역 조명"); Undo.RecordObject(sun.transform, "지역 조명"); }
        if (settings != null) Undo.RecordObject(settings, "지역 조명");
        if (profile != null) Undo.RecordObjects(profile.components.Cast<Object>().Append(profile).ToArray(), "지역 조명");

        look.Apply(sun, settings, profile);

        if (sun != null) EditorUtility.SetDirty(sun);
        if (settings != null) EditorUtility.SetDirty(settings);
        if (profile != null) { EditorUtility.SetDirty(profile); foreach (var c in profile.components) EditorUtility.SetDirty(c); }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);   // 환경광(RenderSettings)은 씬에 저장됨
        return look;
    }
}
