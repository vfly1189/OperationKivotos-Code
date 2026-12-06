using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 리소스 수명 단위. 순서 = 수명이 긴 것부터 (설계 문서 3번)
public enum ResourceScopeType
{
    Global,   // 부팅 → 게임 종료. 절대 닫지 않음
    Scene,    // 콘텐츠 씬 진입 → 다음 전환
    Party,    // [출전] → Start 복귀 또는 재편성. 여닫는 쪽 = Party(게임 쪽). Boot 씬에 산다
    Popup,    // 첫 Destroy 정책 화면 열림 → 마지막 것 닫힘 (UIManager가 연다 · 닫는다)
}

// 모든 리소스 로드 · 생성 · 회수의 입구 (설계 문서 0번 원칙 1).
//  실제 refCount 장부는 ResourceRegistry, 소유 기록은 ResourceScope가 한다.
//  이 클래스는 "어느 스코프에 올릴지"만 고르는 얇은 층.
public class ResourceManager
{
    ResourceRegistry _registry;
    Scene _bootScene;   // Global · Party · Popup 스코프의 풀 루트를 둘 씬 (문서 5-1 · 4번)
    readonly Dictionary<ResourceScopeType, ResourceScope> _scopes = new Dictionary<ResourceScopeType, ResourceScope>();

    // 부팅 ①단계. LoadAsync보다 반드시 먼저 불려야 한다.
    //  Global은 풀 루트를 Boot 씬에, Scene은 "그때의 활성 씬"(콘텐츠 씬)에 둔다. Party · Popup은 필요할 때 만든다
    public void Init(Scene bootScene)
    {
        _bootScene = bootScene;
        _registry = new ResourceRegistry();

        _scopes[ResourceScopeType.Global] = new ResourceScope(_registry, "Global", _bootScene);
        _scopes[ResourceScopeType.Scene] = new ResourceScope(_registry, "Scene");
    }

    // 없는 스코프는 null (예외 대신 호출부가 판단)
    public ResourceScope GetScope(ResourceScopeType type)
    {
        return _scopes.TryGetValue(type, out ResourceScope scope) ? scope : null;
    }

    // 에셋 하나를 지정한 스코프 소유로 로드한다
    public async UniTask<T> LoadAsync<T>(string key, ResourceScopeType scopeType, CancellationToken token = default)
        where T : Object
    {
        ResourceScope scope = GetScope(scopeType);
        if (scope == null)
        {
            GameLog.LogError("LoadAsync. Scope NULL");
            return null;
        }
        return await scope.LoadAsync<T>(key, token);
    }

    // 씬 전환 ②단계: 이전 씬의 Scene 스코프를 닫고 빈 스코프로 바꾼다.
    //  여기선 "새 것 먼저" 규칙(문서 3번 규칙 3)을 일부러 안 따른다 —
    //  이전 씬과 다음 씬의 메모리가 겹치지 않는 "빈 시점"을 만드는 게 목적이기 때문.
    //  Dispose를 빠뜨리면 refCount가 안 풀려 조용히 누수된다
    public void ResetSceneScope()
    {
        _scopes[ResourceScopeType.Scene].Dispose();
        _scopes[ResourceScopeType.Scene] = new ResourceScope(_registry, "Scene");
    }

    // Popup 스코프 — 언제 열고 닫을지는 UIManager가 센다 (살아 있는 Destroy 정책 화면 수).
    //  여기는 "있으면 그대로, 없으면 만든다" / "있으면 닫는다"만 한다.
    //  Boot 씬에 사는 스코프라 씬 언로드에 휩쓸리지 않는다
    public ResourceScope OpenPopupScope()
    {
        ResourceScope scope = GetScope(ResourceScopeType.Popup);
        if (scope != null) return scope;

        return _scopes[ResourceScopeType.Popup] = new ResourceScope(_registry, "Popup", _bootScene);
    }

    // 남은 1회성 인스턴스 파괴 → 프리팹 refCount 반납까지 Dispose가 한다
    public void ClosePopupScope()
    {
        ResourceScope scope = GetScope(ResourceScopeType.Popup);
        if (scope == null) return;

        scope.Dispose();
        _scopes.Remove(ResourceScopeType.Popup);   // 빼야 다음 OpenPopupScope가 닫힌 스코프를 돌려주지 않는다
    }

    // Party 스코프 — 출전(필드 첫 진입) 때 열고, Start 복귀 · 재편성 때 닫는다. 여닫는 쪽 = Party(게임 쪽)
    //  Boot 씬에 산다 → 필드 ↔ 던전 전환(콘텐츠 씬 언로드)에도 캐릭터 인스턴스가 남는다
    //  힌트: OpenPopupScope와 같은 모양 — 있으면 그대로 반환, 없으면 new ResourceScope(_registry, "Party", _bootScene)를 _scopes에 넣고 반환
    public ResourceScope OpenPartyScope()
    {
        ResourceScope scope = GetScope(ResourceScopeType.Party);
        if (scope != null) return scope;

        return _scopes[ResourceScopeType.Party] = new ResourceScope(_registry, "Party", _bootScene);
    }

    //  힌트: ClosePopupScope와 같은 모양 — 없으면 return → Dispose() → _scopes.Remove(ResourceScopeType.Party)
    public void ClosePartyScope()
    {
        ResourceScope scope = GetScope(ResourceScopeType.Party);
        if (scope == null) return;

        scope.Dispose();
        _scopes.Remove(ResourceScopeType.Party);   
    }

    #region 생성 · 회수 (풀)
    // 모든 GameObject 생성의 입구. 직접 Object.Instantiate 하지 않는다 (CLAUDE.md).
    //  scopeType = 이 인스턴스가 속할 수명. 부르는 쪽이 정한다 (몬스터 = Scene, 스킬 이펙트 = Party)
    public GameObject Instantiate(GameObject prefab, ResourceScopeType scopeType, Transform parent = null)
    {
        if (prefab == null)
        {
            GameLog.LogError("ResourceManager.Instantiate : prefab NULL");
            return null;
        }

        ResourceScope scope = GetScope(scopeType);
        if (scope == null)
        {
            GameLog.LogError("ResourceManager.Instantiate : 없는 scope");
            return null;
        }

        // 1회성: 프리팹에 Poolable이 없으면 풀 없이 만들고 스코프 장부에만 기록 (문서 5-1 · 7번)
        if (!prefab.TryGetComponent(out Poolable _))
            return scope.InstantiateSingle(prefab, parent);

        // 재사용: 이 스코프의 풀에서 꺼낸다
        Pool pool = scope.GetOrCreatePool(prefab);
        if (pool == null)
        {
            GameLog.LogError("ResourceManager.Instantiate : Pool 생성 에러");
            return null;
        }

        return pool.Pop(parent);
    }

    // 모든 GameObject 회수의 입구. 직접 Object.Destroy 하지 않는다.
    //  풀 인스턴스 → 주인 풀로, 1회성 → 장부를 가진 스코프가 파괴, 어디에도 없으면 규칙 위반
    public void Destroy(GameObject go)
    {
        if (go == null) return;

        // 재사용 인스턴스 → 주인 풀로
        if (go.TryGetComponent(out Poolable p))
        {
            if (p.Owner == null)
            {
                // Poolable 붙은 프리팹을 Object.Instantiate로 직접 만든 경우
                GameLog.LogError($"ResourceManager.Destroy : {go.name} — 풀에서 나오지 않은 Poolable (입구 밖 생성)");
                Object.Destroy(go);
                return;
            }
            p.Owner.Push(p);
            return;
        }

        // 1회성 → 장부를 가진 스코프가 파괴 (스코프 4개뿐이라 전부 확인해도 싸다)
        foreach (ResourceScope scope in _scopes.Values)
            if (scope.TryDestroySingle(go)) return;

        // 어느 장부에도 없음 = 입구를 건너뛰고 만든 것, 또는 씬 배치물 (씬 배치물은 SetActive(false)로 — 문서 5-1 · 8번)
        GameLog.LogError($"ResourceManager.Destroy : {go.name} — 입구 밖에서 만든 오브젝트");
        Object.Destroy(go);   // 새는 것보단 낫게 지우고, 에러로 드러냄
    }

    // 씬 전환 ② 맨 앞: 모든 스코프의 "나가 있는 것"을 풀로 돌려보낸다.
    //  Party 풀 이펙트가 던전 오브젝트 밑에 붙어 있어도 언로드 전에 걷어 낸다 (문서 5-1)
    public void RecallAllSpawned()
    {
        foreach (ResourceScope scope in _scopes.Values) scope.RecallAll();
    }
    #endregion

    #region 씬
    // 씬은 "에셋 하나"가 아니라 로드/언로드 짝이라 Registry(refCount)가 아니라 핸들로 관리한다.
    //  반환된 SceneInstance는 전환 담당(SceneTransition)이 들고 있다가 언로드 때 돌려준다.

    // Additive로 로드. progress = 진행률 0~1 (UniTask가 매 프레임 Report)
    //  토큰을 걸어도 씬 로드 자체는 멈추지 않으므로 토큰은 안 받는다
    public async UniTask<SceneInstance> LoadSceneAsync(AssetReference sceneRef, IProgress<float> progress = null)
    {
        return await Addressables.LoadSceneAsync(sceneRef, LoadSceneMode.Additive).ToUniTask(progress: progress);
    }

    public async UniTask UnloadSceneAsync(SceneInstance scene)
    {
        await Addressables.UnloadSceneAsync(scene).ToUniTask();
    }
    #endregion
}
