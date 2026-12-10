using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;

// 필드 씬의 대표 (docs/08_Field). 지금은 D.U. 시가지 하나 — 맵은 임시로 옛 BackStreetMap 프리팹
//  씬 배치: 맵(프리팹 인스턴스, NavMeshSurface 포함) · SpawnPoint · PlayerController · PlayerCamera(CinemachineCamera)
//           · Main Camera(CinemachineBrain) · HUD 캔버스(F2)
//  파티는 씬 소유가 아니다 — GameSession.Party(Boot에 삶)를 빌려 와서 세우고, 떠날 때 숨긴다
public class FieldScene : BaseScene
{
    [SerializeField] Transform _spawnPoint;   // 처음 설 자리 · 방향 (F4에서 워프 포인트 · 문으로 바뀐다)
    [SerializeField] PlayerController _player;
    [SerializeField] PlayerCamera _camera;
    [SerializeField] string[] _editorTestParty;   // 에디터에서 Field를 바로 재생할 때(세이브 없음)만 쓰는 파티 — 키 최대 3개, 0번 = 리더. 비우면 기본 파티
    [SerializeField] AssetReference _mapScene;   // 가져오기 도구가 만든 맵 씬 (지금은 World_City) — 조각 스트리밍이 생기면 이 칸이 그쪽으로 바뀐다

    SceneInstance _mapInstance;                  // 올려 둔 맵 씬 (떠날 때 돌려줌)

    //  맵부터 올린다 — 파티를 세울 NavMesh가 맵 씬에 있으므로 파티보다 먼저
    //  활성 씬은 Field 그대로 둔다 — 조명 · 새로 만드는 오브젝트가 Field에 속하게
    public override async UniTask PrepareAsync(IProgress<float> progress, CancellationToken token)
    {
        // 맵부터 올린다 — 파티가 설 NavMesh가 맵 씬 안에 있다. 활성 씬은 Field 그대로(조명 · 새 오브젝트가 Field 소속)
        if(_mapScene != null && _mapScene.RuntimeKeyIsValid())
        {
            _mapInstance = await Managers.Resource.LoadSceneAsync(_mapScene);
            progress?.Report(0.4f);
        }

        Party party = GameSession.Party;
        await party.BuildAsync(PartyKeys(), token);
        progress?.Report(0.8f);

        party.PlaceActive(_spawnPoint.position, _spawnPoint.rotation);
        _player.Bind(party);
        _camera.Bind(party);
        progress?.Report(1.0f);
    }

    // 씬 떠나기 직전 — 구독 끊기 → 파티 숨기기 (NavMesh가 내려가기 전에 agent를 끈다)
    //  맵 언로드는 파티를 숨긴 뒤 — agent가 먼저 꺼져 있어야 NavMesh가 내려가도 경고가 안 남. Clear는 기다릴 수 없어 Forget
    public override void Clear()
    {
        _player.Unbind();
        _camera.Unbind();

        GameSession.Party.HideAll();

        // 파티 agent가 꺼진 뒤에 맵(NavMesh)을 내린다. Clear는 기다릴 수 없는 메서드라 Forget
        if(_mapInstance.Scene.IsValid())
        {
            Managers.Resource.UnloadSceneAsync(_mapInstance).Forget();
            _mapInstance = default;
        }
    }

    // ESC인데 닫을 창이 없음 → 일시정지
    public override void OnBack()
    {
        Managers.UI.OpenAsync(ScreenId.Pause).Forget();
    }

    // 출전할 3명 (0번 = 리더)
    //  세이브가 있으면 마지막 파티, 없으면(에디터에서 Field를 바로 재생) 테스트 파티 — 세이브를 안 만들므로 저장도 안 됨
    //   테스트 파티 = 에디터에서는 인스펙터의 _editorTestParty(빈 칸은 무시), 그것도 비었거나 빌드면 기본 파티(DefaultLeader + 추천 2명)
    IReadOnlyList<string> PartyKeys()
    {
        if(GameSession.HasSaveData && GameSession.SaveData.LastParty.Count > 0)
        {
            return GameSession.SaveData.LastParty;
        }

#if UNITY_EDITOR
        List<string> test = new List<string>();
        if(_editorTestParty != null)
        {
            foreach(string key in _editorTestParty)
            {
                if(!string.IsNullOrWhiteSpace(key) && test.Count < 3) test.Add(key.Trim());
            }
        }
        if(test.Count > 0) return test;
#endif

        List<string> start = new List<string>();
        
        start.Add(StartingRoster.DefaultLeader);
        start.AddRange(StartingRoster.RecommendedFor(start[0]));

        return start;
    }
}
