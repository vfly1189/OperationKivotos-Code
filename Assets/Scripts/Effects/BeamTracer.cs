using UnityEngine;

// 레일건 빔 (12-11, 아리스). 판정은 이미 레이로 끝났고(히트스캔), 이건 눈에 보이는 빔만
//  쏘는 순간 총구 → 맞은 곳까지 한 번에 그어지고, 잠깐 더 굵어졌다가(오버슈트) 가늘어지며 사라진다
//  층 (빌더 RailgunFxBuilder가 만들고 연결)
//   _glow   넓은 번짐       — 가장 오래 남음
//   _flow   흐르는 에너지   — 줄기 텍스처를 총구 → 목표 방향으로 흘림 (셰이더 _BaseScroll)
//   _core   하얀 심         — 가장 먼저 꺼짐
//   _bolts  빔을 감는 번개 2줄 — 나선 + 흔들림, 짧은 간격으로 모양을 다시 뽑아 지직거림
//   _sparkles 빔을 따라 남는 반짝이 · _rings 빔 둘레로 퍼지는 고리 (쏠 때 한 번에 Emit)
//  색: 고유 무기의 FxColor(Launch로 받음)에서 "색 방향"만 쓰고(가장 큰 값으로 나눔), 밝기는 재질 _Intensity가 낸다
//   — 선 · 파티클 정점 색은 0~1로 잘려 들어가서 HDR 값을 직접 못 넘긴다
//  다 끝나면(시간 + 입자 모두 사라짐) 풀로 돌아간다
//  쉽게 말하면: 불을 켜는 순간 번쩍 굵어졌다가, 심 → 에너지 → 번짐 순으로 꺼지는 빛기둥
public sealed class BeamTracer : MonoBehaviour, IPoolable, ITracer
{
    const int MaxBoltPoints = 160;

    [Header("층 (빌더가 연결)")]
    [SerializeField] LineRenderer _glow;
    [SerializeField] LineRenderer _flow;
    [SerializeField] LineRenderer _core;
    [SerializeField] LineRenderer[] _bolts;
    [SerializeField] ParticleSystem _sparkles;
    [SerializeField] ParticleSystem _rings;

    [Header("시간 (초)")]
    [SerializeField] float _duration = 0.55f;      // 빔이 다 꺼질 때까지
    [SerializeField] float _attack = 0.03f;        // 켜지는 데 걸리는 시간
    [SerializeField] float _settle = 0.07f;        // 오버슈트에서 기본 굵기로 돌아오는 시간
    [SerializeField] float _overshoot = 1.45f;     // 켜질 때 잠깐 더 굵게
    [SerializeField] float _boltTime = 0.3f;       // 번개가 보이는 시간
    [SerializeField] float _boltInterval = 0.03f;  // 번개 모양을 다시 뽑는 간격

    [Header("굵기 (× 무기 TracerWidth)")]
    [SerializeField] float _glowWidth = 5f;
    [SerializeField] float _flowWidth = 1.8f;
    [SerializeField] float _coreWidth = 0.6f;
    [SerializeField] float _boltWidth = 0.18f;
    [SerializeField] float _boltRadius = 1.4f;     // 번개가 빔 중심에서 떨어진 거리
    [SerializeField] float _boltPitch = 2.2f;      // 나선 한 바퀴 길이 (m)

    [Header("입자")]
    [SerializeField] float _sparklesPerMeter = 3f;
    [SerializeField] float _ringSpacing = 2.4f;    // 고리 사이 거리 (m)
    [SerializeField] int _maxRings = 10;

    readonly Vector3[] _points = new Vector3[MaxBoltPoints];
    float[] _boltPhase;

    Vector3 _from;
    Vector3 _direction;
    Vector3 _right;
    Vector3 _up;
    float _length;
    float _width;
    Color _hue;          // 색 방향 (0~1)
    float _time;
    float _nextBolt;
    bool _active;        // Launch한 뒤 ~ 반납 전까지만 true

    void Awake()
    {
        _boltPhase = new float[_bolts.Length];
        foreach (LineRenderer line in Lines()) line.useWorldSpace = true;
    }

    public void OnSpawn()
    {
        _active = false;
        foreach (LineRenderer line in Lines()) line.widthMultiplier = 0f;
        foreach (LineRenderer bolt in _bolts) bolt.positionCount = 0;
        _sparkles.Clear(true);
        _rings.Clear(true);
    }

    public void OnDespawn() => _active = false;

    public void Launch(Vector3 from, Vector3 to, float speed, float length, float width, Color color)
    {
        Vector3 delta = to - from;
        _length = delta.magnitude;
        _from = from;
        _direction = _length > 0.0001f ? delta / _length : Vector3.forward;
        // 빔에 수직인 두 축 (번개 나선 · 반짝이 흩뿌리기)
        _right = Vector3.Cross(_direction, Mathf.Abs(_direction.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
        _up = Vector3.Cross(_right, _direction);
        _width = Mathf.Max(0.01f, width);
        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        _hue = max > 0.0001f ? new Color(color.r / max, color.g / max, color.b / max, 1f) : Color.white;

        _glow.SetPosition(0, from); _glow.SetPosition(1, to);
        _flow.SetPosition(0, from); _flow.SetPosition(1, to);
        _core.SetPosition(0, from); _core.SetPosition(1, to);
        for (int i = 0; i < _boltPhase.Length; i++) _boltPhase[i] = Random.value * Mathf.PI * 2f + i * Mathf.PI;

        _time = 0f;
        _nextBolt = 0f;
        _active = true;
        EmitSparkles();
        EmitRings();
        Animate();
    }

    void Update()
    {
        if (!_active) return;
        _time += Time.deltaTime;

        if (_time >= _duration)
        {
            foreach (LineRenderer line in Lines()) line.widthMultiplier = 0f;
            if (_sparkles.IsAlive(true) || _rings.IsAlive(true)) return;   // 입자가 다 사라질 때까지 기다림
            _active = false;   // 같은 프레임에 두 번 반납하지 않게 먼저 내린다
            Managers.Resource.Destroy(gameObject);
            return;
        }
        Animate();
    }

    // 굵기 · 색 · 번개 — 매 프레임
    void Animate()
    {
        float k = Mathf.Clamp01((_time - _attack) / Mathf.Max(0.001f, _duration - _attack));   // 꺼지는 진행도 0 → 1
        float swell = _time < _attack
            ? _overshoot * EaseOut(_time / _attack)
            : Mathf.Lerp(_overshoot, 1f, EaseOut(Mathf.Clamp01((_time - _attack) / _settle)));
        float flicker = 1f + 0.12f * Mathf.Sin(_time * 157f) * (1f - k);   // 켜진 직후 빠르게 떨림

        // 층마다 꺼지는 속도가 다르다: 심 → 에너지 → 번짐
        SetLayer(_glow, _glowWidth * swell * Mathf.Pow(1f - k, 1.3f), 1f - k * k, 0f);
        SetLayer(_flow, _flowWidth * swell * Mathf.Pow(1f - k, 1.8f) * flicker, 1f - k, 0.25f);
        SetLayer(_core, _coreWidth * swell * Mathf.Pow(1f - k, 3f) * flicker, 1f, 0.85f);   // 심은 거의 흰색

        UpdateBolts();
    }

    // whiten = 무기 색에서 흰색 쪽으로 얼마나 (0 = 무기 색 그대로, 1 = 흰색)
    void SetLayer(LineRenderer line, float widthScale, float alpha, float whiten)
    {
        line.widthMultiplier = _width * Mathf.Max(0f, widthScale);
        Color c = Color.Lerp(_hue, Color.white, whiten);
        c.a = Mathf.Clamp01(alpha);
        line.startColor = c;
        line.endColor = c;
    }

    // 번개: 빔을 감는 나선 + 흔들림. _boltInterval마다 모양을 새로 뽑아 지직거리게
    void UpdateBolts()
    {
        if (_time >= _boltTime)
        {
            foreach (LineRenderer bolt in _bolts) bolt.positionCount = 0;
            return;
        }
        float fade = 1f - _time / _boltTime;
        bool regenerate = _time >= _nextBolt;
        if (regenerate) _nextBolt = _time + _boltInterval;

        for (int b = 0; b < _bolts.Length; b++)
        {
            LineRenderer bolt = _bolts[b];
            bolt.widthMultiplier = _width * _boltWidth * (0.6f + 0.4f * fade);
            Color c = Color.Lerp(_hue, Color.white, 0.45f);
            c.a = fade;
            bolt.startColor = c;
            bolt.endColor = c;
            if (!regenerate) continue;

            _boltPhase[b] += Random.Range(0.6f, 1.4f);   // 감는 위치가 돌아가며 바뀜
            int count = Mathf.Clamp(Mathf.CeilToInt(_length * 6f), 12, MaxBoltPoints);
            float turns = _length / Mathf.Max(0.1f, _boltPitch);
            for (int i = 0; i < count; i++)
            {
                float s = i / (float)(count - 1);
                float angle = _boltPhase[b] + s * turns * Mathf.PI * 2f + Random.Range(-0.5f, 0.5f);
                float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * s)), 0.35f);   // 양 끝은 빔 중심으로 모임 (Sin(π)가 아주 작은 음수 → Pow가 NaN이라 0으로 막음)
                float radius = _width * _boltRadius * Random.Range(0.55f, 1.25f) * taper;
                Vector3 offset = (_right * Mathf.Cos(angle) + _up * Mathf.Sin(angle)) * radius;
                _points[i] = _from + _direction * (_length * s) + offset;
            }
            bolt.positionCount = count;
            bolt.SetPositions(_points);
        }
    }

    // 빔을 따라 남는 반짝이 — 빔에서 바깥으로 천천히 흩어짐
    void EmitSparkles()
    {
        int count = Mathf.Clamp(Mathf.RoundToInt(_length * _sparklesPerMeter), 6, 300);
        _sparkles.Play(true);
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 outward = _right * Mathf.Cos(a) + _up * Mathf.Sin(a);
            p.position = _from + _direction * (_length * Random.value) + outward * (_width * Random.Range(0.2f, 1.6f));
            p.velocity = outward * Random.Range(0.3f, 1.8f) + _direction * Random.Range(-0.2f, 0.8f);
            p.startLifetime = Random.Range(0.35f, 0.95f);
            p.startSize = _width * Random.Range(0.25f, 0.7f);
            p.startColor = Color.Lerp(_hue, Color.white, Random.Range(0.3f, 0.9f));
            _sparkles.Emit(p, 1);
        }
    }

    // 빔 둘레 고리 — 빔 방향을 바라보는 판(렌더러 정렬 Local). 총구 쪽이 크고 목표 쪽으로 갈수록 작다
    void EmitRings()
    {
        int count = Mathf.Min(_maxRings, Mathf.FloorToInt(_length / _ringSpacing));
        if (count <= 0) return;
        _rings.transform.rotation = Quaternion.LookRotation(_direction);
        _rings.Play(true);
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float d = _ringSpacing * (i + 0.6f);
            float near = 1f - i / (float)Mathf.Max(1, _maxRings);   // 총구 쪽 1 → 멀수록 작아짐
            p.position = _from + _direction * d;
            p.startSize = _width * Random.Range(5.5f, 7f) * (0.45f + 0.55f * near);
            p.startLifetime = Random.Range(0.28f, 0.42f) * (0.7f + 0.3f * near);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = Color.Lerp(_hue, Color.white, 0.25f);
            _rings.Emit(p, 1);
        }
    }

    static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    System.Collections.Generic.IEnumerable<LineRenderer> Lines()
    {
        yield return _glow;
        yield return _flow;
        yield return _core;
        foreach (LineRenderer bolt in _bolts) yield return bolt;
    }
}
