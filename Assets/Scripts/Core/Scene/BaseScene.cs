using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 콘텐츠 씬의 대표 컴포넌트. 씬의 "루트 오브젝트"에 하나 붙인다 (전환 담당이 루트에서 찾음).
//
//  계약 (문서 4번 주의):
//   - Awake / Start에서 스스로 게임을 시작하지 않는다. (자기 컴포넌트 참조 잡기 정도만)
//   - 전환 담당이 PrepareAsync를 부른다 = "준비해"
//   - PrepareAsync가 끝나 반환된다 = "준비 끝" → 그 뒤에 커버가 꺼진다
public abstract class BaseScene : MonoBehaviour
{
    // UI (docs/06_UI 9장 B) — 이 씬의 Game 층 캔버스와 그 밑 HUD 화면들. 전환 담당이 Prepare 뒤에 UI.RegisterScene으로 넘긴다
    //  (씬이 직접 등록하지 않음 = 빠뜨릴 수 없음)
    [SerializeField] Canvas _hudCanvas;
    [SerializeField] List<UIScreen> _sceneScreens = new List<UIScreen>();

    public Canvas HudCanvas => _hudCanvas;
    public IReadOnlyList<UIScreen> SceneScreens => _sceneScreens;

    // 런타임 루트 로드(파티 3명 등) · 풀 채우기 같은 "플레이 가능하게 만드는" 일을 여기서.
    //  리소스는 ResourceScopeType.Scene(또는 Party)으로 로드한다.
    //  progress = 준비 진행률 0~1 (커버 바의 뒤쪽 절반 50~100%). 할 일이 끝날 때마다 progress?.Report(…)
    public abstract UniTask PrepareAsync(IProgress<float> progress, CancellationToken token);

    // 커버가 다 걷힌 직후 — 플레이어가 화면을 처음 보는 순간. 전환 담당이 부른다
    //  소리 재생 · 연출 시작처럼 "보이기 시작할 때" 할 일은 여기서.
    //  Prepare에서 로드까지만 해 두고 재생은 여기서 하면, 커버 뒤에서 소리가 먼저 나오지 않는다
    public virtual void OnSceneShown() { }

    // 씬을 떠나기 직전, 씬 고유 정리 (구독 해제 등). 리소스 해제는 여기서 하지 않는다 — 스코프가 한다.
    public virtual void Clear() { }

    // ESC가 눌렸는데 닫을 창이 없을 때 (UIManager.Back()이 false) — UIBackInput이 부른다
    //  씬마다 뜻이 다르다: 콘텐츠 씬 = 일시정지 열기 / Start = 지금 단계에서 한 칸 뒤로(타이틀이면 종료 확인)
    //  힌트(기본 동작을 정한다면): Managers.UI.OpenAsync(ScreenId.Pause).Forget();
    //   - 반환값을 안 쓰는 async 호출 = .Forget()
    //   - Start처럼 다른 뜻이면 override
    public virtual void OnBack() { }
}
