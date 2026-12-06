// 화면 이름표. 부르는 쪽은 Managers.UI.OpenAsync(ScreenId.X)처럼 "무엇을"만 안다.
//  화면을 추가하면 = 여기 한 줄 + UITable 에셋에 한 줄.
//  주의: 직렬화되는 enum — 중간에 끼워 넣거나 지우면 이미 저장된 표 · 프리팹 값이 밀린다 → 항상 끝에 추가
public enum ScreenId
{
    None = 0,   // 비어 있음 (인스펙터 기본값이 실수로 다른 화면을 가리키지 않게)

    // Start 씬 HUD (씬에 직접 배치 · BaseScene._sceneScreens로 등록)
    StartTitle,    // 슬라이드쇼 · 로고 · TAP TO START
    StartSlots,    // 슬롯 3개
    StartLeader,   // 빈 슬롯 → 리더 고르기
    StartMembers,  // 리더 다음 → 부원 2명 고르기

    // 공용 팝업 (UITable로 연다 · 프리팹 Assets/UI/Prefabs/Popup)
    Confirm,       // C13 확인 창 — Modal. 부르는 쪽은 Popup.ConfirmAsync
    Pause,         // 일시정지 메뉴 — Menu (시간 멈춤)
    Settings,      // 설정 창 4탭 — Menu
}
