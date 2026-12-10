using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// Start 씬의 3D 배경 (Start 씬 /Background에 붙임).
//  - 기본 배경(_default) = 씬에 직접 배치한 맵. 빈 슬롯 · 배경이 없는 리더면 이것
//  - 리더 배경 = 표(리더 → 학교 순으로 찾음)의 래퍼 프리팹. PreloadAsync에서 Scene 스코프로 로드만 해 두고,
//    처음 보여 줄 때 ResourceManager.Instantiate로 만든 뒤로는 켜고 끄기만 한다
//  - 래퍼끼리는 X로 3000m씩 떨어져 있다 → 여러 개를 동시에 켜도 한 카메라에 다른 맵이 안 비침 (카메라 far 1000m)
//  - 같은 배경을 동시에 둘 이상 써야 하면(리더 선택 화면에서 같은 학교 리더 둘) 사본을 하나 더 만들어 Z로 3000m 띄운다.
//    사본끼리 메시 · 텍스처는 같은 에셋을 같이 쓰므로 늘어나는 건 오브젝트뿐
//  - 배경마다 표식: CameraPoint(Leader · Party 구도) · LeaderPoint(리더 발밑) · MemberPoint(부원 화면 발밑, 0 = 리더 · 1 · 2)
//  - 보여 주기 두 가지
//    Show(leaderKey)      = 슬롯 · 부원 선택 화면. 하나만 켜고 Main Camera를 그 배경의 Leader 구도로 옮긴다
//    ShowMany(leaderKeys) = 리더 선택 화면. 열마다 하나씩 켜고 카메라는 안 건드린다 (열 카메라는 LeaderSelectStage가)
//  - 해제는 하지 않는다 — 씬을 떠날 때 Scene 스코프가 인스턴스 · 프리팹을 같이 정리
public class SlotBackdrop : MonoBehaviour
{
    const float CopySpacing = 3000f;   // 같은 배경 사본끼리 Z 간격 (래퍼끼리 X 3000m와 같은 이유)

    // 배경 하나의 표식 모음. 배경마다 한 번만 찾는다 (GetComponentsInChildren을 매번 안 부르게)
    sealed class Markers
    {
        public CameraPoint LeaderShot;
        public CameraPoint PartyShot;
        public LeaderPoint Leader;
        public readonly MemberPoint[] Members = new MemberPoint[StartingRoster.MemberCount + 1];   // 번호 = Order (0 = 리더)
    }

    [SerializeField] SlotBackgroundTable _table;
    [SerializeField] CharacterCatalog _catalog;   // 리더 학교 찾기
    [SerializeField] GameObject _default;
    [SerializeField] Transform _camera;   // Main Camera

    readonly Dictionary<School, GameObject> _schoolPrefabs = new Dictionary<School, GameObject>();   // 로드만 된 것
    readonly Dictionary<string, GameObject> _leaderPrefabs = new Dictionary<string, GameObject>();
    readonly Dictionary<GameObject, List<GameObject>> _copies = new Dictionary<GameObject, List<GameObject>>();   // 프리팹 → 만든 사본 (0번 = 원래 자리)
    readonly Dictionary<GameObject, Markers> _markers = new Dictionary<GameObject, Markers>();

    readonly List<GameObject> _shown = new List<GameObject>();   // 지금 켜져 있는 배경들
    readonly Dictionary<GameObject, int> _useCount = new Dictionary<GameObject, int>();   // ShowMany 계산용 (프리팹 → 이번에 쓴 사본 수)
    GameObject _current;   // Show로 켠 하나. ShowMany 중엔 null

    public Transform Camera => _camera;

    // 지금 보이는 배경(Show)의 리더 자리. 없으면 null (그 배경엔 리더를 안 세움)
    public LeaderPoint CurrentLeaderPoint => LeaderPointIn(_current);

    // StartScene.PrepareAsync에서 — 커버 뒤에서 미리 받아 두면 고를 때 기다림이 없다
    public async UniTask PreloadAsync(CancellationToken token)
    {
        _current = _default;
        if (_default != null) _shown.Add(_default);
        MoveCameraTo(_default);

        if (_table == null) return;

        foreach (SlotBackgroundTable.Entry entry in _table.Entries)
        {
            GameObject prefab = await LoadAsync(entry.Prefab, token);
            if (prefab != null) _schoolPrefabs[entry.School] = prefab;
        }
        foreach (SlotBackgroundTable.LeaderEntry entry in _table.Leaders)
        {
            if (string.IsNullOrEmpty(entry.LeaderKey)) continue;
            GameObject prefab = await LoadAsync(entry.Prefab, token);
            if (prefab != null) _leaderPrefabs[entry.LeaderKey] = prefab;
        }
    }

    // 비었거나 실패면 null. 같은 래퍼를 여러 줄이 가리켜도 ResourceManager가 한 번만 로드한다(refCount)
    static async UniTask<GameObject> LoadAsync(UnityEngine.AddressableAssets.AssetReferenceGameObject reference, CancellationToken token)
    {
        if (reference == null || !reference.RuntimeKeyIsValid()) return null;
        return await Managers.Resource.LoadAsync<GameObject>(reference.RuntimeKey.ToString(), ResourceScopeType.Scene, token);
    }

    // 슬롯 · 부원 선택 화면 — 그 리더의 배경 하나만 켜고 Main Camera를 Leader 구도로. 켠 배경을 돌려준다
    //  leaderKey == null(빈 슬롯) · 배경 없음 → 기본 배경
    public GameObject Show(string leaderKey)
    {
        GameObject next = GetOrCreate(PrefabFor(leaderKey), 0);
        if (next == null) next = _default;

        if (next != _current || _shown.Count != 1)
        {
            SetShown(next);
            _current = next;
        }
        MoveCameraTo(next);   // 같은 배경이어도 다시 — 부원 화면이 카메라를 옮겨 놨을 수 있다
        return next;
    }

    // 리더 선택 화면 — 열마다 그 리더의 배경을 하나씩 켠다. 같은 배경이 두 번 나오면 두 번째부터 사본.
    //  result[i] = i번 열의 배경 (없으면 null). 기본 배경은 끈다. Main Camera는 그대로
    public void ShowMany(IReadOnlyList<string> leaderKeys, List<GameObject> result)
    {
        result.Clear();
        _useCount.Clear();

        foreach (string key in leaderKeys)
        {
            GameObject prefab = PrefabFor(key);
            GameObject bg = null;
            if (prefab != null)
            {
                _useCount.TryGetValue(prefab, out int used);
                bg = GetOrCreate(prefab, used);
                _useCount[prefab] = used + 1;
            }
            result.Add(bg);
        }

        SetShown(result.ToArray());
        _current = null;
    }

    // 배경 안 표식. 배경이 없거나 표식이 없으면 null
    public CameraPoint CameraPointIn(GameObject background, CameraShot shot)
    {
        Markers m = MarkersOf(background);
        if (m == null) return null;
        return shot == CameraShot.Party ? m.PartyShot : m.LeaderShot;
    }

    public LeaderPoint LeaderPointIn(GameObject background) => MarkersOf(background)?.Leader;

    // order = 0(리더) · 1 · 2
    public MemberPoint MemberPointIn(GameObject background, int order)
    {
        Markers m = MarkersOf(background);
        if (m == null || order < 0 || order >= m.Members.Length) return null;
        return m.Members[order];
    }

    // 리더 표 → 학교 표. 둘 다 없으면 null
    GameObject PrefabFor(string leaderKey)
    {
        if (string.IsNullOrEmpty(leaderKey)) return null;
        if (_leaderPrefabs.TryGetValue(leaderKey, out GameObject byLeader)) return byLeader;
        return _schoolPrefabs.TryGetValue(_catalog.SchoolOf(leaderKey), out GameObject bySchool) ? bySchool : null;
    }

    // 켜진 것들을 next로 바꾼다 — next에 없는 것만 끄고, 새로 켜는 것만 켠다
    void SetShown(params GameObject[] next)
    {
        foreach (GameObject go in _shown)
            if (go != null && System.Array.IndexOf(next, go) < 0) go.SetActive(false);

        _shown.Clear();
        foreach (GameObject go in next)
        {
            if (go == null) continue;
            if (!go.activeSelf) go.SetActive(true);
            _shown.Add(go);
        }
    }

    // 그 프리팹의 copy번 사본. 없으면 만든다 (꺼진 채). prefab == null이면 null
    GameObject GetOrCreate(GameObject prefab, int copy)
    {
        if (prefab == null) return null;
        if (!_copies.TryGetValue(prefab, out List<GameObject> list))
        {
            list = new List<GameObject>();
            _copies[prefab] = list;
        }

        while (list.Count <= copy)
        {
            // 래퍼 프리팹엔 Poolable이 없다 → 1회성으로 만들어 Scene 스코프 장부에 기록
            GameObject go = Managers.Resource.Instantiate(prefab, ResourceScopeType.Scene, transform);
            if (go == null) return null;

            go.transform.position += Vector3.forward * (CopySpacing * list.Count);   // 사본은 Z로 띄움 (0번 = 원래 자리)
            go.SetActive(false);   // 켜는 건 Show · ShowMany가
            list.Add(go);
        }
        return list[copy];
    }

    Markers MarkersOf(GameObject background)
    {
        if (background == null) return null;
        if (_markers.TryGetValue(background, out Markers found)) return found;

        Markers m = new Markers();
        foreach (CameraPoint p in background.GetComponentsInChildren<CameraPoint>(true))
        {
            if (p.Shot == CameraShot.Party) { if (m.PartyShot == null) m.PartyShot = p; }
            else if (m.LeaderShot == null) m.LeaderShot = p;
        }
        m.Leader = background.GetComponentInChildren<LeaderPoint>(true);
        foreach (MemberPoint p in background.GetComponentsInChildren<MemberPoint>(true))
        {
            int i = p.Order;
            if (i >= 0 && i < m.Members.Length && m.Members[i] == null) m.Members[i] = p;
        }

        if (m.LeaderShot == null) GameLog.LogError($"[SlotBackdrop] {background.name}에 CameraPoint(Leader) 없음");
        _markers[background] = m;
        return m;
    }

    // 그 배경의 Leader 구도로 Main Camera를 옮긴다. 표식이 없으면 그대로 둔다 (에러 로그로 드러냄)
    void MoveCameraTo(GameObject background)
    {
        if (_camera == null) return;

        CameraPoint point = CameraPointIn(background, CameraShot.Leader);
        if (point == null) return;

        _camera.SetPositionAndRotation(point.transform.position, point.transform.rotation);
    }
}
