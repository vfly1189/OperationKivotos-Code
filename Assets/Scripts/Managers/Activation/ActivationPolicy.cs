using System.Collections.Generic;
using UnityEngine;

// 어느 스포너를 켤지 정하는 규칙. 구현을 바꿔도 ActivationManager · SpawnerManager는 그대로다.
public abstract class ActivationPolicy
{
    public abstract void Init(ActivationLayout layout);

    // current = 지난 프레임에 켜진 스포너(읽기만). 히스테리시스 정책이 "지금 켜져 있나"를 묻는 데 쓴다.
    public abstract void SelectSpawners(Vector3 playerPos, HashSet<int> current, HashSet<int> result);

#if UNITY_EDITOR
    // 씬 뷰 확인용 — 이 정책의 활성화 범위를 그린다.
    public virtual void DrawGizmos(Vector3 playerPos) { }
#endif
}
