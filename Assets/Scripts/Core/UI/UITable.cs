using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

// ScreenId → 화면 정의 표. 부팅 때 Global 스코프로 로드된다 (SceneTable과 같은 모양).
//  프리팹은 AssetReference(소프트) — 표를 로드해도 화면들이 딸려 오지 않는다.
//  Game 층(HUD)은 이 표에 넣지 않는다 — 콘텐츠 씬에 직접 놓고 BaseScene이 등록한다.
[CreateAssetMenu(menuName = "Data/UITable")]
public class UITable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        [SerializeField] ScreenId _id;
        [SerializeField] AssetReferenceGameObject _prefab;   // UIScreen이 붙은 프리팹
        [SerializeField] UILayer _layer;
        [SerializeField] InputMode _input;
        [SerializeField] CachePolicy _cache;
        [SerializeField] bool _closeOnBack;                  // ESC(Back)로 닫히나. 확인 창 등은 false

        public ScreenId Id => _id;
        public AssetReferenceGameObject Prefab => _prefab;
        public UILayer Layer => _layer;
        public InputMode InputMode => _input;
        public CachePolicy Cache => _cache;
        public bool CloseOnBack => _closeOnBack;
    }

    [SerializeField] List<Entry> _entries = new List<Entry>();

    // id에 해당하는 표 한 줄. 없으면 false
    public bool TryGet(ScreenId id, out Entry entry)
    {
        foreach (Entry e in _entries)
        {
            if (e.Id == id)
            {
                entry = e;
                return true;
            }
        }

        entry = default;
        return false;
    }
}
