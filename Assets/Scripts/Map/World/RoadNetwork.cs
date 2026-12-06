using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

// 지역 하나의 길 네트워크 (docs/08_Field/World_Import.md 2절)
//  SplineContainer 하나에 "구간"마다 Spline 하나. 구간은 두 노드(교차로) 사이 길이고, 같은 노드의 끝 점들은 서로 연결(knot link)돼
//  교차로 점 하나를 끌면 붙은 길이 같이 움직인다. 이 컴포넌트는 그 곡선 위에
//    · 구간 = 단면(차도 · 연석 · 인도)을 따라 늘인 메시 — 교차로 쪽 끝은 판 자리만큼 잘라 냄
//    · 노드 = 차도 판 + 길 사이 모서리마다 곡선 인도
//  를 만든다. 메시는 저장하지 않고 켜질 때 · 곡선이 바뀔 때 만든다.
//  쉽게 말하면: 실(Spline)과 매듭(노드)만 저장해 두고, 아스팔트 · 보도블록은 그때그때 그 위에 다시 깐다.
[ExecuteAlways]
[RequireComponent(typeof(SplineContainer))]
public class RoadNetwork : MonoBehaviour
{
    // 길 종류별 단면 (유닛). 차도 폭 = 가운데 아스팔트, 인도 폭 = 한쪽 인도
    [Serializable]
    public class Profile
    {
        public string Kind;
        public float Carriage;
        public float Sidewalk;
        public Material Surface;   // 차도 재질 (큰길 · 거리 = 아스팔트, 골목 = 포장)
        // 차도 UV를 월드 좌표(x, z × 0.5)로 — 교차로 판 · 인도와 같은 좌표라 벽돌 · 돌 무늬가 끊기지 않는다.
        //  끄면(기본) u = 가로 0~1 · v = 거리 / 폭 → 길을 따라 늘어나는 차선 무늬용
        public bool WorldUv;
    }

    // 구간 하나 = Spline 하나 (같은 번호). 노드 번호 -1 = 막다른 끝
    [Serializable]
    public struct Edge
    {
        public int Profile;
        public int NodeA;   // Spline 첫 점이 붙은 노드
        public int NodeB;   // Spline 끝 점이 붙은 노드
    }

    const int SubSurface = 0;   // 차도
    const int SubSidewalk = 1;  // 인도 윗면
    const int SubCurb = 2;      // 연석 · 인도 옆면

    [SerializeField] List<Profile> _profiles = new List<Profile>();
    [SerializeField] List<Edge> _edges = new List<Edge>();
    [SerializeField] int _nodeCount;
    [SerializeField] MeshFilter[] _edgeFilters = Array.Empty<MeshFilter>();
    [SerializeField] MeshFilter[] _nodeFilters = Array.Empty<MeshFilter>();
    [SerializeField] float _roadY = 0.02f;       // 차도 높이 (바닥과 겹쳐 깜빡이지 않게 살짝 위)
    [SerializeField] float _curbHeight = 0.1f;   // 연석 = 15cm
    // 평평한 연석 띠 (12-06 유저): 0 = 솟은 인도 + 연석 옆면(기존) · 0보다 크면 인도를 차도와 거의 같은 높이로 깔고
    //  인도 안쪽 가장자리 이 폭(유닛)을 연석 재질로 칠한다. 세로 면이 없어 곡선 모서리에서 어두운 선 · 꺾임이 안 생긴다
    [SerializeField] float _curbBand;
    const float FlatLift = 0.01f;                 // 평평 모드 인도 높이 = 차도 + 1.5cm (교차로 판과 겹치는 곳에서 인도가 위로)
    [SerializeField] float _cornerRadius = 1.5f; // 교차로 모서리 곡선이 시작되기 전 여유
    [SerializeField] float _step = 1.5f;         // 단면 간격
    // 둥근 광장 판으로 깔 노드 (12-06): 길 그래프 정리 뒤에도 갈래가 5개 이상 모이는 곳. 부채꼴 판은 모서리 곡선끼리 부딪혀
    //  접히므로 원 하나를 깔고 길은 원 둘레에서 끝낸다. 어느 노드인지는 데이터(길 그래프)가 정하고 여기선 그리기만
    [SerializeField] List<int> _plazaNodes = new List<int>();

    SplineContainer _container;
    List<Arm>[] _arms;          // 노드마다 붙은 길 끝 목록
    float[] _trimA;             // 구간마다 첫 점 쪽에서 잘라 낼 길이 (교차로 판 자리)
    float[] _trimB;             // 끝 점 쪽
    readonly HashSet<int> _dirtyEdges = new HashSet<int>();
    bool _scheduled;
    int _hullNodes;             // 테두리가 꼬여 볼록 껍질로 대신 깐 노드 수 (전체 재생성 기준, 확인용)
    int _skippedCorners;        // 인도가 겹쳐 접혀서 건너뛴 인도 모서리 수 (확인용)
    float[] _plazaRadius;       // 광장 노드의 원 반지름 (ComputeNode가 정하고 BuildNode가 씀)

    struct Arm
    {
        public int Edge;
        public bool AtEnd;      // true = Spline 끝 점이 이 노드에 붙음
    }

    // 노드 계산 중간값 — 길 끝 하나가 노드에서 어느 방향으로 얼마나 넓게 나가는지
    struct ArmShape
    {
        public int Edge;
        public bool AtEnd;
        public Vector3 Dir;     // 노드에서 길 쪽으로 (수평 단위 벡터)
        public float Half;      // 차도 절반
        public float Outer;     // 차도 절반 + 인도
        public float Angle;
        public float Trim;
        public Vector3 Cut;     // 길이 실제로 잘린 자리 (곡선을 따라 Trim만큼 간 점) — 구간 메시 끝과 정확히 같은 단면
        public Vector3 CutDir;  // 그 자리의 길 방향 (노드에서 멀어지는 쪽)
    }

    // Setup 전에 부른다 (Setup이 메시를 만든다)
    public void SetFlatCurb(float bandWidth) => _curbBand = Mathf.Max(0f, bandWidth);

    bool FlatCurb => _curbBand > 0f;
    float SidewalkTop => _roadY + (FlatCurb ? FlatLift : _curbHeight);

    public int EdgeCount => _edges.Count;
    public int NodeCount => _nodeCount;
    public int HullNodes => _hullNodes;
    public int SkippedCorners => _skippedCorners;
    public int PlazaCount => _plazaNodes.Count;

    // 가져오기 도구가 처음 깔 때 부른다
    public void Setup(List<Profile> profiles, List<Edge> edges, int nodeCount, MeshFilter[] edgeFilters, MeshFilter[] nodeFilters,
                      IList<int> plazaNodes = null)
    {
        _plazaNodes = plazaNodes != null ? new List<int>(plazaNodes) : new List<int>();
        _profiles = profiles;
        _edges = edges;
        _nodeCount = nodeCount;
        _edgeFilters = edgeFilters;
        _nodeFilters = nodeFilters;
        RebuildAll();
    }

    void OnEnable()
    {
        _container = GetComponent<SplineContainer>();
        Spline.Changed += OnSplineChanged;
        RebuildAll();
    }

    void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
    }

    // 메시는 GameObject가 아니라 이 컴포넌트가 만든 메모리 덩어리 → 컴포넌트가 사라질 때 같이 지운다
    void OnDestroy()
    {
        foreach(MeshFilter filter in _edgeFilters)
        {
            DestroyMesh(filter);
        }

        foreach(MeshFilter filter in _nodeFilters)
        {
            DestroyMesh(filter);
        }
    }

    static void DestroyMesh(MeshFilter filter)
    {
        if(filter == null || filter.sharedMesh == null)
        {
            return;
        }

        if(Application.isPlaying)
        {
            Destroy(filter.sharedMesh);
        }
        else
        {
            DestroyImmediate(filter.sharedMesh);
        }
    }

    // ───────────────────────── 바뀐 곳만 다시 만들기 ─────────────────────────
    void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if(_container == null)
        {
            return;
        }

        int index = IndexOfSpline(spline);
        if(index < 0)
        {
            return;
        }

        _dirtyEdges.Add(index);

        // 교차로 점 하나를 끌면 연결된 길마다 이벤트가 온다 → 모아서 한 번에
        if(_scheduled)
        {
            return;
        }

        _scheduled = true;
#if UNITY_EDITOR
        if(Application.isPlaying == false)
        {
            UnityEditor.EditorApplication.delayCall += ProcessDirty;
            return;
        }
#endif
        ProcessDirty();
    }

    int IndexOfSpline(Spline spline)
    {
        IReadOnlyList<Spline> splines = _container.Splines;
        for(int i = 0; i < splines.Count; i++)
        {
            if(splines[i] == spline)
            {
                return i;
            }
        }

        return -1;
    }

    void ProcessDirty()
    {
        _scheduled = false;
        if(this == null || isActiveAndEnabled == false || _arms == null)
        {
            return;
        }

        // 바뀐 구간 양 끝 노드 → 그 노드들의 잘라 낼 길이를 다시 계산 → 그 노드에 붙은 구간 전부 다시
        HashSet<int> nodes = new HashSet<int>();
        HashSet<int> edges = new HashSet<int>(_dirtyEdges);
        foreach(int e in _dirtyEdges)
        {
            if(e >= _edges.Count)
            {
                continue;
            }

            if(_edges[e].NodeA >= 0) nodes.Add(_edges[e].NodeA);
            if(_edges[e].NodeB >= 0) nodes.Add(_edges[e].NodeB);
        }

        _dirtyEdges.Clear();

        foreach(int n in nodes)
        {
            foreach(Arm arm in _arms[n])
            {
                edges.Add(arm.Edge);
            }
        }

        // 잘라 낼 길이부터 전부 계산한 뒤에 메시를 만든다 (구간 메시가 양 끝 노드의 값을 쓰므로)
        Dictionary<int, ArmShape[]> shapes = new Dictionary<int, ArmShape[]>();
        foreach(int n in nodes)
        {
            shapes[n] = ComputeNode(n);
        }

        foreach(int e in edges)
        {
            BuildEdge(e);
        }

        foreach(KeyValuePair<int, ArmShape[]> pair in shapes)
        {
            BuildNode(pair.Key, pair.Value);
        }
    }

    public void RebuildAll()
    {
        if(_container == null)
        {
            _container = GetComponent<SplineContainer>();
        }

        int count = Mathf.Min(_edges.Count, _container.Splines.Count);
        _hullNodes = 0;
        _skippedCorners = 0;
        _trimA = new float[_edges.Count];
        _trimB = new float[_edges.Count];
        _plazaRadius = new float[_nodeCount];
        _arms = new List<Arm>[_nodeCount];
        for(int n = 0; n < _nodeCount; n++)
        {
            _arms[n] = new List<Arm>();
        }

        for(int e = 0; e < count; e++)
        {
            if(_edges[e].NodeA >= 0) _arms[_edges[e].NodeA].Add(new Arm { Edge = e, AtEnd = false });
            if(_edges[e].NodeB >= 0) _arms[_edges[e].NodeB].Add(new Arm { Edge = e, AtEnd = true });
        }

        ArmShape[][] shapes = new ArmShape[_nodeCount][];
        for(int n = 0; n < _nodeCount; n++)
        {
            shapes[n] = ComputeNode(n);
        }

        for(int e = 0; e < count; e++)
        {
            BuildEdge(e);
        }

        for(int n = 0; n < _nodeCount; n++)
        {
            BuildNode(n, shapes[n]);
        }
    }

    // ───────────────────────── 노드: 방향 · 잘라 낼 길이 ─────────────────────────
    // 길 끝들을 각도 순서로 세우고, 이웃한 두 길의 인도 바깥선이 만나는 곳까지 + 모서리 여유만큼 각 길을 잘라 낸다
    ArmShape[] ComputeNode(int node)
    {
        List<Arm> arms = _arms[node];
        ArmShape[] shapes = new ArmShape[arms.Count];
        if(arms.Count == 0)
        {
            return shapes;
        }

        Vector3 center = NodePosition(node);
        for(int k = 0; k < arms.Count; k++)
        {
            Arm arm = arms[k];
            Spline spline = _container.Splines[arm.Edge];
            Profile profile = ProfileOf(arm.Edge);
            float length = spline.GetLength();

            // 노드에서 조금(최대 2유닛) 들어간 점으로 방향을 잰다 — 끝 점 접선보다 안정적
            float probe = Mathf.Min(2f, length * 0.45f);
            Vector3 p = Position(spline, (arm.AtEnd ? length - probe : probe) / Mathf.Max(length, 0.001f));
            Vector3 dir = Flat(p - center);
            if(dir.sqrMagnitude < 1e-6f)
            {
                dir = Vector3.forward;
            }

            shapes[k] = new ArmShape
            {
                Edge = arm.Edge,
                AtEnd = arm.AtEnd,
                Dir = dir,
                Half = profile.Carriage * 0.5f,
                Outer = profile.Carriage * 0.5f + profile.Sidewalk,
                Angle = Mathf.Atan2(dir.z, dir.x),
                Trim = _cornerRadius,
            };
        }

        Array.Sort(shapes, (a, b) => a.Angle.CompareTo(b.Angle));   // 위에서 봐서 반시계 순서

        // 광장: 원 반지름을 정하고, 길마다 차도 모서리(±Half)가 원 위에 오도록 자른다 (중심선 기준 √(R² − Half²))
        bool plaza = IsPlaza(node, shapes.Length);
        if(plaza)
        {
            float radius = PlazaRadius(shapes);
            _plazaRadius[node] = radius;
            for(int k = 0; k < shapes.Length; k++)
            {
                shapes[k].Trim = Mathf.Sqrt(Mathf.Max(radius * radius - shapes[k].Half * shapes[k].Half, 0.01f));
            }
        }

        for(int k = 0; k < shapes.Length && shapes.Length > 1 && plaza == false; k++)
        {
            int next = (k + 1) % shapes.Length;
            if(Gap(shapes[k], shapes[next]) > 170f)
            {
                continue;   // 거의 일직선이거나 바깥쪽으로 벌어진 쪽 — 서로 부딪히지 않음
            }

            // k의 왼쪽 바깥선 · next의 오른쪽 바깥선이 만나는 점 (각자 길을 따라 s · u 만큼 나간 곳)
            if(Intersect(center, shapes[k].Dir, Left(shapes[k].Dir) * shapes[k].Outer,
                         shapes[next].Dir, Right(shapes[next].Dir) * shapes[next].Outer, out float s, out float u))
            {
                shapes[k].Trim = Mathf.Max(shapes[k].Trim, s + _cornerRadius);
                shapes[next].Trim = Mathf.Max(shapes[next].Trim, u + _cornerRadius);
            }
        }

        // 상한 두 개: ① 거의 평행하게 겹친 길은 만나는 점이 아주 멀어진다 → 가장 넓은 길 폭의 몇 배까지만
        //             ② 길이가 짧으면 판이 반대쪽 노드까지 먹지 않게 길이의 45%까지만
        float widest = 0f;
        foreach(ArmShape shape in shapes)
        {
            widest = Mathf.Max(widest, shape.Outer);
        }

        for(int k = 0; k < shapes.Length; k++)
        {
            float length = _container.Splines[shapes[k].Edge].GetLength();
            shapes[k].Trim = Mathf.Min(shapes[k].Trim, plaza ? float.MaxValue : widest * 4f + _cornerRadius, length * 0.45f);
            if(shapes[k].AtEnd)
            {
                _trimB[shapes[k].Edge] = shapes[k].Trim;
            }
            else
            {
                _trimA[shapes[k].Edge] = shapes[k].Trim;
            }

            // 잘린 자리는 곡선을 따라 잰다 — BuildEdge와 같은 계산(거리 ÷ 길이 = t)이라 구간 끝 단면과 딱 맞는다.
            //  노드에서 직선으로 Trim만큼 간 점을 쓰면 길이 휘어 있을 때 판 · 모서리가 구간 끝과 어긋나 틈이 생긴다
            Spline spline = _container.Splines[shapes[k].Edge];
            float d = shapes[k].AtEnd ? length - shapes[k].Trim : shapes[k].Trim;
            spline.Evaluate(d / Mathf.Max(length, 0.001f), out float3 position, out float3 tangent, out float3 up);
            Vector3 along = Flat(tangent);
            if(along.sqrMagnitude < 1e-6f)
            {
                along = shapes[k].AtEnd ? -shapes[k].Dir : shapes[k].Dir;
            }

            shapes[k].Cut = new Vector3(position.x, 0f, position.z);
            shapes[k].CutDir = shapes[k].AtEnd ? -along : along;
        }

        return shapes;
    }

    bool IsPlaza(int node, int armCount) => armCount >= 3 && _plazaNodes != null && _plazaNodes.Contains(node);

    // 광장 원 반지름: 가장 넓은 인도 바깥 + 모서리 여유에서 시작해, 이웃한 두 길(인도 바깥까지)이 원 둘레에서
    //  서로 겹치지 않을 때까지 0.25씩 키운다. 반지름 R에서 폭 o인 길이 차지하는 각 = asin(o / R) (양쪽이니 두 길 합)
    //  쉽게 말하면: 길이 좁게 모여 들어올수록 원을 키워서 원 둘레에서는 길끼리 떨어져 있게 한다
    float PlazaRadius(ArmShape[] shapes)
    {
        float radius = 0f;
        foreach(ArmShape shape in shapes)
        {
            radius = Mathf.Max(radius, shape.Outer + _cornerRadius);
        }

        for(int guard = 0; guard < 400; guard++)
        {
            bool fits = true;
            for(int k = 0; k < shapes.Length; k++)
            {
                ArmShape a = shapes[k];
                ArmShape b = shapes[(k + 1) % shapes.Length];
                float need = Mathf.Asin(Mathf.Min(1f, a.Outer / radius)) + Mathf.Asin(Mathf.Min(1f, b.Outer / radius)) + _cornerRadius / radius;
                if(need > Gap(a, b) * Mathf.Deg2Rad)
                {
                    fits = false;
                    break;
                }
            }

            if(fits)
            {
                break;
            }

            radius += 0.25f;
        }

        // 너무 크면 이웃 교차로까지 먹는다 → 가장 넓은 길 폭(인도 포함)의 1.5배까지만. 넘치는 곳은 원 둘레에서 길이 조금 겹친다
        float widest = 0f;
        foreach(ArmShape shape in shapes)
        {
            widest = Mathf.Max(widest, shape.Outer);
        }

        return Mathf.Min(radius, widest * 3f + _cornerRadius);
    }

    // a에서 b까지 반시계로 벌어진 각도 (도)
    static float Gap(ArmShape a, ArmShape b)
    {
        float gap = (b.Angle - a.Angle) * Mathf.Rad2Deg;
        if(gap <= 0f)
        {
            gap += 360f;
        }

        return gap;
    }

    // 두 직선 (center + offsetA + s·dirA) · (center + offsetB + u·dirB) 의 만나는 점
    static bool Intersect(Vector3 center, Vector3 dirA, Vector3 offsetA, Vector3 dirB, Vector3 offsetB, out float s, out float u)
    {
        // offsetA + s·dirA = offsetB + u·dirB  →  s·dirA − u·dirB = offsetB − offsetA  (xz 2×2)
        float det = dirA.x * -dirB.z - dirA.z * -dirB.x;
        s = 0f;
        u = 0f;
        if(Mathf.Abs(det) < 1e-5f)
        {
            return false;
        }

        Vector3 rhs = offsetB - offsetA;
        s = (rhs.x * -dirB.z - rhs.z * -dirB.x) / det;
        u = (dirA.x * rhs.z - dirA.z * rhs.x) / det;
        return s > -0.01f && u > -0.01f;
    }

    // ───────────────────────── 구간 메시 ─────────────────────────
    void BuildEdge(int e)
    {
        if(e >= _edgeFilters.Length || _edgeFilters[e] == null)
        {
            return;
        }

        Mesh mesh = MeshOf(_edgeFilters[e], $"RoadEdge_{e}");
        Spline spline = _container.Splines[e];
        Profile profile = ProfileOf(e);
        float length = spline.GetLength();
        float start = _edges[e].NodeA >= 0 ? _trimA[e] : 0f;
        float end = length - (_edges[e].NodeB >= 0 ? _trimB[e] : 0f);

        MeshBuilder builder = new MeshBuilder();
        if(spline.Count >= 2 && end - start > 0.05f)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt((end - start) / Mathf.Max(0.2f, _step)));
            float half = profile.Carriage * 0.5f;
            float outer = half + profile.Sidewalk;
            bool sidewalk = profile.Sidewalk > 0.01f;
            float top = SidewalkTop;
            float band = half + Mathf.Min(_curbBand, profile.Sidewalk);   // 평평 모드 연석 띠 바깥선 (인도보다 넓지 않게)

            // 단면마다 레일(길 따라 이어지는 점 줄) 위의 점을 하나씩 찍는다
            Rails rails = new Rails(segments + 1);
            Vector3 forward = Vector3.forward;
            for(int i = 0; i <= segments; i++)
            {
                float d = Mathf.Lerp(start, end, (float)i / segments);
                spline.Evaluate(d / Mathf.Max(length, 0.001f), out float3 position, out float3 tangent, out float3 up);
                Vector3 flat = Flat(tangent);
                if(flat.sqrMagnitude > 1e-6f)
                {
                    forward = flat;
                }

                Vector3 right = Right(forward);
                Vector3 c = new Vector3(position.x, 0f, position.z);
                rails.Set(i, c, right, half, outer, _roadY, top, d, band);
            }

            builder.Strip(SubSurface, rails.CarriageL, rails.CarriageR, Vector3.up, rails.Distance, profile.Carriage, profile.WorldUv == false);
            if(sidewalk && FlatCurb)
            {
                // 평평 모드: 연석 띠(차도 끝 ~ band) + 인도(band ~ 바깥). 옆면 없음
                //  연석 띠 UV는 길을 따라감(v = 거리 × 0.5, 세계 UV와 같은 배율) → 긴 연석 블록 이음매가 늘 길에 직각 (12-06)
                builder.Strip(SubCurb, rails.BandL, rails.CurbTopL, Vector3.up, rails.Distance, 2f, true);
                builder.Strip(SubCurb, rails.CurbTopR, rails.BandR, Vector3.up, rails.Distance, 2f, true);
                builder.Strip(SubSidewalk, rails.OuterTopL, rails.BandL, Vector3.up, null, 0f, false);
                builder.Strip(SubSidewalk, rails.BandR, rails.OuterTopR, Vector3.up, null, 0f, false);
            }
            else if(sidewalk)
            {
                // 인도 윗면 (왼쪽 · 오른쪽) — 왼→오 순서로 넣으면 앞면이 위를 향한다
                builder.Strip(SubSidewalk, rails.OuterTopL, rails.CurbTopL, Vector3.up, null, 0f, false);
                builder.Strip(SubSidewalk, rails.CurbTopR, rails.OuterTopR, Vector3.up, null, 0f, false);
                // 연석 옆면: 차도를 바라봄 / 인도 바깥 옆면: 바깥을 바라봄
                builder.Strip(SubCurb, rails.CurbTopL, rails.CarriageL, rails.RightDir, null, 0f, false);
                builder.Strip(SubCurb, rails.CarriageR, rails.CurbTopR, rails.LeftDir, null, 0f, false);
                builder.Strip(SubCurb, rails.OuterBottomL, rails.OuterTopL, rails.LeftDir, null, 0f, false);
                builder.Strip(SubCurb, rails.OuterTopR, rails.OuterBottomR, rails.RightDir, null, 0f, false);
            }
        }

        builder.Apply(mesh);
    }

    // ───────────────────────── 노드 메시 ─────────────────────────
    void BuildNode(int node, ArmShape[] shapes)
    {
        if(node >= _nodeFilters.Length || _nodeFilters[node] == null)
        {
            return;
        }

        Mesh mesh = MeshOf(_nodeFilters[node], $"RoadNode_{node}");
        MeshBuilder builder = new MeshBuilder();
        if(shapes == null || shapes.Length < 2)
        {
            builder.Apply(mesh);
            return;
        }

        Vector3 center = NodePosition(node);
        if(IsPlaza(node, shapes.Length))
        {
            BuildPlaza(builder, center, shapes, _plazaRadius[node]);
            builder.Apply(mesh);
            return;
        }

        Vector3 c0 = new Vector3(center.x, _roadY, center.z);
        float top = SidewalkTop;
        const int CornerSteps = 6;

        // 차도 판 테두리: 길마다 (오른쪽 모서리 → 왼쪽 모서리) → 다음 길까지 모서리 곡선
        List<Vector3> rim = new List<Vector3>();
        for(int k = 0; k < shapes.Length; k++)
        {
            ArmShape a = shapes[k];
            ArmShape b = shapes[(k + 1) % shapes.Length];

            // 모든 점을 "구간 메시가 끝난 단면"(Cut)에서 잰다 → 판 · 인도 모서리가 구간 끝 점과 같은 자리에서 시작해 틈이 없다
            rim.Add(At(a.Cut + Right(a.CutDir) * a.Half, _roadY));
            List<Vector3> inner = Corner(center, a, b, a.Half, b.Half, CornerSteps, false);
            foreach(Vector3 p in inner)
            {
                rim.Add(At(p, _roadY));
            }

            // 인도 모서리: 한쪽이라도 인도가 있으면 안쪽(연석) 곡선 ~ 바깥 곡선 사이를 채움
            if(a.Outer - a.Half > 0.01f || b.Outer - b.Half > 0.01f)
            {
                List<Vector3> outer = Corner(center, a, b, a.Outer, b.Outer, CornerSteps, true);

                // 안쪽(연석) 곡선이 접히는 곳 = 두 길이 거의 겹쳐 나가는 곳 → 인도 모서리를 만들 자리가 없다
                if(Turns(center, inner) == false)
                {
                    _skippedCorners++;
                    continue;
                }

                // 평평 모드: 안쪽 곡선과 같은 방식으로 띠 폭만큼 바깥 곡선을 하나 더 그려 둘 사이 = 연석 띠, 그 바깥 = 인도
                List<Vector3> edgeOfWalk = inner;
                if(FlatCurb)
                {
                    float bandA = a.Half + Mathf.Min(_curbBand, a.Outer - a.Half);
                    float bandB = b.Half + Mathf.Min(_curbBand, b.Outer - b.Half);
                    List<Vector3> band = Corner(center, a, b, bandA, bandB, CornerSteps, false);
                    if(builder.Polygon(SubCurb, Ring(band, inner, top)) == false)
                    {
                        _skippedCorners++;
                    }

                    edgeOfWalk = band;
                }

                // 인도 윗면 = 바깥 곡선(from → to) + 안쪽 곡선(거꾸로)으로 둘러싼 다각형을 귀 자르기로 채운다.
                //  안쪽 · 바깥 점을 하나씩 짝지어 띠로 만들면 두 곡선 길이가 많이 다를 때(짧은 길 · 폭 다른 길) 칸이 뒤집힌다
                if(builder.Polygon(SubSidewalk, Ring(outer, edgeOfWalk, top)) == false)
                {
                    _skippedCorners++;
                }

                if(FlatCurb)
                {
                    continue;   // 평평 모드는 옆면 없음
                }

                // 연석 옆면(차도 쪽) · 인도 바깥 옆면 — 각 곡선을 따라가며 법선은 곡선의 왼쪽(노드 쪽) · 오른쪽(바깥)
                builder.Strip(SubCurb, Lift(inner, _roadY), Lift(inner, top), Sides(inner, true), null, 0f, false);
                builder.Strip(SubCurb, Lift(outer, top), Lift(outer, 0f), Sides(outer, false), null, 0f, false);
            }
        }

        // 차도 판: 테두리가 노드를 한 바퀴 반시계로만 돌면(보통의 교차로) 테두리 그대로 노드 중심에서 부채꼴 — 연석선과 딱 맞는다.
        //  짧은 길 · 예각 때문에 테두리가 거꾸로 도는 곳만 볼록 껍질로 대신한다 (오목한 부분은 인도가 덮어 안 보이고 판이 접히지 않음)
        if(Encircles(center, rim))
        {
            builder.Fan(SubSurface, c0, rim);
        }
        else
        {
            List<Vector3> hull = ConvexHull(rim);
            Vector3 middle = Vector3.zero;
            foreach(Vector3 p in hull)
            {
                middle += p;
            }

            builder.Fan(SubSurface, hull.Count > 0 ? middle / hull.Count : c0, hull);
            _hullNodes++;
        }

        builder.Apply(mesh);
    }

    // 둥근 광장 판: 길 끝 단면 + 길 사이 원호 = 차도 판 테두리. 길 사이 바깥쪽 = 원 둘레를 따라 도는 연석 띠 · 인도
    //  길은 차도 모서리가 원 위에 오도록 잘려 있어(ComputeNode) 판과 구간 메시가 틈 없이 만난다.
    //  안쪽 · 띠 · 바깥 호를 같은 점 개수로 찍어 짝지은 띠(Strip)로 깐다 — 원호는 서로 나란해서 칸이 뒤집히지 않는다
    void BuildPlaza(MeshBuilder builder, Vector3 center, ArmShape[] shapes, float radius)
    {
        float top = SidewalkTop;
        List<Vector3> rim = new List<Vector3>();
        for(int k = 0; k < shapes.Length; k++)
        {
            ArmShape a = shapes[k];
            ArmShape b = shapes[(k + 1) % shapes.Length];
            Vector3 from = a.Cut + Left(a.CutDir) * a.Half;
            Vector3 to = b.Cut + Right(b.CutDir) * b.Half;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Sweep(center, from, to) * radius), 2, 64);
            rim.Add(At(a.Cut + Right(a.CutDir) * a.Half, _roadY));
            List<Vector3> inner = Arc(center, from, to, radius, steps);
            for(int i = 0; i < inner.Count - 1; i++)   // 끝 점(to) = 다음 길의 첫 점이라 넣지 않음
            {
                rim.Add(At(inner[i], _roadY));
            }

            // 두 길 중 인도가 넓은 쪽 폭만큼 원 바깥에 인도 띠 (골목끼리면 인도 없음)
            float walk = Mathf.Max(a.Outer - a.Half, b.Outer - b.Half);
            if(walk <= 0.01f || Sweep(center, from, to) > Mathf.PI * 1.75f)
            {
                continue;
            }

            List<Vector3> outer = Arc(center, a.Cut + Left(a.CutDir) * a.Outer, b.Cut + Right(b.CutDir) * b.Outer, radius + walk, steps);
            List<Vector3> edgeOfWalk = inner;
            if(FlatCurb)
            {
                float bandA = a.Half + Mathf.Min(_curbBand, a.Outer - a.Half);
                float bandB = b.Half + Mathf.Min(_curbBand, b.Outer - b.Half);
                List<Vector3> band = Arc(center, a.Cut + Left(a.CutDir) * bandA, b.Cut + Right(b.CutDir) * bandB, radius + Mathf.Min(_curbBand, walk), steps);
                builder.Strip(SubCurb, Lift(inner, top), Lift(band, top), Vector3.up, null, 0f, false);
                edgeOfWalk = band;
            }

            builder.Strip(SubSidewalk, Lift(edgeOfWalk, top), Lift(outer, top), Vector3.up, null, 0f, false);
            if(FlatCurb)
            {
                continue;
            }

            builder.Strip(SubCurb, Lift(inner, _roadY), Lift(inner, top), Sides(inner, true), null, 0f, false);
            builder.Strip(SubCurb, Lift(outer, top), Lift(outer, 0f), Sides(outer, false), null, 0f, false);
        }

        builder.Fan(SubSurface, At(center, _roadY), rim);
    }

    // center 둘레로 from → to 까지 반시계로 도는 각 (라디안, 0 ~ 2π)
    static float Sweep(Vector3 center, Vector3 from, Vector3 to)
    {
        Vector3 f = Flat3(from - center);
        Vector3 t = Flat3(to - center);
        float sweep = Mathf.Atan2(t.z, t.x) - Mathf.Atan2(f.z, f.x);
        while(sweep <= 0f)
        {
            sweep += Mathf.PI * 2f;
        }

        return sweep;
    }

    // from → to 를 center 둘레 반시계로 잇는 호 (점 steps + 1개). 양 끝은 주어진 점 그대로, 사이 점은 반지름 radius 위
    static List<Vector3> Arc(Vector3 center, Vector3 from, Vector3 to, float radius, int steps)
    {
        Vector3 f = Flat3(from - center);
        float start = Mathf.Atan2(f.z, f.x);
        float sweep = Sweep(center, from, to);
        List<Vector3> points = new List<Vector3>(steps + 1) { from };
        for(int i = 1; i < steps; i++)
        {
            float angle = start + sweep * i / steps;
            points.Add(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
        }

        points.Add(to);
        return points;
    }

    // 바깥 곡선(from → to) + 안쪽 곡선(거꾸로) = 둘러싼 다각형 (높이 y)
    static List<Vector3> Ring(List<Vector3> outer, List<Vector3> inner, float y)
    {
        List<Vector3> ring = new List<Vector3>(outer.Count + inner.Count);
        foreach(Vector3 p in outer)
        {
            ring.Add(At(p, y));
        }

        for(int i = inner.Count - 1; i >= 0; i--)
        {
            ring.Add(At(inner[i], y));
        }

        return ring;
    }

    // 곡선이 노드를 중심으로 반시계로만 도는지 (한 번이라도 거꾸로 돌면 접힌 것)
    static bool Turns(Vector3 center, List<Vector3> points)
    {
        for(int i = 0; i + 1 < points.Count; i++)
        {
            Vector3 p = points[i] - center;
            Vector3 q = points[i + 1] - center;
            if(p.x * q.z - p.z * q.x < -1e-4f)
            {
                return false;
            }
        }

        return true;
    }

    // 닫힌 테두리가 중심을 반시계로 정확히 한 바퀴만 도는지 (거꾸로 도는 칸이 없고, 돈 각도 합이 360°)
    static bool Encircles(Vector3 center, List<Vector3> rim)
    {
        if(rim.Count < 3)
        {
            return false;
        }

        float total = 0f;
        for(int i = 0; i < rim.Count; i++)
        {
            Vector3 p = rim[i] - center;
            Vector3 q = rim[(i + 1) % rim.Count] - center;
            float cross = p.x * q.z - p.z * q.x;
            if(cross < -1e-4f || p.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            total += Mathf.Atan2(cross, p.x * q.x + p.z * q.z);
        }

        return Mathf.Abs(total - Mathf.PI * 2f) < 0.01f;
    }

    static Vector3[] Lift(List<Vector3> points, float y)
    {
        Vector3[] result = new Vector3[points.Count];
        for(int i = 0; i < points.Count; i++)
        {
            result[i] = At(points[i], y);
        }

        return result;
    }

    // 곡선 점마다 옆 방향: toLeft = 진행 방향 왼쪽(노드 쪽), 아니면 오른쪽(바깥)
    static Vector3[] Sides(List<Vector3> points, bool toLeft)
    {
        Vector3[] result = new Vector3[points.Count];
        Vector3 last = Vector3.forward;
        for(int i = 0; i < points.Count; i++)
        {
            Vector3 along = Flat(points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]);
            if(along.sqrMagnitude > 1e-6f)
            {
                last = along;
            }

            result[i] = toLeft ? Left(last) : Right(last);
        }

        return result;
    }

    // 볼록 껍질 (모노톤 체인) — xz 평면, 반시계 순서로 돌려줌
    static List<Vector3> ConvexHull(List<Vector3> points)
    {
        List<Vector3> sorted = new List<Vector3>(points);
        sorted.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.z.CompareTo(q.z));
        List<Vector3> hull = new List<Vector3>();
        for(int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            for(int i = 0; i < sorted.Count; i++)
            {
                Vector3 p = sorted[pass == 0 ? i : sorted.Count - 1 - i];
                while(hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(p);
            }

            hull.RemoveAt(hull.Count - 1);   // 다음 줄의 첫 점과 겹침
        }

        return hull;
    }

    static float Cross(Vector3 o, Vector3 a, Vector3 b) => (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x);

    // a의 왼쪽 선(폭 wa) → b의 오른쪽 선(폭 wb) 모서리 곡선. 양 끝 = 각 길이 잘린 단면 위의 점.
    //  두 선을 노드 쪽으로 늘려 만나면 그 점을 조절점으로 한 2차 베지어(연석이 둥글게 돌아감), 아니면 직선
    static List<Vector3> Corner(Vector3 center, ArmShape a, ArmShape b, float wa, float wb, int steps, bool sharp)
    {
        Vector3 from = a.Cut + Left(a.CutDir) * wa;
        Vector3 to = b.Cut + Right(b.CutDir) * wb;
        List<Vector3> points = new List<Vector3>(steps + 1);

        // 170°보다 벌어진 쪽(T자 뒤편 · 꺾인 길 바깥)은 직선으로 이으면 노드 반대편으로 넘어가 판이 접힌다
        //  → 노드를 중심으로 도는 호로 잇는다 (각도는 반시계로, 반지름은 양 끝 사이를 고르게)
        if(Gap(a, b) > 170f)
        {
            Vector3 fromOffset = Flat3(from - center);
            Vector3 toOffset = Flat3(to - center);
            float fromAngle = Mathf.Atan2(fromOffset.z, fromOffset.x);
            float sweep = Mathf.Atan2(toOffset.z, toOffset.x) - fromAngle;
            while(sweep <= 0f)
            {
                sweep += Mathf.PI * 2f;
            }

            for(int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float angle = fromAngle + sweep * t;
                float radius = Mathf.Lerp(fromOffset.magnitude, toOffset.magnitude, t);
                points.Add(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
            }

            return points;
        }

        // 두 선(from에서 a를 거슬러 노드 쪽으로 s, to에서 b를 거슬러 u)이 만나는 점 P
        //  ① s, u > 0 (P가 두 잘린 자리보다 노드 쪽) → P를 조절점으로 한 2차 베지어 = 둥근 모서리
        //  ② 한쪽이 0 이하 (짧은 길이라 잘린 자리가 상대 길의 인도 안까지 들어옴)
        //     인도 바깥선(sharp) → from → P → to 꺾인 선 = 각진 모서리. 직선이면 안쪽 곡선을 파고들어 인도가 접힌다
        //     차도 선 → 직선. P가 구간 메시 위라 꺾인 선을 쓰면 판이 구간 차도와 겹쳐 깜빡인다(직선 바깥은 그 길 인도가 덮음)
        //  ③ 거의 평행이거나 P가 너무 멀면 직선
        float reach = Mathf.Max(wa, wb) * 2f + Mathf.Max(a.Trim, b.Trim);
        if(Lines(from, -a.CutDir, to, -b.CutDir, out float s, out float u) && Mathf.Abs(s) < reach && Mathf.Abs(u) < reach)
        {
            Vector3 corner = from - a.CutDir * s;
            if(s > 0.01f && u > 0.01f)
            {
                for(int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float inv = 1f - t;
                    points.Add(inv * inv * from + 2f * inv * t * corner + t * t * to);
                }

                return points;
            }

            if(sharp == false)
            {
                for(int i = 0; i <= steps; i++)
                {
                    points.Add(Vector3.Lerp(from, to, (float)i / steps));
                }

                return points;
            }

            // 꺾인 선을 길이 비율대로 steps칸으로 나눠 찍는다 (점 개수를 곡선과 같게)
            float first = Vector3.Distance(from, corner);
            float total = first + Vector3.Distance(corner, to);
            for(int i = 0; i <= steps; i++)
            {
                float d = total * i / steps;
                points.Add(d <= first || total < 1e-5f
                    ? Vector3.Lerp(from, corner, first > 1e-5f ? d / first : 1f)
                    : Vector3.Lerp(corner, to, (d - first) / Mathf.Max(total - first, 1e-5f)));
            }

            return points;
        }

        for(int i = 0; i <= steps; i++)
        {
            points.Add(Vector3.Lerp(from, to, (float)i / steps));
        }

        return points;
    }

    // 두 직선 (pa + s·da) · (pb + u·db) 의 만나는 점 — 평행이면 false
    static bool Lines(Vector3 pa, Vector3 da, Vector3 pb, Vector3 db, out float s, out float u)
    {
        float det = da.x * -db.z - da.z * -db.x;
        s = 0f;
        u = 0f;
        if(Mathf.Abs(det) < 1e-4f)
        {
            return false;
        }

        Vector3 rhs = pb - pa;
        s = (rhs.x * -db.z - rhs.z * -db.x) / det;
        u = (da.x * rhs.z - da.z * rhs.x) / det;
        return true;
    }

    // ───────────────────────── 도우미 ─────────────────────────
    Vector3 NodePosition(int node)
    {
        Arm arm = _arms[node][0];
        Spline spline = _container.Splines[arm.Edge];
        float3 p = spline[arm.AtEnd ? spline.Count - 1 : 0].Position;
        return new Vector3(p.x, 0f, p.z);
    }

    Profile ProfileOf(int edge)
    {
        int index = Mathf.Clamp(_edges[edge].Profile, 0, _profiles.Count - 1);
        return _profiles[index];
    }

    static Vector3 Position(Spline spline, float t)
    {
        float3 p = spline.EvaluatePosition(Mathf.Clamp01(t));
        return new Vector3(p.x, 0f, p.z);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.zero;
    }

    static Vector3 Flat(float3 v) => Flat(new Vector3(v.x, v.y, v.z));

    static Vector3 Right(Vector3 forward) => new Vector3(forward.z, 0f, -forward.x);   // 위에서 봐서 시계 방향 90°

    static Vector3 Left(Vector3 forward) => new Vector3(-forward.z, 0f, forward.x);

    static Vector3 At(Vector3 p, float y) => new Vector3(p.x, y, p.z);

    static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0f, v.z);   // 길이는 그대로 두고 높이만 0

    static Mesh MeshOf(MeshFilter filter, string name)
    {
        Mesh mesh = filter.sharedMesh;
        if(mesh == null || (mesh.hideFlags & HideFlags.DontSave) == 0)
        {
            mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            filter.sharedMesh = mesh;
        }

        return mesh;
    }

    // 단면 레일 — 길을 따라 이어지는 점 줄 (왼쪽 바깥 ~ 오른쪽 바깥)
    class Rails
    {
        public readonly Vector3[] CarriageL, CarriageR, CurbTopL, CurbTopR, BandL, BandR, OuterTopL, OuterTopR, OuterBottomL, OuterBottomR;
        public readonly Vector3[] RightDir, LeftDir;
        public readonly float[] Distance;

        public Rails(int count)
        {
            CarriageL = new Vector3[count];
            CarriageR = new Vector3[count];
            CurbTopL = new Vector3[count];
            CurbTopR = new Vector3[count];
            BandL = new Vector3[count];
            BandR = new Vector3[count];
            OuterTopL = new Vector3[count];
            OuterTopR = new Vector3[count];
            OuterBottomL = new Vector3[count];
            OuterBottomR = new Vector3[count];
            RightDir = new Vector3[count];
            LeftDir = new Vector3[count];
            Distance = new float[count];
        }

        public void Set(int i, Vector3 c, Vector3 right, float half, float outer, float roadY, float top, float distance, float band)
        {
            CarriageL[i] = At(c - right * half, roadY);
            CarriageR[i] = At(c + right * half, roadY);
            CurbTopL[i] = At(c - right * half, top);
            CurbTopR[i] = At(c + right * half, top);
            BandL[i] = At(c - right * band, top);
            BandR[i] = At(c + right * band, top);
            OuterTopL[i] = At(c - right * outer, top);
            OuterTopR[i] = At(c + right * outer, top);
            OuterBottomL[i] = At(c - right * outer, 0f);
            OuterBottomR[i] = At(c + right * outer, 0f);
            RightDir[i] = right;
            LeftDir[i] = -right;
            Distance[i] = distance;
        }
    }

    // 메시 조립기 — 하위 메시 3개(차도 · 인도 · 연석)
    class MeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int>[] _triangles = { new List<int>(), new List<int>(), new List<int>() };

        // 두 레일 사이 띠. a → b 방향이 "오른쪽"이 되게 넘기면 (진행 방향 × 오른쪽) 면이 앞면
        //  roadUv = true 면 u = 가로 0~1, v = 거리 / 폭 (차도 줄무늬용), 아니면 월드 xz
        public void Strip(int sub, Vector3[] a, Vector3[] b, Vector3 normal, float[] distance, float width, bool roadUv)
        {
            Strip(sub, a, b, null, normal, distance, width, roadUv);
        }

        public void Strip(int sub, Vector3[] a, Vector3[] b, Vector3[] normals, float[] distance, float width, bool roadUv)
        {
            Strip(sub, a, b, normals, Vector3.zero, distance, width, roadUv);
        }

        void Strip(int sub, Vector3[] a, Vector3[] b, Vector3[] normals, Vector3 normal, float[] distance, float width, bool roadUv)
        {
            int count = Mathf.Min(a.Length, b.Length);
            if(count < 2)
            {
                return;
            }

            int baseIndex = _vertices.Count;
            for(int i = 0; i < count; i++)
            {
                Vector3 n = normals != null ? normals[i] : normal;
                _vertices.Add(a[i]);
                _vertices.Add(b[i]);
                _normals.Add(n);
                _normals.Add(n);
                if(roadUv && distance != null)
                {
                    float v = distance[i] / Mathf.Max(0.01f, width);
                    _uvs.Add(new Vector2(0f, v));
                    _uvs.Add(new Vector2(1f, v));
                }
                else
                {
                    _uvs.Add(new Vector2(a[i].x + a[i].y, a[i].z) * 0.5f);
                    _uvs.Add(new Vector2(b[i].x + b[i].y, b[i].z) * 0.5f);
                }
            }

            List<int> tris = _triangles[sub];
            for(int i = 0; i < count - 1; i++)
            {
                int a0 = baseIndex + i * 2;
                int b0 = a0 + 1;
                int a1 = a0 + 2;
                int b1 = a0 + 3;
                tris.Add(a0); tris.Add(a1); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(b0);
            }
        }

        // 가운데 점 하나에서 테두리로 부채꼴 (테두리는 위에서 봐서 반시계 순서)
        public void Fan(int sub, Vector3 center, List<Vector3> rim)
        {
            if(rim.Count < 3)
            {
                return;
            }

            int c = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(Vector3.up);
            _uvs.Add(new Vector2(center.x, center.z) * 0.5f);
            for(int i = 0; i < rim.Count; i++)
            {
                _vertices.Add(rim[i]);
                _normals.Add(Vector3.up);
                _uvs.Add(new Vector2(rim[i].x, rim[i].z) * 0.5f);
            }

            List<int> tris = _triangles[sub];
            for(int i = 0; i < rim.Count; i++)
            {
                int p = c + 1 + i;
                int q = c + 1 + (i + 1) % rim.Count;
                // 반시계 테두리 → 위에서 봐서 시계 방향이 되게 (가운데, 다음, 이번)
                tris.Add(c); tris.Add(q); tris.Add(p);
            }
        }

        // 단순 다각형(xz) 채우기 — 귀 자르기. 볼록한 꼭짓점만 귀로 떼므로 만들어지는 삼각형은 절대 뒤집히지 않는다.
        //  다 못 채우면(꼬인 다각형) 채운 만큼만 남기고 false
        public bool Polygon(int sub, List<Vector3> points)
        {
            List<Vector3> poly = new List<Vector3>(points.Count);
            foreach(Vector3 p in points)
            {
                if(poly.Count == 0 || (Flat3(p) - Flat3(poly[poly.Count - 1])).sqrMagnitude > 1e-6f)
                {
                    poly.Add(p);
                }
            }

            while(poly.Count > 1 && (Flat3(poly[0]) - Flat3(poly[poly.Count - 1])).sqrMagnitude <= 1e-6f)
            {
                poly.RemoveAt(poly.Count - 1);
            }

            if(poly.Count < 3)
            {
                return true;
            }

            float area = 0f;
            for(int i = 0; i < poly.Count; i++)
            {
                Vector3 p = poly[i];
                Vector3 q = poly[(i + 1) % poly.Count];
                area += p.x * q.z - q.x * p.z;
            }

            if(area < 0f)
            {
                poly.Reverse();   // 반시계로 통일
            }

            int start = _vertices.Count;
            foreach(Vector3 p in poly)
            {
                _vertices.Add(p);
                _normals.Add(Vector3.up);
                _uvs.Add(new Vector2(p.x, p.z) * 0.5f);
            }

            List<int> index = new List<int>(poly.Count);
            for(int i = 0; i < poly.Count; i++)
            {
                index.Add(i);
            }

            List<int> tris = _triangles[sub];
            while(index.Count > 3)
            {
                bool clipped = false;
                for(int k = 0; k < index.Count; k++)
                {
                    int i0 = index[(k + index.Count - 1) % index.Count];
                    int i1 = index[k];
                    int i2 = index[(k + 1) % index.Count];
                    if(Cross(poly[i0], poly[i1], poly[i2]) <= 1e-6f)
                    {
                        continue;   // 오목하거나 일직선 — 귀가 아님
                    }

                    bool inside = false;
                    foreach(int j in index)
                    {
                        if(j != i0 && j != i1 && j != i2 && InTriangle(poly[j], poly[i0], poly[i1], poly[i2]))
                        {
                            inside = true;
                            break;
                        }
                    }

                    if(inside)
                    {
                        continue;
                    }

                    // 반시계 삼각형 → 위에서 봐서 시계 방향이 되게 뒤집어 넣는다 (앞면 = 위)
                    tris.Add(start + i0); tris.Add(start + i2); tris.Add(start + i1);
                    index.RemoveAt(k);
                    clipped = true;
                    break;
                }

                if(clipped == false)
                {
                    return false;
                }
            }

            if(Cross(poly[index[0]], poly[index[1]], poly[index[2]]) > 1e-6f)
            {
                tris.Add(start + index[0]); tris.Add(start + index[2]); tris.Add(start + index[1]);
            }

            return true;
        }

        static bool InTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            return Cross(a, b, p) >= 0f && Cross(b, c, p) >= 0f && Cross(c, a, p) >= 0f;
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = 3;
            for(int s = 0; s < 3; s++)
            {
                mesh.SetTriangles(_triangles[s], s, false);
            }

            mesh.RecalculateTangents();   // 노멀맵 재질(도로 타일)용 — 없으면 요철 방향이 0이 되어 면이 깨져 보인다
            mesh.RecalculateBounds();
        }
    }
}
