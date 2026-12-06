using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 출전 파티 3명 (docs/08_Field F1). GameSession.Party 하나만 있다 — 씬을 넘어 산다
//  - 인스턴스 = Party 스코프 1회성 → Boot 씬에 생긴다 → 필드 ↔ 던전 전환(콘텐츠 씬 언로드)에도 남는다 (HP 같은 상태 유지)
//  - 필드에는 1명(Active)만 켜져 있다. 교체 = 옛 것을 끄고 새 것을 그 자리 · 그 방향에 켠다
//  - 누가 조종하는지는 모른다. ActiveChanged 이벤트만 올리고 PlayerController · PlayerCamera가 듣는다
//  - 씬은 파티를 빌려 쓴다: Prepare에서 세우고(PlaceActive), 떠날 때 숨긴다(HideAll)
public class Party
{
    public const float SwapCooldown = 1f;   // 옛 값. 연타로 캐릭터가 번쩍거리지 않게

    readonly List<Character> _members = new List<Character>();
    readonly List<string> _keys = new List<string>();
    int _activeIndex = -1;
    float _lastSwapTime = float.NegativeInfinity;

    public IReadOnlyList<Character> Members => _members;
    public int ActiveIndex => _activeIndex;
    public bool IsBuilt => _members.Count > 0;

    // 교체됨 (이전, 다음). 다음 = 이제 필드에 나와 있는 캐릭터
    public event Action<Character, Character> ActiveChanged;

    // 지금 필드에 나와 있는(조종할) 캐릭터. 파티가 없으면 null
    //  힌트: _activeIndex가 0 이상이고 _members.Count보다 작으면 _members[_activeIndex], 아니면 null
    public Character Active
    {
        get 
        {
            if (_activeIndex >= 0 && _activeIndex < _members.Count)
                return _members[_activeIndex];

            return null;
        }
    }

    // keys 구성으로 파티를 만든다 (0번 = 리더). 이미 같은 구성이면 아무것도 안 함 — 던전에서 돌아올 때 재사용
    //  힌트 순서 (메서드를 async로 바꾸고 return 줄은 지운다)
    //   1. SameKeys(keys)면 return
    //   2. Clear() — 다른 구성이면 옛 파티부터 치운다
    //   3. Managers.Resource.OpenPartyScope()
    //   4. 키마다
    //      GameObject prefab = await Managers.Resource.LoadAsync<GameObject>(key + "_InGame", ResourceScopeType.Party, token)
    //      GameObject go = Managers.Resource.Instantiate(prefab, ResourceScopeType.Party)   (부모 없음 → Boot 씬으로 옮겨짐)
    //      go.SetActive(false) → go.TryGetComponent(out Character c) 실패면 GameLog.LogError (프리팹에 Character 빠짐)
    //      _members.Add(c) · _keys.Add(key)
    //   5. _activeIndex = 0 (리더) · _lastSwapTime = float.NegativeInfinity
    //  ※ 3명을 동시에 로드하려면 UniTask.WhenAll — 지금은 순서대로도 충분
    public async UniTask BuildAsync(IReadOnlyList<string> keys, CancellationToken token)
    {
        //기존 구성과 똑같다면 재빌드가 필요없음.
        if (SameKeys(keys)) return;

        Clear();

        Managers.Resource.OpenPartyScope();
        foreach(string key in keys)
        {
            GameObject prefab = await Managers.Resource.LoadAsync<GameObject>(key + "_InGame", ResourceScopeType.Party, token);
            GameObject go = Managers.Resource.Instantiate(prefab, ResourceScopeType.Party);
            go.SetActive(false);

            if(!go.TryGetComponent<Character>(out Character c))
            {
                GameLog.LogError("Party.BuildAsync : 캐릭터 생성에러");
                return;
            }

            _members.Add(c);
            _keys.Add(key);
        }
        _activeIndex = 0;
        _lastSwapTime = float.NegativeInfinity;
    }

    // 활성 캐릭터를 세운다 (씬 Prepare에서 — 스폰 지점)
    //  힌트: Active가 null이면 GameLog.LogError 후 return → Active.Show(position, rotation)
    public void PlaceActive(Vector3 position, Quaternion rotation)
    {
        if (Active == null)
        {
            GameLog.LogError("Party.PlaceActive : 활성화 멤버 NULL");
            return;
        }

        Active.Show(position, rotation);
    }

    // 전원 숨김 (씬을 떠날 때 — 다음 씬의 NavMesh가 뜨기 전까지 agent가 붙을 곳이 없다)
    //  힌트: foreach (Character c in _members) c.Hide()
    public void HideAll()
    {
        foreach (Character c in _members)
        {
            c.Hide();
        }
    }

    // 교체 시도. 성공하면 true
    //  힌트 순서
    //   1. 막는 조건: index가 범위 밖 · index == _activeIndex · Time.time - _lastSwapTime < SwapCooldown · Active가 null이거나 !IsShown
    //   2. Character prev = Active → 위치 · 방향 저장(prev.transform.position, prev.transform.rotation) → prev.Hide()
    //   3. Character next = _members[index] → next.Show(위치, 방향)
    //   4. _activeIndex = index → _lastSwapTime = Time.time
    //   5. ActiveChanged?.Invoke(prev, next)
    //  ※ F3: "공격 · 스킬 중" · "쓰러진 캐릭터" 조건이 1번에 붙는다
    public bool TrySwap(int index)
    {
        if (index < 0
            || index >= _members.Count
            || index == _activeIndex
            || Time.time - _lastSwapTime < SwapCooldown
            || Active == null
            || !Active.IsShown
            )
            return false;

        Character prev = Active;
        Vector3 pos = prev.transform.position;
        Quaternion rot = prev.transform.rotation;
        prev.Hide();

        Character next = _members[index];
        next.Show(pos, rot);

        _activeIndex = index;
        _lastSwapTime = Time.time;

        ActiveChanged?.Invoke(prev, next);


        return true;
    }

    // 파티 해체 (Start 복귀 · 재편성). 인스턴스를 먼저 치우고 스코프를 닫는다 (원본이 먼저 내려가면 복제본이 껍데기)
    //  힌트: foreach → Managers.Resource.Destroy(c.gameObject) → _members.Clear() · _keys.Clear() → _activeIndex = -1
    //        → Managers.Resource.ClosePartyScope()
    public void Clear()
    {
        foreach (Character c in _members)
            Managers.Resource.Destroy(c.gameObject);
        _members.Clear();
        _keys.Clear();

        _activeIndex = -1;

        Managers.Resource.ClosePartyScope();
    }

    // 지금 구성과 같은가 (개수 + 순서대로 키가 같음)
    //  힌트: keys가 null이거나 Count가 다르면 false → for i: _keys[i] != keys[i] 이면 false → true
    bool SameKeys(IReadOnlyList<string> keys)
    {
        if (keys == null || keys.Count != _keys.Count)
            return false;

        for(int i =0; i< _keys.Count; i++)
        {
            if (keys[i] != _keys[i])
                return false;
        }

        return true;
    }
}
