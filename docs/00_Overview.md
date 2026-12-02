# Operation Kivotos — 기획 개요

> 2026-12 기획 재정비 시작. 이전 문서(포트폴리오 3주제: 리소스 · 전투 · 필드, 구 GDD · ROADMAP)는 [Portfolio2026/](Portfolio2026/)에 그대로 보관한다. 새 기획은 이 폴더에서 다시 쓴다.

## 한 줄 컨셉

여러 맵이 그물처럼 이어진 **반(半)오픈월드**에서, 4인 파티로 필드를 사냥 · 수집하며 성장하는 쿼터뷰 액션 RPG.

## 목차

| 번호 | 주제 | 문서 | 상태 |
|---|---|---|---|
| 01 | 게임 전체 루프 | [01_GameLoop/GameLoop_Draft.md](01_GameLoop/GameLoop_Draft.md) | 초기 컨셉 합의 |
| 02 | 맵 전환 | [02_MapTransition/MapTransition_Design.md](02_MapTransition/MapTransition_Design.md) | 방식 확정, 세부 설계 중 |
| 03 | 룩데브 (셰이더 · 분위기) | [03_LookDev/LookDev.md](03_LookDev/LookDev.md) · [최종 구조 PDF](03_LookDev/LookDev_Final.pdf) | 1차 완료 (블루 아카이브 톤) |

## 결정 로그

| 날짜 | 결정 | 근거 문서 |
|---|---|---|
| 2026-12-01 | 구 docs 전체를 `docs/Portfolio2026/`로 이동, 새 docs는 번호 문서 + 주제별 폴더, 형식은 md | — |
| 2026-12-01 | 게임 루프 기본 방향 8개 확정 (맵 이동 · 거점 · 필드 콘텐츠 · 해금 · 연결 모양 · 동기 · 필드 전투 · 전멸) | [01_GameLoop](01_GameLoop/GameLoop_Draft.md) 1절 |
| 2026-12-01 | 게임 루프 초안을 초기 컨셉으로 합의 (만들면서 수정) | [01_GameLoop](01_GameLoop/GameLoop_Draft.md) |
| 2026-12-01 | 초반 맵 = 기존 맵 prefab 오브젝트 재배치로 제작, 원래 분위기 유지 | [01_GameLoop](01_GameLoop/GameLoop_Draft.md) 6절 1번 |
| 2026-12-01 | 맵 전환 = 맵마다 씬 (A). 라이트맵 · 조명이 씬 단위라서. 전환 시간이 기준을 넘으면 Additive(B)로 | [02_MapTransition](02_MapTransition/MapTransition_Design.md) 1절 |
| 2026-12-02 | 룩데브 1차 완료 — 블루 아카이브 톤(캐릭터 원색 · 진한 무채색 그늘 · 자리 색 외곽선), 모든 씬 LookRig 적용 | [03_LookDev](03_LookDev/Shader_History.md) |
