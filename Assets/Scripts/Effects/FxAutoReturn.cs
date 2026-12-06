using UnityEngine;

// 1회 재생 이펙트를 다 끝나면 풀로 돌려보낸다. 이펙트 프리팹 루트에 Poolable과 같이 붙인다.
//  꺼내기: OnSpawn(비활성 상태)에서 남은 입자를 지운다 → SetActive(true) 때 Play On Awake가 처음부터 재생
//  반납:   자식까지 포함해 살아 있는 입자가 없으면(IsAlive(true) == false) Resource.Destroy로 돌려보낸다
//  IsAlive를 쓰는 이유: "멈춤" 콜백(Stop Action)은 루트 파티클만 보고 불려서, 더 오래 사는 자식(연기 등)이 있으면 먼저 반납될 수 있다.
//  풀에서 나오지 않은 인스턴스(에디터에서 씬에 끌어다 놓은 미리보기 등)는 반납하지 않는다.
[RequireComponent(typeof(ParticleSystem))]
public sealed class FxAutoReturn : MonoBehaviour, IPoolable
{
    ParticleSystem _particle;
    bool _isSpawned;   // 풀에서 꺼낸 동안만 true — 이때만 반납을 시도한다

    void Awake()
    {
        _particle = GetComponent<ParticleSystem>();
    }

    public void OnSpawn()
    {
        _particle.Clear(true);   // 지난번 재생에서 남은 입자 제거 (자식 포함)
        _isSpawned = true;
    }

    public void OnDespawn()
    {
        _isSpawned = false;
    }

    void Update()
    {
        if (!_isSpawned) return;
        if (_particle.IsAlive(true)) return;

        _isSpawned = false;   // 같은 프레임에 두 번 반납하지 않게 먼저 내린다
        Managers.Resource.Destroy(gameObject);
    }
}
