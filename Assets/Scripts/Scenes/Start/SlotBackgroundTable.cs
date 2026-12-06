using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

// Start 씬 3D 배경 연결표 (SceneTable과 같은 모양).
//  찾는 순서 = 리더 키 → 그 리더의 학교 → 없음(기본 배경)
//   - 리더 표(_leaders): 리더마다 따로 지정한 배경. 비어 있으면 학교 배경을 같이 쓴다
//   - 학교 표(_entries): 학교 기본 배경
//  배경 = "래퍼 프리팹": 루트 밑에 맵을 무대 원점에 맞춰 놓고 맵 자체 조명은 꺼 둔 것.
//  → 위치 · 회전 · 표식(CameraPoint · LeaderPoint · MemberPoint)은 프리팹에서 에디터로 맞춘다 (코드 · 표에 숫자 없음)
//  AssetReference(소프트)라 이 표를 들고 있어도 맵이 딸려 오지 않는다 — 로드는 SlotBackdrop.PreloadAsync
[CreateAssetMenu(menuName = "Data/SlotBackgroundTable")]
public class SlotBackgroundTable : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        [SerializeField] School _school;
        [SerializeField] AssetReferenceGameObject _prefab;

        public School School => _school;
        public AssetReferenceGameObject Prefab => _prefab;
    }

    [Serializable]
    public struct LeaderEntry
    {
        [SerializeField] string _leaderKey;   // "Hoshino"
        [SerializeField] AssetReferenceGameObject _prefab;

        public string LeaderKey => _leaderKey;
        public AssetReferenceGameObject Prefab => _prefab;
    }

    [SerializeField] List<Entry> _entries = new List<Entry>();
    [SerializeField] List<LeaderEntry> _leaders = new List<LeaderEntry>();

    public IReadOnlyList<Entry> Entries => _entries;
    public IReadOnlyList<LeaderEntry> Leaders => _leaders;
}
