using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

// 세이브 슬롯 규칙 — 슬롯 번호 ↔ 파일 이름, 새 세이브 만들기, 요약 만들기.
//  파일을 실제로 읽고 쓰는 건 Managers.Save (Core). 여기는 "무엇을 어느 파일에"만 안다
//  Start 씬은 ISlotSource로만 본다 (요약). 세이브 전체는 LoadAsync로
public sealed class SaveSlots : ISlotSource
{
    // 슬롯 번호 → 파일 이름 / 범위 확인
    static string FileOf(int slot) => $"slot_{slot}.json";

    static bool IsValid(int slot) => slot >= 0 && slot < ISlotSource.SlotCount;

    // 슬롯 3개 요약. 파일이 없거나 못 읽으면 빈 슬롯
    //  (세이브 파일이 작아서 통째로 읽는다. 커지면 요약만 따로 저장하는 쪽으로)
    public async UniTask<IReadOnlyList<SlotSummary>> LoadSummariesAsync(CancellationToken token)
    {
        List<SlotSummary> list = new List<SlotSummary>(ISlotSource.SlotCount);
        for (int i = 0; i < ISlotSource.SlotCount; i++)
        {
            SaveData data = await Managers.Save.LoadAsync<SaveData>(FileOf(i));
            token.ThrowIfCancellationRequested();

            list.Add(data == null
                ? new SlotSummary(i, true, null)
                : new SlotSummary(i, false, data.LeaderKey, data.OwnedCharacters?.Count ?? 0, data.SavedAtUtc));
        }
        return list;
    }

    // 세이브 전체. 없으면 null
    public UniTask<SaveData> LoadAsync(int slot)
    {
        if (!IsValid(slot)) return UniTask.FromResult<SaveData>(null);
        return Managers.Save.LoadAsync<SaveData>(FileOf(slot));
    }

    // 새 세이브 내용만 만든다 (저장은 안 함 — 부르는 쪽이 SaveAsync)
    //  처음 가진 캐릭터 = 리더 + 고른 부원 (리더가 맨 앞, 중복 · 빈 키 빼고)
    public static SaveData CreateNew(string leaderKey, IReadOnlyList<string> members)
    {
        List<string> owned = new List<string> { leaderKey };
        if (members != null)
            foreach (string key in members)
                if (!string.IsNullOrEmpty(key) && !owned.Contains(key)) owned.Add(key);

        return new SaveData
        {
            LeaderKey = leaderKey,
            OwnedCharacters = owned,
            LastParty = new List<string>(owned),   // 처음 파티 = 처음 가진 캐릭터 (3명)
        };
    }

    // 저장 시각을 찍고 저장. 반환 false = 실패 (옛 파일은 그대로)
    public UniTask<bool> SaveAsync(int slot, SaveData data)
    {
        if (!IsValid(slot) || data == null) return UniTask.FromResult(false);

        data.Version = SaveData.CurrentVersion;
        data.SavedAtUtc = System.DateTime.UtcNow;
        return Managers.Save.SaveAsync(FileOf(slot), data);
    }

    // 슬롯 파일 지우기 (.bak 포함)
    public void Delete(int slot)
    {
        if (IsValid(slot)) Managers.Save.Delete(FileOf(slot));
    }
}
