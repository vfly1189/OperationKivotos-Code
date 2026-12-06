using System.Collections.Generic;
using UnityEngine;

// 부원 선택 화면의 3D 무대 — 리더 배경에 리더 + 고른 부원 2명을 세운다. Main Camera 하나로 화면 전체에 그린다.
//  - 자리: 리더 = MemberPoint 0 (없으면 LeaderPoint), 부원 = MemberPoint 1 · 2. 카메라 = CameraPoint(Party 구도)
//  - 배경에 Party 표식이 없으면 대신 계산한다 (표식을 찍으면 아래 값은 안 쓰임):
//      카메라 = Leader 구도에서 뒤로 _fallbackPullBack m
//      부원 n번 = 리더 자리에서 (카메라 기준 오른쪽 _fallbackStep.x, 안쪽 _fallbackStep.y) × n
//  - 부원 모델은 고를 때 받는다. 받는 동안 파티가 또 바뀌면 늦게 온 결과는 버린다 (_version)
public class MemberSelectStage : MonoBehaviour
{
    [SerializeField] SlotBackdrop _backdrop;
    [SerializeField] SlotLeaderStage _models;
    [SerializeField] float _fallbackPullBack = 2.6f;
    [SerializeField] Vector2 _fallbackStep = new Vector2(0.6f, 0.8f);   // 2.6m · (0.6, 0.8) = 화면 x 0.70 · 0.79 · 0.87 (아비도스 배경 기준)

    readonly Vector3[] _memberPositions = new Vector3[StartingRoster.MemberCount];
    readonly HashSet<string> _keep = new HashSet<string>();
    string _leader;
    Vector3 _lookFrom;
    int _version;     // SetMembers · Hide마다 올림 — 받기를 기다리던 옛 요청을 알아보는 번호
    bool _shown;

    // 리더 배경 · 카메라 · 리더. 부원은 SetMembers로 (화면이 열리면서 바로 부른다)
    public void Show(string leaderKey)
    {
        _shown = true;
        _version++;
        _leader = leaderKey;

        GameObject background = _backdrop.Show(leaderKey);   // 배경 켜고 Main Camera를 Leader 구도로
        Transform cam = _backdrop.Camera;

        CameraPoint party = _backdrop.CameraPointIn(background, CameraShot.Party);
        if (cam != null)
        {
            if (party != null) cam.SetPositionAndRotation(party.transform.position, party.transform.rotation);
            else cam.position -= cam.forward * _fallbackPullBack;
            _lookFrom = cam.position;
        }

        // 리더 자리 = 부원 화면용 0번 표식 → 없으면 슬롯 화면의 리더 자리
        MemberPoint leaderSpot = _backdrop.MemberPointIn(background, 0);
        LeaderPoint leaderPoint = _backdrop.LeaderPointIn(background);
        bool hasLeaderSpot = leaderSpot != null || leaderPoint != null;
        Vector3 leaderPos = leaderSpot != null ? leaderSpot.transform.position
                          : leaderPoint != null ? leaderPoint.transform.position : Vector3.zero;

        // 카메라 기준 수평 오른쪽 · 안쪽 (부원 자리 대신 계산용)
        Vector3 right = cam != null ? Flat(cam.right) : Vector3.right;
        Vector3 inward = cam != null ? Flat(cam.forward) : Vector3.forward;
        for (int i = 0; i < _memberPositions.Length; i++)
        {
            MemberPoint point = _backdrop.MemberPointIn(background, i + 1);
            _memberPositions[i] = point != null
                ? point.transform.position
                : leaderPos + (right * _fallbackStep.x + inward * _fallbackStep.y) * (i + 1);
        }

        _models.HideAll();
        if (hasLeaderSpot) _models.Place(leaderKey, leaderPos, _lookFrom);
    }

    // 파티가 바뀔 때마다 (순서 = 자리 순서). 빠진 부원은 끄고, 남은 부원은 자기 순번 자리로 옮긴다
    public void SetMembers(IReadOnlyList<string> members)
    {
        if (!_shown) return;
        int version = ++_version;

        _keep.Clear();
        _keep.Add(_leader);
        foreach (string key in members) _keep.Add(key);
        _models.HideOthers(_keep);

        int count = Mathf.Min(members.Count, _memberPositions.Length);
        for (int i = 0; i < count; i++)
        {
            if (_models.IsLoaded(members[i])) _models.Place(members[i], _memberPositions[i], _lookFrom);
            else PlaceWhenLoadedAsync(members[i], i, version).Forget();
        }
    }

    // 받은 뒤 세운다. 기다리는 동안 파티가 바뀌었으면(버전이 다름) 버린다 — 최신 SetMembers가 다시 맡음
    async Cysharp.Threading.Tasks.UniTaskVoid PlaceWhenLoadedAsync(string key, int slot, int version)
    {
        bool loaded = await _models.LoadAsync(key, destroyCancellationToken);
        if (!loaded || version != _version || !_shown) return;
        _models.Place(key, _memberPositions[slot], _lookFrom);
    }

    // 다른 화면으로 — 받고 있던 결과는 버린다. 모델 · 배경 · 카메라는 다음 화면이 바꾼다
    public void Hide()
    {
        _shown = false;
        _version++;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }
}
