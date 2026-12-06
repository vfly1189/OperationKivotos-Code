using UnityEditor;
using UnityEditor.SceneManagement;

// 에디터 진입 (b) — 재생은 항상 Boot부터 (설계 문서 6번).
//  1. playModeStartScene을 Boot로 고정 → 어떤 씬을 열어 두고 재생해도 Boot가 로드된다.
//  2. 재생 직전 열려 있던 씬의 GUID를 SessionState에 적어 둔다
//     → 런타임의 SceneTransition.ResolveBootTarget이 읽어서 그 씬으로 정상 전환.
//
//  [InitializeOnLoad] = 에디터가 켜질 때 · 스크립트 컴파일(도메인 리로드) 때마다 static 생성자를 실행.
//  SessionState = 에디터를 끌 때까지만 남는 저장소 (EditorPrefs와 달리 디스크에 영구 저장 안 함).
[InitializeOnLoad]
static class BootPlayModeSetup
{
    const string BootScenePath = "Assets/Scenes/Boot.unity";

    static BootPlayModeSetup()
    {
        SceneAsset boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootScenePath);
        if (boot == null)
        {
            GameLog.LogError($"[BootPlayModeSetup] 부팅 씬 없음: {BootScenePath}");
            return;
        }

        EditorSceneManager.playModeStartScene = boot;

        // 도메인 리로드 때 이벤트 구독도 같이 초기화되지만, 리로드를 끈 설정에서도 중복되지 않게 빼고 더한다.
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        // ExitingEditMode = 재생 버튼을 누른 직후, 아직 에디터의 씬이 그대로 열려 있는 순간
        if (state != PlayModeStateChange.ExitingEditMode) return;

        string path = EditorSceneManager.GetActiveScene().path;
        string guid = AssetDatabase.AssetPathToGUID(path);   // 저장 안 된 새 씬이면 "" → 표에서 못 찾음 → FirstScene

        // Boot 자체를 열고 재생하면 Boot의 GUID가 적힌다 → 표에 없으니 FirstScene으로 감 = 의도대로
        SessionState.SetString(SceneTransition.EditorStartSceneKey, guid);
    }
}
