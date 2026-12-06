using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Object = UnityEngine.Object;

// Addressables 핸들의 refCount 장부. 게임 전체에 하나.
//  RefCount = 이 에셋을 소유한 "서로 다른 스코프 수". 0이 되면 핸들을 실제로 해제한다.
//  같은 키를 두 곳에서 동시에 로드하면 핸들 하나를 공유해서 기다린다.
public sealed class ResourceRegistry
{
    public sealed class Entry
    {
        public AsyncOperationHandle Handle;
        public int RefCount;
    }

    readonly Dictionary<ResourceKey, Entry> _entries = new Dictionary<ResourceKey, Entry>();

    // 핸들이 실제로 해제된 순간(refCount 0) 알림.
    //  핸들 바깥에 파생물을 들고 있는 쪽(아틀라스 스프라이트 캐시 등)이 자기 것을 같이 버릴 수 있게 한다 —
    //  이게 없으면 스코프를 아무리 정확히 잡아도 캐시가 에셋을 붙잡아 회수가 무효화된다.
    public event Action<ResourceKey> OnReleased;

    // 주소(key)로 로드. incrementRef = 이 스코프의 첫 참조일 때만 true
    public async UniTask<T> LoadAsync<T>(ResourceKey key, bool incrementRef, CancellationToken tok)
        where T : Object
    {
        // 이미 장부에 있음 → 참조만 늘리고, 아직 로딩 중이면 같은 핸들을 기다린다
        if (_entries.TryGetValue(key, out Entry entry))
        {
            if (incrementRef) entry.RefCount++;

            try
            {
                if (!entry.Handle.IsDone)
                    await entry.Handle.ToUniTask(cancellationToken: tok);
            }
            catch
            {
                // 대기 중 취소/실패 — 방금 더한 참조를 되돌린다 (스코프의 _acquired 롤백과 정산 일치)
                RollbackLoad(key, entry, incrementRef);
                throw;
            }

            return entry.Handle.Result as T;
        }

        // 처음 → 새 핸들로 로드
        AsyncOperationHandle handle = Addressables.LoadAssetAsync<T>(key.Key);
        entry = new Entry { Handle = handle, RefCount = incrementRef ? 1 : 0 };
        _entries[key] = entry;

        try
        {
            await handle.ToUniTask(cancellationToken: tok);
        }
        catch
        {
            // 취소/예외로 방금 만든 엔트리를 유령(어느 스코프도 소유 안 하는 refCount>0)으로 남기지 않는다
            RollbackLoad(key, entry, incrementRef);
            throw;
        }

        if (handle.Status != AsyncOperationStatus.Succeeded)
        {
            RollbackLoad(key, entry, incrementRef);
            return null;
        }
        return handle.Result as T;
    }

    // location으로 로드 (라벨로 여러 개를 찾았을 때 등). 규약은 제네릭 버전과 같다
    public async UniTask<Object> LoadAsync(ResourceKey key, IResourceLocation location, bool incrementRef, CancellationToken tok)
    {
        if (_entries.TryGetValue(key, out Entry entry))
        {
            if (incrementRef) entry.RefCount++;

            try
            {
                if (!entry.Handle.IsDone)
                    await entry.Handle.ToUniTask(cancellationToken: tok);
            }
            catch
            {
                RollbackLoad(key, entry, incrementRef);
                throw;
            }

            return entry.Handle.Result as Object;
        }

        AsyncOperationHandle handle = Addressables.LoadAssetAsync<Object>(location);
        entry = new Entry { Handle = handle, RefCount = incrementRef ? 1 : 0 };
        _entries[key] = entry;

        try
        {
            await handle.ToUniTask(cancellationToken: tok);
        }
        catch
        {
            RollbackLoad(key, entry, incrementRef);
            throw;
        }

        if (handle.Status != AsyncOperationStatus.Succeeded)
        {
            RollbackLoad(key, entry, incrementRef);
            return null;
        }
        return handle.Result as Object;
    }

    // 취소·실패로 로드가 중단됐을 때 "이 호출이 더한 참조"만 되돌린다.
    //  되돌린 뒤 아무 소유자도 없으면(RefCount ≤ 0) 엔트리와 핸들을 함께 정리한다.
    //  - 다른 소유자가 같은 로딩 중 핸들을 기다릴 수 있으므로 무조건 Release하지 않고 RefCount로 판단한다.
    //  - cur == entry 확인: 그 사이 다른 로더가 엔트리를 이미 치웠거나 교체했으면 건드리지 않는다(재진입 안전).
    //  토큰 취소는 밑단 Addressables 로드를 멈추지 않으므로(핸들은 결국 완료됨), 소유자가 없을 때 Release가 정확하다.
    void RollbackLoad(ResourceKey key, Entry entry, bool addedRef)
    {
        if (addedRef) entry.RefCount--;

        if (entry.RefCount <= 0 && _entries.TryGetValue(key, out Entry cur) && cur == entry)
        {
            _entries.Remove(key);
            if (entry.Handle.IsValid()) Addressables.Release(entry.Handle);
        }
    }

    // 로드 없이 refCount만 +1 — 이미 로드된 엔트리에 "추가 소유자"를 등록한다.
    //  엔트리가 없으면(SO 직접 참조 등 Addressables 관리 밖) false, 아무것도 안 한다
    public bool TryAddRef(ResourceKey key)
    {
        if (!_entries.TryGetValue(key, out Entry entry)) return false;
        entry.RefCount++;
        return true;
    }

    // 참조 -1. 0이 되면 핸들 해제 + 장부에서 제거 + 알림
    public void Release(ResourceKey key)
    {
        if (!_entries.TryGetValue(key, out Entry entry)) return;

        if (--entry.RefCount <= 0)
        {
            if (entry.Handle.IsValid()) Addressables.Release(entry.Handle);
            _entries.Remove(key);

            OnReleased?.Invoke(key);   // 제거 후에 호출 — 재진입 안전
        }
    }

    // 다 로드된 에셋이 장부에 있으면 바로 꺼낸다 (refCount는 안 건드림)
    public bool TryGetAsset<T>(string key, out T asset) where T : Object
    {
        asset = null;
        if (_entries.TryGetValue(new ResourceKey(key, typeof(T)), out Entry e)
            && e.Handle.IsValid() && e.Handle.IsDone && e.Handle.Result is T t)
        {
            asset = t;
            return true;
        }
        return false;
    }

    #region 계측 (디버그 창 · 리포트용 스냅샷)
    public int Count => _entries.Count;

    public struct DebugEntry
    {
        public ResourceKey Key;
        public int RefCount;      // 이 리소스를 소유한 서로 다른 스코프 수
        public bool IsDone;
        public string TypeName;   // 완료 시 실제 타입, 로딩 중이면 "(loading)"
        public Object Asset;
    }

    // 살아 있는 핸들 목록을 buffer에 채운다 (할당을 줄이려고 버퍼를 받아서 재사용)
    public void GetSnapshot(List<DebugEntry> buffer)
    {
        buffer.Clear();
        foreach (KeyValuePair<ResourceKey, Entry> kv in _entries)
        {
            AsyncOperationHandle h = kv.Value.Handle;
            bool done = h.IsValid() && h.IsDone && h.Result != null;
            buffer.Add(new DebugEntry
            {
                Key = kv.Key,
                RefCount = kv.Value.RefCount,
                IsDone = h.IsValid() && h.IsDone,
                TypeName = done ? h.Result.GetType().Name : "(loading)",
                Asset = done ? h.Result as Object : null,
            });
        }
    }
    #endregion
}
