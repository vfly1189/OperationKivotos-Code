using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

// 슬롯 하나의 요약 — Start 화면이 그리는 데 필요한 만큼만 (전체 세이브 데이터가 아님)
public readonly struct SlotSummary
{
    public readonly int Index;          // 0 ~ 2
    public readonly bool IsEmpty;
    public readonly string LeaderKey;   // 비었으면 null. 캐릭터 데이터 체계가 생기면 그 타입으로 바꾼다
    public readonly int OwnedCount;     // 보유 캐릭터 수 (카드의 "부원 N명")
    public readonly DateTime SavedAtUtc;   // 마지막 저장 시각 (카드에는 현지 시각으로)

    public SlotSummary(int index, bool isEmpty, string leaderKey, int ownedCount = 0, DateTime savedAtUtc = default)
    {
        Index = index;
        IsEmpty = isEmpty;
        LeaderKey = leaderKey;
        OwnedCount = ownedCount;
        SavedAtUtc = savedAtUtc;
    }
}

// 슬롯 요약을 어디서 읽는지 감춘 자리. 구현 = SaveSlots (세이브 파일)
//  슬롯 화면은 요약만 받는다 → 세이브 구현이 바뀌어도 화면 쪽 코드는 그대로
public interface ISlotSource
{
    public const int SlotCount = 3;

    UniTask<IReadOnlyList<SlotSummary>> LoadSummariesAsync(CancellationToken token);
}
