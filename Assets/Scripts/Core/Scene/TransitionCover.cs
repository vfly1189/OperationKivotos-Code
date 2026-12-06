using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전환 커버. Boot 씬에 직접 배치한다 (Boot = 안 내리는 씬 → 커버 수명 = 게임 전체).
//  Boot 씬에서 처음부터 켜진 상태로 저장해 두면 부팅 첫 프레임부터 가려진다.
public class TransitionCover : MonoBehaviour
{
    [SerializeField] List<Sprite> _transitionImages;   // 가운데 그림 후보. 켤 때마다 하나를 랜덤으로
    [SerializeField] Image _centerImage;

    // 진행률 바 — Image Type: Filled, Fill Method: Horizontal → fillAmount 0~1로 길이가 바뀐다
    [SerializeField] Image _progressFill;
    [SerializeField] float _fillSpeed = 1.5f;   // 초당 차오르는 양 (1.5 = 0→100%에 약 0.7초)

    float _target;   // 실제 진행률 (SceneTransition이 SetProgress로 넣음)
    float _shown;    // 화면에 보이는 값 (Update에서 _target을 부드럽게 따라감)

    // 글자
    [SerializeField] TMP_Text _percentText;      // "37%"
    [SerializeField] TMP_Text _loadingText;      // "Loading" + 점 0~3개
    [SerializeField] float _dotInterval = 0.4f;  // 점 하나 늘어나는 간격(초)

    // 숫자가 바뀐 프레임에만 글자를 고친다 (매 프레임 새 문자열을 만들면 GC 쓰레기가 쌓임)
    int _shownPercent = -1;
    int _shownDots = -1;
    float _dotTimer;

    static readonly string[] LoadingTexts = { "Loading", "Loading .", "Loading . .", "Loading . . ." };

    // 진행률 알리기. 0~1
    public void SetProgress(float value)
    {
        // Max = 바가 뒤로 가지 않게 (로드 진행률은 가끔 줄었다 늘었다 함)
        _target = Mathf.Max(_target, Mathf.Clamp01(value));
    }

    // 꺼져 있으면 Update가 안 돌므로 커버가 떠 있을 때만 움직인다
    void Update()
    {
        // unscaled = 나중에 timeScale을 0으로 해도 바는 움직이게
        // MoveTowards = 일정 속도로 따라감 (Lerp는 끝에서 느려져 100% 직전에 오래 멈춘 것처럼 보임)
        _shown = Mathf.MoveTowards(_shown, _target, _fillSpeed * Time.unscaledDeltaTime);
        _progressFill.fillAmount = _shown;

        int percent = Mathf.FloorToInt(_shown * 100f);
        if (percent != _shownPercent)
        {
            _shownPercent = percent;
            _percentText.SetText("{0}%", percent);   // TMP SetText(포맷, 숫자) = 문자열을 새로 안 만듦
        }

        _dotTimer += Time.unscaledDeltaTime;
        int dots = (int)(_dotTimer / _dotInterval) % LoadingTexts.Length;
        if (dots != _shownDots)
        {
            _shownDots = dots;
            _loadingText.text = LoadingTexts[dots];
        }
    }

    // ⑥ 커버 끄기 — 바가 100%까지 차는 걸 보여 주고 끈다
    public async UniTask HideAsync(CancellationToken token)
    {
        SetProgress(1f);
        await UniTask.WaitUntil(() => _shown >= 1f, cancellationToken: token);
        Hide();
    }

    // ① 커버 켜기
    public void Show()
    {
        // 이전 전환의 100%가 남지 않게 0부터
        _target = 0f;
        _shown = 0f;
        _progressFill.fillAmount = 0f;
        _shownPercent = -1;   // -1 = 다음 Update에서 무조건 한 번 고침 → "0%" · "Loading"부터
        _shownDots = -1;
        _dotTimer = 0f;

        SetImage();
        gameObject.SetActive(true);
    }

    // 바로 끄기 (HideAsync의 마지막 단계)
    public void Hide()
    {
        _centerImage.sprite = null;
        gameObject.SetActive(false);
    }

    // 가운데 그림 랜덤 교체
    public void SetImage()
    {
        int rand = UnityEngine.Random.Range(0, _transitionImages.Count);
        _centerImage.sprite = _transitionImages[rand];
    }
}
