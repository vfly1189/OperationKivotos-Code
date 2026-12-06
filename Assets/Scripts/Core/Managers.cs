using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 게임의 유일한 진입점. Boot 씬의 @Managers 오브젝트에 붙어 있다.
//  - 자동 생성 없음: 부팅을 안 거치고 접근하면 null로 바로 터진다 → 순서 위반이 숨지 않는다.
//  - DontDestroyOnLoad 없음: Boot 씬은 게임 내내 안 내리므로 필요 없다.
public class Managers : MonoBehaviour
{
    static Managers _instance;

    [SerializeField] TransitionCover _cover;   // Boot 씬의 로딩 커버

    // Boot 씬의 UI 층 캔버스 (정렬 100 · 200 · 300). Game 층(0)은 콘텐츠 씬마다 따로
    [SerializeField] Canvas _gameMenuCanvas;
    [SerializeField] Canvas _menuCanvas;
    [SerializeField] Canvas _modalCanvas;
    [SerializeField] ToastStack _toast;          // Canvas_Toast(400) 밑 토스트 3줄 — 창 스택 밖

    readonly ResourceManager _resource = new ResourceManager();
    readonly UIManager _ui = new UIManager();
    readonly SoundManager _sound = new SoundManager();
    readonly SaveStore _save = new SaveStore();
    readonly SettingsManager _settings = new SettingsManager();
    readonly InputManager _input = new InputManager();
    SceneTransition _transition;

    public static ResourceManager Resource => _instance._resource;
    public static UIManager UI => _instance._ui;
    public static SoundManager Sound => _instance._sound;
    public static SaveStore Save => _instance._save;
    public static SettingsManager Settings => _instance._settings;
    public static InputManager Input => _instance._input;
    public static SceneTransition Transition => _instance._transition;

    // 동기 준비: 인스턴스 등록 + 로드가 필요 없는 매니저 초기화
    void Awake()
    {
        // Boot 씬이 두 번 열리면 두 번째는 꺼 버린다
        if (_instance)
        {
            enabled = false;
            GameLog.LogError("Boot 씬 두 번 열기 시도");
            return;
        }

        _instance = this;
        _transition = new SceneTransition(_cover);

        _ui.Init(_gameMenuCanvas, _menuCanvas, _modalCanvas, _toast);
        _sound.Init(transform);   // @Managers 밑에 @Sound/{Bgm, Voice, Sfx}
        _save.Init();             // 저장 폴더 경로 (메인 스레드에서만 읽힘)
        _settings.Init();         // 화면 설정 읽고 바로 적용 (첫 씬이 뜨기 전에 해상도 · 프레임이 맞춰지게)
        _input.Init();            // 게임 입력 (_ui.Init보다 앞이든 뒤든 상관없음 — 창이 열리기 전)
    }

    // Start는 async로 기다릴 수 없어서 던져 놓고 시작한다. 파괴되면 토큰으로 자동 취소
    void Start()
    {
        BootAsync(destroyCancellationToken).Forget();
    }

    // 부팅 순서 — 각 단계는 앞 단계가 끝나야 시작한다 (await = 순서 보장)
    async UniTaskVoid BootAsync(CancellationToken token)
    {
        _resource.Init(gameObject.scene);    // ① 스코프 준비. 풀 루트는 Boot 씬에
        await _transition.InitAsync(token);  // ② SceneTable 로드
        await _ui.InitAsync(token);          // ③ UITable 로드 — 첫 씬 Prepare에서 화면을 미리 로드할 수 있게 전환보다 먼저
        SceneId first = _transition.ResolveBootTarget();
        await _transition.ChangeSceneAsync(first, token);   // ④ 첫 씬으로
    }

    void OnDestroy()
    {
        // 재생 종료 시 static 참조 정리 (도메인 리로드를 끈 설정에서 다음 재생에 옛 값이 남지 않게)
        if (_instance != this) return;
        _input.Dispose();         // 입력 에셋 인스턴스 정리 (InputManager.Dispose 참고)
        _instance = null;
    }
}
