using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 수명 하나(Global · Scene · Popup …)가 가진 것들의 목록.
//  - 로드한 에셋 키(_acquired), 프리팹별 풀(_pools), 1회성 인스턴스(_singles)
//  - Dispose 한 번에 전부 정리: 인스턴스 파괴 → 에셋 refCount 반납 (순서 중요)
public sealed class ResourceScope : IDisposable
{
    readonly ResourceRegistry _registry;
    readonly HashSet<ResourceKey> _acquired = new HashSet<ResourceKey>();

    bool _disposed;

    // 풀 (설계 문서 5-1) — 키 = 프리팹 객체 자체. 같은 프리팹이라도 스코프가 다르면 풀이 따로
    readonly Dictionary<GameObject, Pool> _pools = new Dictionary<GameObject, Pool>();
    readonly Scene _homeScene;   // 풀 루트를 둘 씬. 유효하지 않으면(default) = 루트 만들 때의 활성 씬
    Transform _poolRoot;         // 처음 풀이 생길 때 만든다 (Scene 스코프는 그때 활성 씬 = 새 콘텐츠 씬)

    // 1회성 장부 (문서 5-1 · 7번)
    //  Poolable 없는 프리팹으로 만든 인스턴스. 재사용은 안 하지만 "어느 스코프 것인가"는 기록한다
    //  → 스코프를 닫을 때 같이 파괴, Resource.Destroy가 입구 밖에서 만든 것과 구별
    readonly HashSet<GameObject> _singles = new HashSet<GameObject>();

    public string Name { get; private set; }

    public ResourceScope(ResourceRegistry registry, string name, Scene homeScene = default)
    {
        _registry = registry;
        Name = name;
        _homeScene = homeScene;
    }

    #region 생성 · 회수
    // 이 스코프에서 prefab의 풀을 찾고, 없으면 만든다.
    //  생성 · 회수 경로는 전부 internal — GetScope()로 스코프를 얻어도 게임 코드는 못 건드림
    internal Pool GetOrCreatePool(GameObject prefab)
    {
        if (_disposed)
        {
            GameLog.LogError($"ResourceScope({Name}).GetOrCreatePool : 닫힌 스코프에 생성 요청 — {prefab.name}");
            return null;
        }

        if (_pools.TryGetValue(prefab, out Pool pool)) return pool;

        // 첫 풀이면 루트부터. 새 오브젝트는 활성 씬에 생기므로, 사는 씬이 정해져 있으면 그리로 옮긴다
        if (_poolRoot == null)
        {
            GameObject root = new GameObject($"@Pool_{Name}");
            if (_homeScene.IsValid()) SceneManager.MoveGameObjectToScene(root, _homeScene);
            _poolRoot = root.transform;
        }

        // 프리팹마다 하위 루트 하나 (하이어라키에서 보기 쉽게)
        GameObject rootChild = new GameObject(prefab.name);
        rootChild.transform.SetParent(_poolRoot, false);

        pool = new Pool(prefab, rootChild.transform);
        _pools.Add(prefab, pool);
        return pool;
    }

    // 1회성 생성. 풀 없이 바로 만들고 장부에만 적는다.
    internal GameObject InstantiateSingle(GameObject prefab, Transform parent)
    {
        if (_disposed)
        {
            GameLog.LogError($"ResourceScope({Name}).InstantiateSingle : 닫힌 스코프에 생성 요청 — {prefab.name}");
            return null;
        }

        GameObject go = Object.Instantiate(prefab, parent);

        // 부모 없이 만들면 활성 씬(콘텐츠 씬)에 생긴다.
        //  Boot에 사는 스코프(Global · Party · Popup)면 Boot로 옮겨, 씬 언로드에 휩쓸리지 않게 한다 (풀 루트와 같은 규칙)
        if (parent == null && _homeScene.IsValid())
            SceneManager.MoveGameObjectToScene(go, _homeScene);

        _singles.Add(go);
        return go;
    }

    // 이 스코프 장부에 있는 1회성이면 파괴하고 true. 아니면 false (다른 스코프 것이거나 입구 밖)
    internal bool TryDestroySingle(GameObject go)
    {
        if (!_singles.Remove(go)) return false;

        Object.Destroy(go);
        return true;
    }

    // 나가 있는 것 전부 회수 (씬 전환 ② 맨 앞에서 모든 스코프에 대해 불림)
    internal void RecallAll()
    {
        foreach (Pool pool in _pools.Values) pool.RecallAll();
    }
    #endregion

    #region 로드
    // 계측용: 이 스코프가 소유한 키 수 / 특정 키 소유 여부
    public int Count => _acquired.Count;
    public bool Contains(ResourceKey rk) => _acquired.Contains(rk);

    // 주소로 로드. 이 스코프가 처음 갖는 키일 때만 레지스트리 refCount를 올린다
    public async UniTask<T> LoadAsync<T>(string key, CancellationToken tok = default) where T : Object
    {
        if (_disposed || string.IsNullOrEmpty(key)) return null;

        ResourceKey rk = new ResourceKey(key, typeof(T));
        bool isFirstTimeToLoad = _acquired.Add(rk);

        try
        {
            return await _registry.LoadAsync<T>(rk, isFirstTimeToLoad, tok);
        }
        catch
        {
            // 취소·실패 시 소유 기록을 되돌린다. 안 그러면 레지스트리엔 없는데 스코프만
            //  쥐고 있는 유령 소유가 남아, 계측에는 잡히고 Dispose는 헛돈다.
            if (isFirstTimeToLoad) _acquired.Remove(rk);
            throw;
        }
    }

    // location으로 로드. 키는 location의 실제 타입으로 만든다. 규약은 위와 같다
    public async UniTask<Object> LoadAsync(IResourceLocation location, CancellationToken tok = default)
    {
        if (_disposed || location == null) return null;

        ResourceKey rk = new ResourceKey(location.PrimaryKey, location.ResourceType);
        bool isFirstTimeToLoad = _acquired.Add(rk);

        try
        {
            return await _registry.LoadAsync(rk, location, isFirstTimeToLoad, tok);
        }
        catch
        {
            if (isFirstTimeToLoad) _acquired.Remove(rk);
            throw;
        }
    }
    #endregion

    // 스코프 닫기. 인스턴스를 에셋 해제보다 반드시 먼저 치운다 (문서 5번: 원본이 먼저 내려가면 복제본이 껍데기)
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // ①② 풀: 회수 → 쉬는 것 파괴 → 루트 제거
        foreach (Pool pool in _pools.Values) pool.Clear();
        _pools.Clear();

        if (_poolRoot != null) Object.Destroy(_poolRoot.gameObject);
        _poolRoot = null;

        // 1회성 파괴. 부모째 이미 사라진 것(씬 언로드 등)은 null → 건너뜀
        foreach (GameObject go in _singles)
            if (go != null) Object.Destroy(go);
        _singles.Clear();

        // ③ 에셋 참조 반납
        foreach (ResourceKey key in _acquired) _registry.Release(key);
        _acquired.Clear();
    }
}
