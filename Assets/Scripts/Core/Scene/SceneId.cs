// 콘텐츠 씬 종류. 코드는 이 값으로 전환을 요청한다.
//  실제 씬 에셋과의 연결은 SceneTable(SO)이 한다.
//  주의: SceneTable에 int로 저장되므로 새 값은 맨 끝에만 추가한다.
//  (씬 이름 규칙 "종류_이름"은 아직 미확정 — 확정되면 값 이름도 맞춘다)
public enum SceneId
{
    Start,
    PartySelect,   // 흐름에서 빠짐 (Start에서 리더 · 부원을 고름). int로 저장돼서 자리만 남겨 둔다
    Field,
}
