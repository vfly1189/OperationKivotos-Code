using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 타이틀 배경 슬라이드쇼 — 한 장씩 _displayDuration초 보여 주고 다음 장으로. 보이는 장은 천천히 흔든다(팬)
public class TitleSlideShow : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField] float _displayDuration = 5.0f;   // 각 이미지 표시 시간

    [Header("Pan Settings")]
    [SerializeField] float _panSpeed = 20f;                          // 이동 속도
    [SerializeField] Vector2 _panDirection = new Vector2(1f, 0.5f);  // 이동 방향
    [SerializeField] float _panRange = 50f;                          // 이동 거리

    [SerializeField] CanvasGroup[] _layers;   // BackGroundLayer0 ~ N

    RectTransform[] _rects;
    Vector2[] _initialPositions;
    int _current;

    public int Count => _layers.Length;
    public int Current => _current;
    public event Action<int> SlideChanged;   // 다음 장으로 넘어감 (순번 표시용)

    // 장마다 원래 위치 기억 → 첫 장만 보이게 → 슬라이드 루프 시작
    void Start()
    {
        int count = _layers.Length;
        _rects = new RectTransform[count];
        _initialPositions = new Vector2[count];

        for (int i = 0; i < count; i++)
        {
            _rects[i] = (RectTransform)_layers[i].transform;
            _initialPositions[i] = _rects[i].anchoredPosition;
            _layers[i].alpha = 0f;   // 전부 투명하게
        }

        // 첫 번째만 켬
        if (count > 0) _layers[0].alpha = 1f;

        SlideshowAsync(destroyCancellationToken).Forget();
    }

    void Update()
    {
        ApplyPan(_current);   // 지금 보이는 장만 흔들기
    }

    // 기다렸다가 다음 장으로 — 파괴될 때까지 반복
    async UniTaskVoid SlideshowAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // 취소(씬 언로드로 파괴) 시 예외 없이 빠져나오도록 Suppress
            bool canceled = await UniTask.Delay(TimeSpan.FromSeconds(_displayDuration), cancellationToken: token)
                                         .SuppressCancellationThrow();
            if (canceled) return;

            _layers[_current].alpha = 0f;                       // 이전 장 숨김
            _current = (_current + 1) % _layers.Length;         // 다음 장
            _rects[_current].anchoredPosition = _initialPositions[_current];
            _layers[_current].alpha = 1f;
            SlideChanged?.Invoke(_current);
        }
    }

    // 원래 위치 + 시간에 따른 Sin/Cos 오프셋
    void ApplyPan(int index)
    {
        if (_rects == null || index < 0 || index >= _rects.Length) return;

        float time = Time.time * _panSpeed * 0.01f;

        // Sin/Cos로 부드러운 움직임
        Vector2 offset = new Vector2(
            Mathf.Sin(time) * _panRange * _panDirection.x,
            Mathf.Cos(time * 0.7f) * _panRange * _panDirection.y);

        _rects[index].anchoredPosition = _initialPositions[index] + offset;
    }
}
