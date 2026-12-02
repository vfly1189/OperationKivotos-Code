using System.Collections.Generic;
using UnityEngine;

public struct ActivationLayout
{
    public SpawnerRecord[] _records;
}

// 플레이어 위치로 켤 스포너 집합을 정하고, 지난 프레임과 달라진 스포너만 SpawnerManager에 켜기/끄기로 넘긴다.
//  정책 = Distance(켜기 20m / 끄기 25m). 2026-10-10 정책 7개 비교 측정에서 채택.
//  교체 조건: 한 지역에 로드되는 스포너가 수천 개를 넘어 판정(스포너당 약 48ns)이 프레임당 0.1ms를 넘으면
//   격자 후보 · CullingGroup 방식으로 ActivationPolicy 구현만 바꾼다 — 판정 결과가 같으므로 나머지 코드는 그대로.
public class ActivationManager
{
    public const float OnRadius = 20f;
    public const float OffRadius = 25f;

    private ActivationPolicy _policy;
    private HashSet<int> _current = new HashSet<int>();   // 지난 프레임에 켜진 스포너
    private HashSet<int> _next = new HashSet<int>();

    // 기즈모용 — 마지막 판정 위치와 스포너 목록
    private SpawnerRecord[] _records;
    private Vector3 _playerPos;
    private bool _hasPlayerPos;

    public void Init(ActivationLayout layout)
    {
        Clear();

        _policy = new DistanceActivation(OnRadius, OffRadius);
        _policy.Init(layout);
        _records = layout._records;
    }

    public void OnUpdate()
    {
        if (_policy == null) return;

        // 파티 구성 전(첫 로딩 중)에는 판정하지 않는다. 구성되는 프레임부터 자연히 맞춰진다.
        List<BaseCharacter> members = Managers.Party?.GetMember();
        if (members == null || members.Count == 0) return;

        BaseCharacter current = Managers.Party.GetCurrentCharacter();
        if (current == null) return;

        Vector3 position = current.transform.position;
        _playerPos = position;
        _hasPlayerPos = true;

        _next.Clear();
        _policy.SelectSpawners(position, _current, _next);

        foreach (int id in _next)
            if (!_current.Contains(id)) Managers.Spawner.Activate(id);
        foreach (int id in _current)
            if (!_next.Contains(id)) Managers.Spawner.DeActivate(id);

        (_current, _next) = (_next, _current);   // 할당 없이 교체
    }

    public void Clear()
    {
        _policy = null;
        _current.Clear();
        _next.Clear();
        _records = null;
        _hasPlayerPos = false;
    }

#if UNITY_EDITOR
    // Managers.OnDrawGizmos가 부른다. 정책 범위 + 스포너 켜짐(초록 구) / 꺼짐(회색 테두리).
    public void DrawGizmos()
    {
        if (_policy == null || !_hasPlayerPos) return;

        _policy.DrawGizmos(_playerPos);

        if (_records == null) return;
        foreach (SpawnerRecord record in _records)
            ActivationGizmos.DrawSpawner(record._center, _current.Contains(record._spawnerId));
    }
#endif
}
