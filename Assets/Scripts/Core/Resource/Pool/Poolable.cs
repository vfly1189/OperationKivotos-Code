using UnityEngine;

// "이 프리팹은 재사용한다"는 표시 (설계 문서 5-1 · 7번, opt-in).
//  - 재사용할 프리팹의 루트에 직접 붙인다. 안 붙인 프리팹은 1회성 = 스코프 장부에만 기록되고 회수 때 실제 파괴.
//  - 루트에만 하나. 자식은 덩어리의 일부라 같이 재사용된다 (초기화가 필요하면 자식이 IPoolable 구현).
//  - 인스턴스에서는 "나는 어느 풀 소속인가"를 기억 → Resource.Destroy(go)가 주인 풀로 돌려보낸다.
[DisallowMultipleComponent]
public sealed class Poolable : MonoBehaviour
{
    // internal — 게임 코드가 p.Owner.Push(p)처럼 입구를 우회하지 못하게
    internal Pool Owner { get; private set; }

    IPoolable[] _handlers;   // OnSpawn / OnDespawn을 받을 컴포넌트들 (생성 때 한 번 모아 둠)

    // 풀이 생성 직후 한 번 부른다. 꺼진 자식까지 포함해서 핸들러를 모아 둔다
    internal void Bind(Pool owner)
    {
        Owner = owner;
        _handlers = GetComponentsInChildren<IPoolable>(true);
    }

    internal void NotifySpawn()
    {
        foreach (IPoolable handler in _handlers) handler.OnSpawn();
    }

    internal void NotifyDespawn()
    {
        foreach (IPoolable handler in _handlers) handler.OnDespawn();
    }
}
