using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// "TAP TO START" 깜빡임 — CanvasGroup 알파를 min ↔ max로 계속 오간다.
//  오브젝트가 파괴되면 destroyCancellationToken으로 루프가 멈춘다
[RequireComponent(typeof(CanvasGroup))]
public class TapToStartBlink : MonoBehaviour
{
    [Header("Fade Settings")]
    [SerializeField] float _fadeSpeed = 0.5f;
    [SerializeField] float _minAlpha = 0.5f;
    [SerializeField] float _maxAlpha = 1.0f;

    CanvasGroup _canvasGroup;

    void Start()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        _canvasGroup.alpha = _maxAlpha;

        BlinkAsync(destroyCancellationToken).Forget();
    }

    // 내려갔다 올라갔다를 파괴될 때까지 반복
    async UniTaskVoid BlinkAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await FadeToAsync(_minAlpha, token);   // max → min
            if (token.IsCancellationRequested) return;
            await FadeToAsync(_maxAlpha, token);   // min → max
        }
    }

    // 지금 알파 → targetAlpha. 거리에 비례한 시간 동안 SmoothStep으로
    async UniTask FadeToAsync(float targetAlpha, CancellationToken token)
    {
        float startAlpha = _canvasGroup.alpha;
        float elapsed = 0f;
        float duration = Mathf.Abs(targetAlpha - startAlpha) / _fadeSpeed;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);

            // 1프레임 대기하면서 파괴 · 취소 확인
            bool canceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();
            if (canceled) return;
        }

        _canvasGroup.alpha = targetAlpha;
    }
}
