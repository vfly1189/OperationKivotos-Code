using System;
using System.Collections.Generic;

// 세이브 슬롯 하나의 내용. 파일 하나(slot_N.json)로 통째로 저장된다.
//  지금은 최소 내용만: 리더 · 가진 캐릭터 · 마지막 파티 · 저장 시각
//  (캐릭터별 레벨 · 장비 등은 docs/04_PartySelect/PartySelect_Flow.md 설계대로 나중에 칸을 늘린다)
//
//  캐릭터는 문자열 키("Hoshino")로 적는다 — 캐릭터 데이터 순서가 바뀌어도 세이브가 안 깨지게
[Serializable]
public class SaveData
{
    // 칸 구성이 바뀔 때마다 올린다. 읽을 때 옛 버전이면 고쳐 쓰기(마이그레이션)할 자리
    public const int CurrentVersion = 1;

    public int Version = CurrentVersion;
    public string LeaderKey;                                  // 슬롯 목록에 보이는 대표 캐릭터
    public List<string> OwnedCharacters = new List<string>(); // 해금된 캐릭터
    public List<string> LastParty = new List<string>();       // 마지막으로 고른 3인 (0번 = 리더)
    public DateTime SavedAtUtc;                               // 저장할 때 SaveSlots가 채움
}
