using UnityEngine;

// 날아가는 탄 (12-10, 12-11 층 추가). 판정은 쏘는 순간 레이로 끝났고(히트스캔, docs/09_Combat 2절), 이건 눈에 보이는 궤적만
//  - 총구 → 맞은 곳(또는 사거리 끝)까지 TracerSpeed로 머리가 날아가고, 꼬리(TracerLength)가 따라온다
//  - 층 (빌더 GunFxBuilder가 만들고 연결, 루트 선은 꼭 있음 · 나머지는 없어도 됨)
//     루트 선  = 색 번짐. 텍스처가 꼬리 → 머리로 밝아져서 머리가 빛남
//     _core    = 하얀 심 (번짐보다 가늘게, 거의 흰색)
//     _trail   = 지나간 자리에 남는 흔적 (저격). 총구 → 머리까지 늘어나다가, 탄이 닿으면 넓어지며 사라진다
//  - 색: Launch로 받은 색에서 "색 방향"만 쓰고(가장 큰 값으로 나눔), 밝기는 재질 _Intensity가 낸다
//    (선 정점 색은 0~1로 잘려 들어가서 HDR 값을 직접 못 넘긴다). 흔적은 캐릭터 색을 안 쓴다 — 공기 · 연기 색
//  - 다 끝나면(꼬리 도착 + 흔적 사라짐) 풀로 돌아간다 (Resource.Destroy)
//  쉽게 말하면: 총구에서 목표까지 쭉 미끄러지는 빛 막대. 저격은 그 뒤에 잠깐 공기 자국이 남는다
[RequireComponent(typeof(LineRenderer))]
public sealed class BulletTracer : MonoBehaviour, IPoolable, ITracer
{
    [Header("층 (빌더가 연결, 비어도 됨)")]
    [SerializeField] LineRenderer _core;
    [SerializeField] LineRenderer _trail;

    [Header("굵기 (× 무기 TracerWidth)")]
    [SerializeField] float _glowWidth = 1f;
    [SerializeField] float _coreWidth = 0.35f;
    [SerializeField] float _coreWhiten = 0.85f;      // 심을 흰색 쪽으로 얼마나
    [SerializeField] float _trailWidth = 2f;
    [SerializeField] float _trailSpread = 2.5f;      // 사라지는 동안 몇 배까지 넓어지나

    [Header("흔적")]
    [SerializeField] float _trailTime = 0.8f;        // 탄이 닿은 뒤 흔적이 사라지는 시간 (초)
    [SerializeField] Color _trailColor = new Color(0.82f, 0.86f, 0.92f, 0.35f);

    LineRenderer _line;
    Vector3 _from;
    Vector3 _direction;
    float _distance;   // 총구 → 끝 (m)
    float _travel;     // 머리가 날아간 거리 (m)
    float _speed;
    float _length;
    float _width;
    float _fade;       // 탄이 닿은 뒤 흐른 시간 (흔적용)
    bool _flying;      // 풀에서 꺼내 Launch한 동안만 true — 이때만 반납을 시도한다

    void Awake()
    {
        _line = GetComponent<LineRenderer>();
        foreach (LineRenderer line in new[] { _line, _core, _trail })
        {
            if (line == null) continue;
            line.positionCount = 2;
            line.useWorldSpace = true;
        }
    }

    // 꺼낸 직후 CharacterWeapon이 부른다. 꺼진 동안 선이 안 보이게 두 점을 시작점에 모아 둔다
    public void Launch(Vector3 from, Vector3 to, float speed, float length, float width, Color color)
    {
        _from = from;
        Vector3 delta = to - from;
        _distance = delta.magnitude;
        _direction = _distance > 0.0001f ? delta / _distance : Vector3.forward;
        _travel = 0f;
        _fade = 0f;
        _speed = Mathf.Max(1f, speed);
        _length = Mathf.Max(0.01f, length);
        _width = width;

        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        Color hue = max > 0.0001f ? new Color(color.r / max, color.g / max, color.b / max, 1f) : Color.white;
        SetLine(_line, width * _glowWidth, hue);
        SetLine(_core, width * _coreWidth, Color.Lerp(hue, Color.white, _coreWhiten));
        SetLine(_trail, width * _trailWidth, _trailColor);
        _flying = true;
    }

    void SetLine(LineRenderer line, float width, Color color)
    {
        if (line == null) return;
        line.widthMultiplier = width;
        line.startColor = color;
        line.endColor = color;
        line.SetPosition(0, _from);
        line.SetPosition(1, _from);
    }

    public void OnSpawn() => _flying = false;
    public void OnDespawn() => _flying = false;

    void Update()
    {
        if (!_flying) return;

        _travel += _speed * Time.deltaTime;
        float head = Mathf.Min(_travel, _distance);
        float tail = Mathf.Max(0f, _travel - _length);
        bool arrived = tail >= _distance;

        if (arrived)
        {
            _line.widthMultiplier = 0f;
            if (_core != null) _core.widthMultiplier = 0f;
            _fade += Time.deltaTime;
            if (_trail == null || _fade >= _trailTime)
            {
                _flying = false;   // 같은 프레임에 두 번 반납하지 않게 먼저 내린다
                Managers.Resource.Destroy(gameObject);
                return;
            }
        }
        else
        {
            Vector3 tailPoint = _from + _direction * Mathf.Min(tail, head);   // 0 = 꼬리 (재질 텍스처 방향)
            Vector3 headPoint = _from + _direction * head;
            _line.SetPosition(0, tailPoint);
            _line.SetPosition(1, headPoint);
            if (_core != null)
            {
                _core.SetPosition(0, tailPoint);
                _core.SetPosition(1, headPoint);
            }
        }

        if (_trail != null)
        {
            // 늘어나는 동안 = 머리를 따라감 · 닿은 뒤 = 넓어지며 옅어짐
            float k = Mathf.Clamp01(_fade / _trailTime);
            _trail.SetPosition(1, _from + _direction * head);
            _trail.widthMultiplier = _width * _trailWidth * Mathf.Lerp(1f, _trailSpread, 1f - (1f - k) * (1f - k));
            Color c = _trailColor;
            c.a *= (1f - k) * (1f - k);
            _trail.startColor = c;
            _trail.endColor = c;
        }
    }
}
