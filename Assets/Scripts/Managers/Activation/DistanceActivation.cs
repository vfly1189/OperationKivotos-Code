using System.Collections.Generic;
using UnityEngine;

// 거리 — 켜기 20m / 끄기 25m. 스포너 중심과 플레이어의 바닥(x·z) 거리로 판정.
// 꺼진 스포너는 켜기 반경 안에 들어와야 켜지고, 켜진 스포너는 끄기 반경 밖으로 나가야 꺼진다 → 사이(20~25m)에선 이전 상태 유지.
public class DistanceActivation : ActivationPolicy
{
    private readonly float _onRadius;
    private readonly float _offRadius;
    private readonly float _onRadiusSqr;
    private readonly float _offRadiusSqr;

    private SpawnerRecord[] _records;

    public DistanceActivation(float onRadius, float offRadius)
    {
        _onRadius = onRadius;
        _offRadius = offRadius;
        _onRadiusSqr = onRadius * onRadius;
        _offRadiusSqr = offRadius * offRadius;
    }

    public override void Init(ActivationLayout layout)
    {
        _records = layout._records;
    }

    public override void SelectSpawners(Vector3 playerPos, HashSet<int> current, HashSet<int> result)
    {
        foreach (SpawnerRecord record in _records)
            if (IsWanted(record._spawnerId, record._center, playerPos, current)) result.Add(record._spawnerId);
    }

    private bool IsWanted(int spawnerId, Vector3 center, Vector3 playerPos, HashSet<int> current)
    {
        float dx = center.x - playerPos.x;
        float dz = center.z - playerPos.z;
        float radiusSqr = current.Contains(spawnerId) ? _offRadiusSqr : _onRadiusSqr;
        return dx * dx + dz * dz <= radiusSqr;
    }

    public override string ToString() => $"Distance · 켜기 {_onRadius}m / 끄기 {_offRadius}m";

#if UNITY_EDITOR
    public override void DrawGizmos(Vector3 playerPos) => ActivationGizmos.DrawRange(playerPos, _onRadius, _offRadius);
#endif
}
