using System.Collections.Generic;
using UnityEngine;

// 프리팹 하나의 풀. 스코프가 가진다 (설계 문서 5번 · 5-1).
//  이 클래스만 Object.Instantiate / Object.Destroy를 직접 부른다. 다른 코드는 Resource.Instantiate / Destroy로.
//
//  쉬는 것     = _idle (비활성, _root 밑)
//  나가 있는 것 = _out  (활성, 어디에 붙어 있든 목록으로 추적 → 전환 때 전부 회수 가능)
//  internal = Kivotos.Core 어셈블리 밖(게임 코드)에서는 이 클래스가 안 보인다 → 입구 우회가 컴파일 에러
internal sealed class Pool
{
    readonly GameObject _prefab;
    readonly Transform _root;   // 쉬는 인스턴스를 모아 두는 부모. 스코프가 만들어 넘긴다

    readonly Stack<Poolable> _idle = new Stack<Poolable>();
    readonly HashSet<Poolable> _out = new HashSet<Poolable>();

    bool _cleared;   // 스코프가 닫힌 뒤 늦게 돌아온 인스턴스 처리용

    public GameObject Prefab => _prefab;
    public int IdleCount => _idle.Count;
    public int OutCount => _out.Count;

    public Pool(GameObject prefab, Transform root)
    {
        _prefab = prefab;
        _root = root;
    }

    // 꺼내기: 쉬는 것 하나(없으면 새로) → 부모 옮기기 → OnSpawn → 켜기
    //  OnSpawn은 아직 꺼진 상태에서 부른다 (값 세팅 · 구독은 켜지기 전에)
    public GameObject Pop(Transform parent)
    {
        // 쉬는 것 중 파괴된 것(누가 Object.Destroy를 직접 부름)은 버리고 다음 것을 꺼낸다. 다 비면 새로 만든다
        Poolable p = null;
        while (p == null && _idle.Count > 0) p = _idle.Pop();
        if (p == null) p = Create();

        p.transform.SetParent(parent, false);
        _out.Add(p);
        p.NotifySpawn();
        p.gameObject.SetActive(true);

        return p.gameObject;
    }

    // 넣기 — Resource.Destroy가 부른다. 끄기 → OnDespawn → 쉬는 목록으로 (Pop과 대칭)
    public void Push(Poolable p)
    {
        // out에 없음 = 이미 회수됐거나 이 풀 것이 아님 → 두 번 회수 방지
        if (!_out.Remove(p))
        {
            GameLog.LogWarning("Pool 회수 문제");
            return;
        }

        p.gameObject.SetActive(false);
        p.NotifyDespawn();

        // 스코프가 이미 닫혔으면 쉬게 두지 않고 바로 파괴
        if (_cleared)
        {
            Object.Destroy(p.gameObject);
            return;
        }

        p.transform.SetParent(_root, false);
        _idle.Push(p);
    }

    // 나가 있는 것 전부 회수 — 씬 전환 ② 맨 앞, 스코프 닫기 ①
    public void RecallAll()
    {
        // _out을 돌면서 Push하면 순회 중 수정 에러 → 복사본으로 옮긴 뒤 Push. null(부모째 파괴된 것)은 건너뜀
        List<Poolable> outs = new List<Poolable>();
        foreach (Poolable p in _out)
        {
            if (p != null) outs.Add(p);
        }

        foreach (Poolable p in outs) Push(p);
        _out.Clear();
    }

    // 쉬는 것까지 실제 파괴 — 스코프 닫기 ②. 이후 돌아오는 건 Push에서 바로 파괴된다
    public void Clear()
    {
        RecallAll();
        foreach (Poolable p in _idle)
        {
            if (p != null) Object.Destroy(p.gameObject);
        }

        _cleared = true;
    }

    // 새 인스턴스 하나. 활성 상태로 만들어지므로 여기서 Awake(1회 조립)와 OnEnable이 한 번 돈다 (문서 5-1 주의)
    Poolable Create()
    {
        GameObject go = Object.Instantiate(_prefab, _root);
        go.SetActive(false);

        // Resource.Instantiate가 Poolable 있는 프리팹만 풀로 보내므로 항상 있어야 한다.
        //  없으면 입구를 건너뛰고 Pool을 직접 쓴 것 → 에러로 드러내고 붙여서라도 계속 (장부가 깨지지 않게)
        if (!go.TryGetComponent(out Poolable p))
        {
            GameLog.LogError($"Pool.Create : {_prefab.name}에 Poolable이 없음 — 풀은 Poolable 프리팹 전용");
            p = go.AddComponent<Poolable>();
        }
        p.Bind(this);

        return p;
    }
}
