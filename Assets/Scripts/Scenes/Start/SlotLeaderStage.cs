using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// Start 씬의 캐릭터 3D 모델 (리더 · 부원 공용). 배경의 표식 자리에 세우고 카메라 쪽을 보게 한다.
//  - 모델 = "캐릭터키_Select" 프리팹. 켜지면 Animator 기본 상태(Select_Start → Select_Idle)가 재생된다
//    → 다시 켤 때마다 처음부터 (Animator는 꺼졌다 켜지면 기본 상태로 돌아감)
//  - 리더 후보는 PreloadAsync에서 미리, 부원은 처음 고를 때 LoadAsync로 (모두 Scene 스코프).
//    처음 세울 때 ResourceManager.Instantiate, 이후엔 켜고 끄기
//  - 캐릭터당 모델은 하나 — 슬롯 · 리더 선택 · 부원 선택 화면이 같은 모델을 돌려 쓴다
//  - 해제는 하지 않는다 — Scene 스코프가 정리
//  ※ 주소 규칙 "키_Select"는 임시 — 캐릭터 데이터 체계가 생기면 그 데이터의 프리팹 참조로 바꾼다
public class SlotLeaderStage : MonoBehaviour
{
    const string SelectSuffix = "_Select";

    readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
    readonly Dictionary<string, GameObject> _instances = new Dictionary<string, GameObject>();
    readonly Dictionary<string, UniTask<GameObject>> _loading = new Dictionary<string, UniTask<GameObject>>();   // 받는 중 (같은 키를 두 번 요청하면 같은 작업을 기다림)

    // 리더 후보들의 _Select 프리팹을 미리 받아 둔다 (만들기는 처음 세울 때)
    public async UniTask PreloadAsync(IEnumerable<string> keys, CancellationToken token)
    {
        foreach (string key in keys)
            await LoadAsync(key, token);
    }

    public bool IsLoaded(string key) => key != null && _prefabs.ContainsKey(key);

    // 그 캐릭터의 _Select 프리팹을 받는다. 이미 있으면 바로 true. 실패 · 취소면 false
    public async UniTask<bool> LoadAsync(string key, CancellationToken token)
    {
        if (string.IsNullOrEmpty(key)) return false;
        if (_prefabs.ContainsKey(key)) return true;

        if (!_loading.TryGetValue(key, out UniTask<GameObject> task))
        {
            // Preserve = 여러 곳에서 await해도 되는 작업으로 (UniTask는 원래 한 번만 await 가능)
            task = Managers.Resource.LoadAsync<GameObject>(key + SelectSuffix, ResourceScopeType.Scene, token).Preserve();
            _loading[key] = task;
        }

        GameObject prefab;
        try
        {
            prefab = await task;
        }
        catch (OperationCanceledException)
        {
            _loading.Remove(key);
            return false;
        }

        _loading.Remove(key);
        if (prefab != null) _prefabs[key] = prefab;
        return prefab != null;
    }

    // 슬롯 화면 — 이 캐릭터 한 명만. key = null(빈 슬롯) · 자리 없음 · 로드 안 됨 → 아무도 안 세움
    public void Show(string key, LeaderPoint point, Transform camera)
    {
        GameObject next = point != null ? GetOrCreate(key) : null;
        HideAllExcept(next);
        if (next == null) return;

        Place(next, point.transform.position, camera != null ? camera.position : (Vector3?)null, point.transform);
    }

    // 다른 모델을 끄지 않고 이 캐릭터를 이 자리에 세운다 (여러 명 동시에). 로드 안 된 키면 무시
    public void Place(string key, LeaderPoint point, Vector3 lookFrom)
    {
        if (point == null) return;
        Place(key, point.transform.position, lookFrom);
    }

    public void Place(string key, Vector3 position, Vector3 lookFrom)
    {
        GameObject go = GetOrCreate(key);
        if (go != null) Place(go, position, lookFrom, null);
    }

    // 전부 끄기
    public void HideAll() => HideAllExcept(null);

    // keep에 없는 캐릭터는 끈다 (keep은 켜지 않음 — 켜는 건 Place가)
    public void HideOthers(ICollection<string> keep)
    {
        foreach (KeyValuePair<string, GameObject> pair in _instances)
            if (!keep.Contains(pair.Key) && pair.Value.activeSelf) pair.Value.SetActive(false);
    }

    // 등장 애니메이션을 처음부터 다시 (리더 선택 화면에서 칸을 골랐을 때)
    public void Replay(string key)
    {
        if (key == null || !_instances.TryGetValue(key, out GameObject go) || !go.activeSelf) return;
        go.SetActive(false);
        go.SetActive(true);
    }

    // 자리 · 방향은 매번 다시 — 같은 캐릭터라도 배경(자리)이 바뀔 수 있음
    //  이미 켜져 있으면 옮기기만 (애니메이션 이어짐), 꺼져 있으면 자리 잡은 뒤 켬 (제자리에서 처음부터)
    static void Place(GameObject go, Vector3 position, Vector3? lookFrom, Transform fallbackFacing)
    {
        Vector3 toCamera = lookFrom.HasValue ? lookFrom.Value - position
                         : fallbackFacing != null ? -fallbackFacing.forward : Vector3.back;
        toCamera.y = 0f;   // 수평으로만 돌린다 (기울지 않게)
        Quaternion rot = toCamera.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toCamera) : Quaternion.identity;
        go.transform.SetPositionAndRotation(position, rot);

        if (!go.activeSelf) go.SetActive(true);
    }

    // keep 하나만 남기고 끄기 (keep은 켜지 않음 — 켜는 건 Place가)
    void HideAllExcept(GameObject keep)
    {
        foreach (GameObject go in _instances.Values)
            if (go != keep && go.activeSelf) go.SetActive(false);
    }

    // 이미 만든 모델이 있으면 그것, 없으면 로드된 프리팹으로 새로 (꺼진 채). 로드 안 됐으면 null
    GameObject GetOrCreate(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (_instances.TryGetValue(key, out GameObject made)) return made;
        if (!_prefabs.TryGetValue(key, out GameObject prefab)) return null;

        // _Select 프리팹엔 Poolable이 없다 → 1회성으로 만들어 Scene 스코프 장부에 기록
        GameObject go = Managers.Resource.Instantiate(prefab, ResourceScopeType.Scene, transform);
        if (go == null) return null;

        go.SetActive(false);   // 켜는 건 Place가 (자리 잡은 뒤)
        _instances[key] = go;
        return go;
    }
}
