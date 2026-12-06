using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

// SceneId → 씬 에셋 연결표. 부팅 때 Global 스코프로 로드된다.
//  씬은 AssetReference(소프트) — 이 표를 로드해도 씬들이 딸려 오지 않는다 (문서 2번 A·C).
[CreateAssetMenu(menuName = "Data/SceneTable")]
public class SceneTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        [SerializeField] SceneId _id;
        [SerializeField] AssetReference _scene;   // 인스펙터에 씬 에셋을 끌어다 놓는다

        public SceneId Id => _id;
        public AssetReference Scene => _scene;
    }

    [SerializeField] SceneId _firstScene = SceneId.Start;   // 빌드에서 부팅 후 처음 갈 씬
    [SerializeField] List<Entry> _entries = new List<Entry>();

    public SceneId FirstScene => _firstScene;

    // id에 연결된 씬 에셋. 표에 없으면 false
    public bool TryGet(SceneId id, out AssetReference scene)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Id == id)
            {
                scene = entry.Scene;
                return true;
            }
        }

        scene = null;
        return false;
    }

    // 에디터 진입용: "재생 직전에 열려 있던 씬"의 GUID로 SceneId를 찾는다.
    //  못 찾으면 false (Boot 자체이거나 표에 없는 씬)
    public bool TryFindByGuid(string guid, out SceneId id)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Scene.AssetGUID == guid)
            {
                id = entry.Id;
                return true;
            }
        }

        id = default;
        return false;
    }
}
