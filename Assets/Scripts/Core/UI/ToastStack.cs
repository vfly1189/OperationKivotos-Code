using UnityEngine;

// 토스트 종류 = 왼쪽 아이콘만 다르다 (색은 전부 같음 — 학교색 한 색 원칙)
public enum ToastKind
{
    Done,      // 체크 — "저장했어요"
    Info,      // i — 안내
    Warning,   // ! — 못 하는 일을 시도했을 때
}

// 토스트 묶음 (UI_Concept C19). Boot 씬 Canvas_Toast 밑에 하나. UIManager.ShowToast만 부른다.
//  줄 3개를 미리 깔아 두고 돌려 쓴다 — 생성 · 파괴가 없어서 풀도 필요 없다 (최대 3개라는 규칙 = 줄 3개)
//  _items[0] = 맨 위(새 것) 자리. 새 토스트가 오면 내용이 한 칸씩 아래로 밀리고, 넘친 맨 아래는 버린다
//  시간은 멈춤(timeScale 0)과 상관없이 흘러야 한다 — 일시정지 중에도 "저장했어요"는 사라져야 함
public class ToastStack : MonoBehaviour
{
    [SerializeField] ToastItem[] _items;        // 위 → 아래 3줄 (빌더가 연결)
    [SerializeField] float _seconds = 2.5f;     // 떠 있는 시간
    [SerializeField] Sprite _iconDone;
    [SerializeField] Sprite _iconInfo;
    [SerializeField] Sprite _iconWarning;

    // 시작할 때 전부 숨김
    //  힌트: foreach (ToastItem item in _items) item.Hide();
    void Awake()
    {
    }

    // 새 토스트를 맨 위에
    //  힌트 순서
    //   1. 아래에서 위로 돌며 i-1의 내용을 i로 복사 (ToastItem.CopyFrom) — 맨 아래 것은 덮여서 사라짐
    //   2. _items[0].Set(text, IconOf(kind), _seconds)
    //  토스트가 위로 쌓이는 모양 = "새 것이 위" (시안 7쪽)
    public void Show(string text, ToastKind kind)
    {
    }

    // 남은 시간 줄이기 — Time.unscaledDeltaTime (일시정지 중에도 흐름)
    //  힌트: 켜진 줄마다 item.Tick(dt)가 true(시간 끝)면 item.Hide()
    //  사라질 때 트윈 없음 = 즉시 (UI_Concept 9장)
    //  빈 칸이 생겨도 위로 당기지 않는다 — 자리가 움직이면 읽던 글이 튄다
    void Update()
    {
    }

    // 힌트: switch (kind) → _iconDone / _iconInfo / _iconWarning
    Sprite IconOf(ToastKind kind)
    {
        return null;
    }
}
