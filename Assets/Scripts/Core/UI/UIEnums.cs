// UI 설계 문서(docs/06_UI) 의 세 가지 축. 화면마다 UITable 한 줄에 적는다.

// 층 — 아래에서 위로. 숫자 = Boot 캔버스 정렬 번호와 같은 순서 (Game만 콘텐츠 씬 캔버스)
public enum UILayer
{
    Game,       // HUD. 콘텐츠 씬 자기 캔버스(0). 표로 열지 않고 BaseScene이 등록한다
    GameMenu,   // 게임 보면서 쓰는 창 (NPC 대화 등). Boot Canvas 100
    Menu,       // 게임을 가리는 메뉴 (인벤 등). Boot Canvas 200 — 열려 있으면 Game · GameMenu를 숨긴다
    Modal,      // 확인 창. Boot Canvas 300
}

// 맨 위 화면이 정하는 입력 상태 (결정: 지금은 칸만, 실제 전환은 입력 매니저 때)
public enum InputMode
{
    Game,        // 게임 입력만
    GameAndUI,   // 둘 다 (GameMenu 층 창)
    UIOnly,      // UI만 (Menu · Modal)
}

// 캐시 정책 → 스코프가 여기서 저절로 정해진다 (문서 9장 C)
public enum CachePolicy
{
    Destroy,      // 닫으면 파괴. Popup 스코프 (마지막 Destroy 화면이 닫힐 때 스코프도 닫힘)
    KeepHidden,   // 닫으면 숨김만. Scene 스코프 (씬 전환 때 사라짐)
    Preload,      // KeepHidden + 씬 준비(PrepareAsync) 때 미리 로드. Scene 스코프
}
