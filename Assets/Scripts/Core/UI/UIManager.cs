using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// UI 창구 하나 (docs/06_UI 설계). Managers.UI로 접근한다.
//  하는 일: 층마다 스택 · 열기/닫기/뒤로 · 맨 위 화면 추적 · 씬 화면(HUD) 등록/정리 · 캐시 정책대로 생성/파괴
//  안 하는 일(이번 범위 밖): 입력 전환(InputMode는 기록만) · ESC 듣기(입력 매니저가 Back()을 부를 예정)
//
//  화면끼리 직접 부르지 않는다 — 전부 이 클래스를 거친다.
public class UIManager
{
    const string UITableAddress = "UITable";   // UITable 에셋의 Addressable 주소

    UITable _table;

    // Boot 캔버스 (Managers 인스펙터에서 받음). Game 층 캔버스는 씬마다 RegisterScene으로 받는다
    readonly Dictionary<UILayer, Canvas> _canvases = new Dictionary<UILayer, Canvas>();

    // 층마다 열린 화면. 끝 = 맨 위. Stack 대신 List — 맨 위가 아닌 창도 Close로 빼낼 수 있어야 해서
    readonly Dictionary<UILayer, List<UIScreen>> _stacks = new Dictionary<UILayer, List<UIScreen>>();

    // 닫혀도 숨겨만 둔 화면 (KeepHidden · Preload). 다시 열면 재사용. 씬 전환 때 비움
    readonly Dictionary<ScreenId, UIScreen> _hidden = new Dictionary<ScreenId, UIScreen>();

    // 지금 씬의 HUD 화면 (Game 층). RegisterScene ~ ClearScene 동안만
    readonly Dictionary<ScreenId, UIScreen> _sceneScreens = new Dictionary<ScreenId, UIScreen>();

    readonly HashSet<ScreenId> _loading = new HashSet<ScreenId>();   // 로드 중 같은 화면 두 번 열기 방지
    int _popupCount;   // 살아 있는 Destroy 정책 화면 수. 0이 되면 Popup 스코프를 닫는다

    UIScreen _top;     // 맨 위 화면 (Game 층 제외). null = 창 없음 = 게임 조작 중

    ToastStack _toast; // 토스트 — 스택 밖 전용 캔버스(Boot Canvas_Toast 400). 맨 위 · 뒤로 · 시간 계산에 안 들어감

    // 창 층을 위에서부터. Game(HUD)은 일부러 뺌 — RefreshTop · Back · ClearScene이 같이 쓴다
    //  enum 숫자 순서에 기대지 않고 순서를 여기 한 줄에 적어 둔다 (층이 끼어들어도 이 줄만 고치면 됨)
    static readonly UILayer[] WindowLayersTopDown = { UILayer.Modal, UILayer.Menu, UILayer.GameMenu };

    // 부팅 ①단계 (동기). Managers.Awake에서
    public void Init(Canvas gameMenu, Canvas menu, Canvas modal, ToastStack toast)
    {
        _toast = toast;

        _canvases.Add(UILayer.Modal, modal);
        _canvases.Add(UILayer.Menu, menu);
        _canvases.Add(UILayer.GameMenu, gameMenu);

        _stacks[UILayer.Game] = new List<UIScreen>();
        _stacks[UILayer.Menu] = new List<UIScreen>();
        _stacks[UILayer.GameMenu] = new List<UIScreen>();
        _stacks[UILayer.Modal] = new List<UIScreen>();
    }

    // 부팅 ②단계: Global 스코프로 UITable 로드. SceneTransition.InitAsync와 같은 모양
    public async UniTask InitAsync(CancellationToken token)
    {
        _table = await Managers.Resource.LoadAsync<UITable>(UITableAddress, ResourceScopeType.Global, token);

        if (_table == null) GameLog.LogError("UIManager.InitAsync : Table 못 불러옴");
    }

    #region 열기 · 닫기 · 뒤로

    // 화면 열기. 반환 = 열린 화면 (실패하면 null)
    //  순서: HUD면 보이기만 → 표에서 정의 찾기 → 이미 열려 있으면 맨 위로 → 숨긴 것 재사용 또는 새로 만들기
    //  → 표 값 복사 → 스택에 올리고 Open → 맨 위 · 층 숨김 · 시간 다시 계산
    public async UniTask<UIScreen> OpenAsync(ScreenId id, CancellationToken token = default)
    {
        // 1. HUD — 씬에 이미 있는 화면. 스택에 안 넣고 보이기만
        if (_sceneScreens.TryGetValue(id, out UIScreen hud))
        {
            if (hud != null) hud.Open();
            return hud;
        }

        // 2. 표에서 정의 찾기
        if (_table == null || !_table.TryGet(id, out UITable.Entry entry))
        {
            GameLog.LogError($"UIManager.OpenAsync : 표에 없는 화면 {id}");
            return null;
        }
        if (entry.Layer == UILayer.Game)
        {
            GameLog.LogError($"UIManager.OpenAsync : {id} — Game 층은 표로 열지 않음 (씬 HUD로 등록)");
            return null;
        }

        // 3. 이미 열려 있으면 새로 만들지 않고 그 층 맨 위로
        List<UIScreen> stack = _stacks[entry.Layer];
        UIScreen opened = FindInStack(stack, id);
        if (opened != null)
        {
            stack.Remove(opened);
            stack.Add(opened);
            opened.transform.SetAsLastSibling();   // 같은 캔버스 안 그리는 순서 = 형제 순서
            RefreshTop();
            return opened;
        }

        // 4. 숨겨 둔 것 재사용, 없으면 새로 만들기
        if (_loading.Contains(id))
        {
            GameLog.LogWarning($"UIManager.OpenAsync : {id} 로드 중에 또 열기 요청 — 무시");
            return null;
        }
        if (!_hidden.Remove(id, out UIScreen screen) || screen == null)
        {
            screen = await CreateAsync(entry, token);
            // await 동안 씬 전환이 지나가 스코프가 닫혔으면 인스턴스가 이미 파괴됐을 수 있다
            if (screen == null) return null;
        }

        // 5. 표 값 복사 — 화면은 자기 정의를 표에서 받는다
        screen.Layer = entry.Layer;
        screen.InputMode = entry.InputMode;
        screen.Cache = entry.Cache;
        screen.CloseOnBack = entry.CloseOnBack;

        // 6 · 7. 스택 맨 위에 올리고 열기
        stack.Add(screen);
        screen.transform.SetAsLastSibling();
        screen.Open();

        // 8. 맨 위 · 층 숨김 · 시간 다시 계산
        RefreshTop();
        RefreshLayerVisibility();
        RefreshTimeScale();
        return screen;
    }

    // 화면 닫기. 맨 위가 아니어도 닫을 수 있다. 닫은 뒤 캐시 정책대로 보관 또는 파괴
    public void Close(UIScreen screen)
    {
        if (screen == null || !screen.IsOpen) return;

        // HUD는 숨기기만 (스택 · 캐시 정책 밖)
        if (screen.Layer == UILayer.Game)
        {
            screen.Close();
            return;
        }

        if (!_stacks[screen.Layer].Remove(screen))
        {
            GameLog.LogWarning($"UIManager.Close : {screen.Id} — UIManager가 연 화면이 아님");
            return;
        }

        screen.Close();      // OnDeactivate(맨 위였다면) → OnClose → 숨김
        Release(screen);     // 캐시 정책대로 보관 또는 파괴

        RefreshTop();
        RefreshLayerVisibility();
        RefreshTimeScale();
    }

    // ESC 한 번. 위 층부터 내려가며 "CloseOnBack인 맨 위 창" 하나를 닫는다
    //  맨 위가 CloseOnBack이 아니면(확인 창 등) 아래 층도 안 건드린다 — 확인 창이 떠 있는데 뒤 창이 닫히면 안 됨
    //  반환 false = 닫을 게 없음 → 부르는 쪽(입력 매니저)이 일시정지 메뉴 열기 등을 정한다
    public bool Back()
    {
        foreach (UILayer layer in WindowLayersTopDown)
        {
            List<UIScreen> stack = _stacks[layer];
            if (stack.Count == 0) continue;           // 빈 층은 건너뛰고 아래 층으로

            UIScreen top = stack[stack.Count - 1];
            if (!top.CloseOnBack) return false;      // 맨 위가 Back을 막음 → 아래 층도 안 건드림
            Close(top);
            return true;
        }
        return false;
    }

    // 짧은 알림 한 줄. 입력을 막지 않고 스택에도 안 들어간다 (UI_Concept C19)
    //  힌트: _toast가 null이면(Boot 연결 빠짐) 에러 로그 후 return → 아니면 _toast.Show(text, kind)
    //  창 스택과 상관없는 일이라 RefreshTop · RefreshTimeScale을 부르지 않는다
    public void ShowToast(string text, ToastKind kind = ToastKind.Info)
    {
    }

    #endregion

    #region 씬 화면 (씬 전환이 부름)

    // 씬 전환 ⑤ PrepareAsync 뒤: 이 씬의 HUD 등록 + Game 층 캔버스 받기 (hudCanvas null 허용 — HUD 없는 씬)
    public void RegisterScene(Canvas hudCanvas, IReadOnlyList<UIScreen> screens)
    {
        _canvases[UILayer.Game] = hudCanvas;

        if (screens != null)
        {
            foreach (UIScreen s in screens)
            {
                if (s == null) continue;
                if (s.Id == ScreenId.None || _sceneScreens.ContainsKey(s.Id))
                {
                    GameLog.LogError($"UIManager.RegisterScene : {s.name} — Id가 비었거나 겹침 ({s.Id})");
                    continue;
                }

                s.Layer = UILayer.Game;
                s.InputMode = InputMode.Game;
                s.Cache = CachePolicy.KeepHidden;   // 씬 소속 = 씬과 함께 사라짐 (표시용 값)
                s.CloseOnBack = false;
                _sceneScreens[s.Id] = s;

                // 씬에 켜진 채 저장된 HUD만 연다 = 에디터에서 보이는 그대로 시작.
                //  꺼 둔 HUD(보스 체력바 등)는 나중에 OpenAsync(id)로
                bool startVisible = s.gameObject.activeSelf;
                s.gameObject.SetActive(false);      // Open이 "OnOpen → 켜기" 순서를 지키도록 일단 끔
                if (startVisible) s.Open();
            }
        }

        RefreshLayerVisibility();
        RefreshTimeScale();
    }

    // 씬 전환 ② — BaseScene.Clear · ResetSceneScope보다 앞
    //  화면 인스턴스는 Boot 캔버스 밑이라 씬 언로드로 안 지워진다 → 여기서 먼저 닫아 둬야 한다
    public void ClearScene()
    {
        // 1. 창 전부 닫기 — 위 층, 각 층 맨 위부터 (열린 반대 순서로 OnClose가 돌게)
        foreach (UILayer layer in WindowLayersTopDown)
        {
            List<UIScreen> stack = _stacks[layer];
            while (stack.Count > 0)
            {
                UIScreen s = stack[stack.Count - 1];
                if (s == null) { stack.RemoveAt(stack.Count - 1); continue; }   // 누가 직접 파괴한 것
                Close(s);   // Destroy 정책이면 여기서 파괴 · 마지막이면 Popup 스코프도 닫힘
            }
        }

        // 2. 숨겨 둔 화면 장부 비우기 (인스턴스는 Scene 스코프 소속 → 곧 ResetSceneScope가 파괴)
        _hidden.Clear();

        // 3. HUD 닫기 · 해제 (HUD는 씬 오브젝트 → 씬 언로드가 파괴)
        foreach (UIScreen s in _sceneScreens.Values)
            if (s != null) s.Close();
        _sceneScreens.Clear();
        _canvases.Remove(UILayer.Game);

        // 4. Close 안에서 이미 null이 됐지만, 파괴된 창을 건너뛴 경우를 위해 한 번 더
        _top = null;
        RefreshTimeScale();
    }

    // Preload 정책 화면을 미리 만들어 숨겨 둔다. BaseScene.PrepareAsync에서 부른다
    //  KeepHidden도 미리 만들 수는 있으니 경고만 하고 막지는 않는다
    public async UniTask PreloadAsync(ScreenId id, CancellationToken token)
    {
        if (_table == null || !_table.TryGet(id, out UITable.Entry entry))
        {
            GameLog.LogError($"UIManager.PreloadAsync : 표에 없는 화면 {id}");
            return;
        }
        // Destroy 정책은 미리 만들 수 없다 — 닫힌 채로 Popup 스코프를 붙잡아 두게 됨
        if (entry.Cache == CachePolicy.Destroy)
        {
            GameLog.LogWarning($"UIManager.PreloadAsync : {id}는 Destroy 정책 — 미리 로드 안 함");
            return;
        }
        if (entry.Cache != CachePolicy.Preload)
            GameLog.LogWarning($"UIManager.PreloadAsync : {id}는 Preload 정책이 아님 (만들기는 함)");

        if (_hidden.TryGetValue(id, out UIScreen exist) && exist != null) return;
        if (_loading.Contains(id)) return;

        UIScreen screen = await CreateAsync(entry, token);
        if (screen != null) _hidden[id] = screen;
    }

    #endregion

    #region 내부

    // 정책 → 스코프 → 로드 → 생성. 결과는 숨긴 상태
    //  화면 프리팹은 Poolable 없음 = 1회성. 부모가 Boot 캔버스라 Boot 씬 소속
    async UniTask<UIScreen> CreateAsync(UITable.Entry entry, CancellationToken token)
    {
        // 정의 확인 — 문제는 로드 전에 걸러야 스코프가 헛열리지 않는다
        if (entry.Prefab == null || !entry.Prefab.RuntimeKeyIsValid())
        {
            GameLog.LogError($"UIManager.CreateAsync : {entry.Id} — 표에 프리팹이 비어 있음");
            return null;
        }
        if (!_canvases.TryGetValue(entry.Layer, out Canvas canvas) || canvas == null)
        {
            GameLog.LogError($"UIManager.CreateAsync : {entry.Layer} 층 캔버스가 없음 (Managers 인스펙터 연결 확인)");
            return null;
        }

        // 1. 정책 → 스코프
        bool isPopup = entry.Cache == CachePolicy.Destroy;
        ResourceScopeType scope = isPopup ? ResourceScopeType.Popup : ResourceScopeType.Scene;
        if (isPopup) Managers.Resource.OpenPopupScope();

        // 2. 프리팹 로드 (RuntimeKey = 에셋 GUID. Addressables는 GUID 문자열도 키로 받는다)
        GameObject prefab = null;
        _loading.Add(entry.Id);
        try
        {
            prefab = await Managers.Resource.LoadAsync<GameObject>(entry.Prefab.RuntimeKey.ToString(), scope, token);
        }
        finally
        {
            _loading.Remove(entry.Id);
            // 실패 · 취소로 빠질 때 아무 화면도 없는 Popup 스코프가 열린 채 남지 않게
            if (isPopup && prefab == null && _popupCount == 0) Managers.Resource.ClosePopupScope();
        }
        if (prefab == null) return null;   // 로드 중 스코프가 닫힘(씬 전환) 등

        // 3 · 4. 생성 — Boot 캔버스 밑 · 열기 전까지 숨김
        GameObject go = Managers.Resource.Instantiate(prefab, scope, canvas.transform);
        if (go == null) return null;
        go.SetActive(false);

        // 5. 화면 컴포넌트 확인
        //  Id가 표와 다르면 거부 — 장부(_hidden · 스택 검색)가 screen.Id로 찾으므로 어긋나면 화면을 잃어버린다
        go.TryGetComponent(out UIScreen screen);
        if (screen == null || screen.Id != entry.Id)
        {
            GameLog.LogError(screen == null
                ? $"UIManager.CreateAsync : {prefab.name}에 UIScreen이 없음"
                : $"UIManager.CreateAsync : 프리팹 Id {screen.Id} ≠ 표 Id {entry.Id}");
            Managers.Resource.Destroy(go);
            if (isPopup && _popupCount == 0) Managers.Resource.ClosePopupScope();
            return null;
        }

        // 6. 살아 있는 Popup 화면 수
        if (isPopup) _popupCount++;
        return screen;
    }

    // 닫힌 화면의 뒤처리 — KeepHidden · Preload는 숨긴 채 보관, Destroy는 파괴 + 마지막이면 Popup 스코프 닫기
    void Release(UIScreen screen)
    {
        if (screen.Cache != CachePolicy.Destroy)
        {
            _hidden[screen.Id] = screen;   // 숨긴 채 보관 → 다음 OpenAsync가 재사용
            return;
        }

        Managers.Resource.Destroy(screen.gameObject);
        _popupCount--;
        if (_popupCount <= 0)
        {
            _popupCount = 0;
            Managers.Resource.ClosePopupScope();   // 마지막 Popup 화면 → 프리팹 refCount까지 반납
        }
    }

    // 맨 위 화면이 바뀌었으면 옛 것 Deactivate, 새 것 Activate
    //  UIScreen은 UnityEngine.Object — 파괴됐을 수 있으니 ?. 대신 != null 비교
    void RefreshTop()
    {
        // 1. 위 층부터 보고, 처음 만나는 비지 않은 스택의 끝(= 그 층 맨 위)이 전체 맨 위
        UIScreen newTop = null;
        foreach (UILayer layer in WindowLayersTopDown)
        {
            List<UIScreen> stack = _stacks[layer];
            if (stack.Count > 0)
            {
                newTop = stack[stack.Count - 1];
                break;
            }
        }

        // 2. 그대로면 할 일 없음 (같은 화면에 Activate가 두 번 가지 않게)
        if (newTop == _top) return;

        // 3. 옛 맨 위 → 비활성, 새 맨 위 → 활성
        //  _top이 방금 Close된 화면이어도 괜찮다 — Close 안에서 이미 Deactivate됐고, Deactivate는 두 번 불려도 무시됨
        if (_top != null) _top.Deactivate();
        if (newTop != null) newTop.Activate();
        _top = newTop;

        // 4. 입력 전환 — 맨 위 창의 입력 설정을 게임 입력 스위치에 넘긴다 (창이 없으면 Game)
        //  힌트: Managers.Input.Apply(newTop == null ? InputMode.Game : newTop.InputMode);

        Managers.Input.Apply(newTop == null ? InputMode.Game : newTop.InputMode);
    }

    // Menu 층에 화면이 하나라도 있으면 Game · GameMenu 캔버스를 끈다 (설계 9장 A)
    //  canvas.enabled = 그리기만 끔. 오브젝트 · 상태는 그대로
    void RefreshLayerVisibility()
    {
        bool menuOpen = _stacks[UILayer.Menu].Count > 0;
        SetCanvasEnabled(UILayer.Game, !menuOpen);
        SetCanvasEnabled(UILayer.GameMenu, !menuOpen);
    }

    // Menu 층에 화면이 하나라도 있으면 게임 시간을 멈춘다 (결정 2 개정 2026-12-03)
    //  조건은 RefreshLayerVisibility와 같지만 함수를 나눈다 — "그리기"와 "시간"은 다른 일, 조건이 나중에 갈라져도 됨
    //  주의
    //   - timeScale을 만지는 곳은 지금 여기 하나. 히트스톱 · 슬로우가 생기면 시간 담당 한 곳(요청을 모아 최솟값 적용)으로 옮긴다
    //   - 멈춰도 Update는 돈다 (deltaTime만 0). 메뉴 쪽 연출은 unscaledDeltaTime · Animator Update Mode = Unscaled Time
    //   - UniTask.Delay 기본은 timeScale 영향 받음 → 메뉴 안 대기는 DelayType.UnscaledDeltaTime
    //   - 소리는 안 멈춤 (AudioListener.pause는 따로)
    //   - ClearScene에서 Menu 창이 다 닫히면 1로 돌아옴 → 씬 전환 중 멈춘 채로 남지 않음
    void RefreshTimeScale()
    {
        bool menuOpen = _stacks[UILayer.Menu].Count > 0;
        Time.timeScale = menuOpen ? 0f : 1f;
    }

    // 그 층 캔버스가 있으면 그리기 켜기/끄기
    void SetCanvasEnabled(UILayer layer, bool enabled)
    {
        if (_canvases.TryGetValue(layer, out Canvas c) && c != null) c.enabled = enabled;
    }

    // 스택에서 id인 화면 찾기 (없으면 null)
    static UIScreen FindInStack(List<UIScreen> stack, ScreenId id)
    {
        foreach (UIScreen s in stack)
            if (s != null && s.Id == id) return s;
        return null;
    }

    #endregion
}
