// 풀에서 꺼내고 넣을 때 할 일이 있는 컴포넌트가 구현한다 (설계 문서 5-1 · 5번).
//  둘 다 "비활성 상태"에서 불린다:
//   꺼내기 = OnSpawn → SetActive(true)
//   넣기   = SetActive(false) → OnDespawn
//  Awake = 생성 때 한 번만 하는 조립 / OnEnable = 켜졌을 때 반응만 (초기화 넣지 않기)
public interface IPoolable
{
    void OnSpawn();     // 매번 꺼낼 때: 값 초기화, 이벤트 구독
    void OnDespawn();   // 매번 넣을 때: 구독 해제, 붙잡은 참조 놓기
}
