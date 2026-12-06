using Cysharp.Threading.Tasks;
using UnityEngine;

// "지금 플레이 중인 세이브 슬롯" 하나. Start 씬이 정하고, 다음 씬들(필드 · 던전)이 읽는다.
//  씬은 오가도 이 값은 남아야 하므로 씬 오브젝트가 아니라 static
//
//  Core(Managers)에 안 넣은 이유: Core는 게임 데이터(SaveData)를 모른다
public static class GameSession
{
    static readonly SaveSlots Slots = new SaveSlots();

    public static int Slot { get; private set; } = -1;
    public static SaveData SaveData { get; private set; }   // 고른 세이브 파일(slot_N.json)의 내용 — 메모리 쪽이 기준, 파일은 저장할 때만 씀

    public static bool HasSaveData => SaveData != null;

    // 출전 파티 3명 (docs/08_Field). 씬을 넘어 산다 — 인스턴스는 Party 스코프라 Boot 씬에 있다
    //  해체(Party.Clear)는 End에서 하지 않는다: End는 재생 시작 리셋에서도 불려 Managers가 없을 수 있음
    //  → Start로 돌아가는 쪽(StartScene Prepare)이 부른다 (F1 범위 밖, 지금은 Start 복귀 경로가 없음)
    public static Party Party { get; private set; } = new Party();

    // Start 씬이 슬롯을 고른 뒤 부른다
    public static void Begin(int slot, SaveData data)
    {
        Slot = slot;
        SaveData = data;
    }

    // 지금 세이브 내용을 지금 슬롯에 저장. 세이브가 없으면 false
    //  (저장하는 동안 SaveData를 바꾸지 않는다 — 스레드 풀에서 같은 객체를 직렬화 중)
    public static UniTask<bool> SaveAsync()
    {
        if (!HasSaveData) return UniTask.FromResult(false);
        return Slots.SaveAsync(Slot, SaveData);
    }

    // 세이브 슬롯에서 나가기 (Start로 돌아갈 때 등)
    public static void End()
    {
        Slot = -1;
        SaveData = null;
    }

    // 재생 시작마다 비움 (도메인 리로드를 꺼도 지난 재생의 세이브가 남지 않게)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        End();
        Party = new Party();   // 지난 재생의 파티 목록(이미 파괴된 인스턴스)이 남지 않게
    }
}
