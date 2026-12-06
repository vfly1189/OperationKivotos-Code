using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

// 씬 전환 담당 — 전환에 관한 결정은 전부 여기 한 곳에서 한다.
//  (커버 켜고 끄기 · 스코프 회전 · Additive 로드 · 활성 씬 지정 · "준비해" 호출)
public class SceneTransition
{
    // 에디터(BootPlayModeSetup)가 "재생 직전 열린 씬 GUID"를 적어 두는 자리.
    //  에디터 코드와 런타임 코드가 같은 문자열을 써야 해서 여기 상수로 둔다.
    public const string EditorStartSceneKey = "OperationKivotos.EditorStartSceneGuid";

    const string SceneTableAddress = "SceneTable";   // SceneTable 에셋의 Addressable 주소

    readonly TransitionCover _cover;
    SceneTable _table;

    SceneInstance _currentInstance;   // 지금 올라와 있는 콘텐츠 씬 (언로드 때 돌려줌)
    BaseScene _currentScene;          // 그 씬의 대표 컴포넌트 (없을 수도 있음)
    bool _isChanging;                 // 전환 중 또 전환 요청이 오면 막기

    public BaseScene CurrentScene => _currentScene;   // ESC 훅(OnBack)을 부를 대상. 전환 중 · 부팅 전에는 null일 수 있음
    public bool IsChanging => _isChanging;            // 전환 중엔 ESC를 무시하려고

    public SceneTransition(TransitionCover cover)
    {
        _cover = cover;
    }

    // 부팅 ②단계: Global 스코프로 SceneTable 로드.
    //  Managers가 이걸 await 한 다음에야 전환을 부른다 → "표가 없는데 전환" 경합이 구조적으로 없음.
    public async UniTask InitAsync(CancellationToken token)
    {
        _table = await Managers.Resource.LoadAsync<SceneTable>(SceneTableAddress, ResourceScopeType.Global, token);
        if (_table == null) GameLog.LogError("Table 없음");
    }

    // 부팅 ③단계: 처음 갈 씬 고르기.
    //  에디터 = 재생 직전 열려 있던 씬 (표에 있으면) / 빌드 또는 못 찾음 = _table.FirstScene
    //  UnityEditor는 #if 안에서만 쓴다 — 밖에서 쓰면 빌드가 깨짐
    public SceneId ResolveBootTarget()
    {
#if UNITY_EDITOR
        string guid = UnityEditor.SessionState.GetString(EditorStartSceneKey, "");
        if (_table.TryFindByGuid(guid, out SceneId id)) return id;
#endif
        return _table.FirstScene;
    }

    // 전환 흐름 (설계 문서 4번 ①~⑦)
    //  ① 커버 켬 → ② 이전 씬 정리 → ③ 빈 시점 → ④ 다음 씬 로드 · 활성 씬 지정
    //  → ⑤ PrepareAsync("준비해") · HUD 등록 → ⑥ 커버 끔 → ⑦ OnSceneShown
    //  진행률 바 = 씬 로드 0~50% + PrepareAsync 50~100% (언로드는 안 셈)
    public async UniTask ChangeSceneAsync(SceneId target, CancellationToken token)
    {
        if (_isChanging)
        {
            GameLog.LogError("이미 씬 전환 시도 중인데 또 시도");
            return;
        }

        if (!_table.TryGet(target, out AssetReference nextScene))
        {
            GameLog.LogError("없는 씬 로드 시도");
            return;
        }

        _isChanging = true;
        try
        {
            // ①
            _cover.Show();

            // 각 단계의 0~1을 바의 자기 구간으로 바꿔 넣는다.
            //  Progress.Create(UniTask) = Report 즉시 그 자리에서 콜백 (System.Progress<T>는 다음 프레임으로 미루고 할당도 함)
            IProgress<float> loadProgress = Progress.Create<float>(p => _cover.SetProgress(p * 0.5f));
            IProgress<float> prepareProgress = Progress.Create<float>(p => _cover.SetProgress(0.5f + p * 0.5f));

            // ② 이전 씬 정리 (처음 부팅 때는 이전 씬이 없다)
            if (_currentInstance.Scene.IsValid())
            {
                Managers.Resource.RecallAllSpawned();   // 맨 앞: 모든 스코프의 나가 있는 것 회수 (문서 5-1)
                Managers.UI.ClearScene();               // 창 전부 닫기 · HUD 해제. 화면 인스턴스가 스코프 소속이라 ResetSceneScope보다 앞
                _currentScene?.Clear();
                Managers.Resource.ResetSceneScope();
                await Managers.Resource.UnloadSceneAsync(_currentInstance);
            }

            // ③ 빈 시점 = ②와 ④ 사이. 여기서는 아무것도 안 함

            // ④ 활성 씬 지정을 빼먹으면 조명 · 새 오브젝트가 Boot로 간다
            _currentInstance = await Managers.Resource.LoadSceneAsync(nextScene, loadProgress);
            SceneManager.SetActiveScene(_currentInstance.Scene);

            // ⑤
            _currentScene = FindBaseScene(_currentInstance.Scene);
            if (_currentScene == null)
            {
                GameLog.LogWarning("씬은 로드됐는데 BaseScene이 없음");
                _cover.SetProgress(1f);   // 준비할 게 없음 = 준비 끝
            }
            else
            {
                await _currentScene.PrepareAsync(prepareProgress, token);
                // Prepare 뒤 = HUD가 쓸 데이터가 준비된 다음. 커버 끄기 전 = 화면에 보이기 전
                Managers.UI.RegisterScene(_currentScene.HudCanvas, _currentScene.SceneScreens);
            }

            // ⑥
            await _cover.HideAsync(token);

            // ⑦ 보이기 시작 — 커버가 다 걷힌 뒤에 (소리 · 연출은 여기부터)
            if (_currentScene != null) _currentScene.OnSceneShown();
        }
        finally
        {
            _isChanging = false;
        }
    }

    // 씬의 루트 오브젝트들에서 BaseScene을 찾는다.
    //  FindAnyObjectByType은 Boot 포함 모든 씬을 훑으니 쓰지 않는다 — 방금 올린 씬 안에서만 찾는다.
    static BaseScene FindBaseScene(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.TryGetComponent(out BaseScene baseScene)) return baseScene;
        }
        return null;
    }
}
