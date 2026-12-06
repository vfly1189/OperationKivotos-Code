using System.Collections.Generic;
using UnityEngine;

// 사실풍 거리 부품 킷 (12-06) — 가로등 · 볼라드 · 벤치 · 화단 · 자판기 · 쓰레기통 · 배전함 · 표지판 · 카페 탁자 · 꽃 상자
//  + 벽 부품: 실외기 · 세로 배관 · 돌출 간판 · 계량기 · 벽등 (LookDevRealDressing 이 레이캐스트로 벽면을 찾아 붙임)
//  · 치수 = 실제 m, 피벗 = 바닥 가운데, 정면 = +z
//  · UV0 = 실제 m (상자 = 면 방향별 평면 투영, 원기둥 = 둘레 길이 × 높이) → Kivotos/Map 사진 · 잔결 크기가 어디서나 같음
//  · 부품 하나 = 메시 하나(재질마다 서브메시) → 오브젝트 수 · 드로우콜을 줄임
//  쉽게 말하면: 길에 놓는 소품을 상자 · 기둥 조합으로 찍어내는 틀. 재질은 지역별로 바꿔 끼움
internal sealed class LookDevRealKit
{
    // 지역마다 바꿔 끼우는 재질 묶음
    internal sealed class Palette
    {
        public Material Pole;       // 가로등 · 표지판 기둥
        public Material Lamp;       // 등 갓 아래(발광)
        public Material Bollard;
        public Material Accent;     // 볼라드 띠 · 장식
        public Material Wood;       // 벤치 판 · 꽃 상자
        public Material Steel;      // 벤치 다리 · 쓰레기통
        public Material Concrete;   // 화단 · 받침
        public Material Leaf;
        public Material Flower;
        public Material Paint;      // 자판기 · 배전함 몸체
        public Material Screen;     // 자판기 진열창(발광)
        public Material Dark;
        public Material Sign;
        public Material Unit;       // 실외기 · 계량기 몸체
        public Material SignFace;   // 돌출 간판 앞면(밀레니엄 = 발광)
    }

    readonly Dictionary<Material, (List<Vector3> V, List<Vector3> N, List<Vector2> Uv, List<int> T)> _parts =
        new Dictionary<Material, (List<Vector3>, List<Vector3>, List<Vector2>, List<int>)>();

    Matrix4x4 _xf = Matrix4x4.identity;

    // ───────── 기본 도형 ─────────
    void Box(Vector3 a, Vector3 b, Material m)
    {
        Vector3[] c =
        {
            new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z),
            new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z),
        };
        int[][] faces =
        {
            new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 },
            new[] { 0, 4, 7, 3 }, new[] { 1, 2, 6, 5 },
            new[] { 0, 1, 5, 4 }, new[] { 3, 7, 6, 2 },
        };
        Vector3[] normals = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.down, Vector3.up };
        var part = Part(m);
        for(int f = 0; f < 6; f++)
        {
            int start = part.V.Count;
            foreach(int i in faces[f])
            {
                Vector3 p = c[i];
                part.V.Add(_xf.MultiplyPoint3x4(p));
                part.N.Add(_xf.MultiplyVector(normals[f]).normalized);
                part.Uv.Add(f < 2 ? new Vector2(p.x, p.y) : f < 4 ? new Vector2(p.z, p.y) : new Vector2(p.x, p.z));
            }

            part.T.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }

    // 세운 원기둥(가운데 아래 = bottom). caps = 위 · 아래 뚜껑
    void Cylinder(Vector3 bottom, float radius, float height, Material m, int sides = 12, bool caps = true)
    {
        var part = Part(m);
        int start = part.V.Count;
        float arc = 2f * Mathf.PI * radius;
        for(int s = 0; s <= sides; s++)
        {
            float a = s / (float)sides * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for(int k = 0; k < 2; k++)
            {
                Vector3 p = bottom + dir * radius + Vector3.up * height * k;
                part.V.Add(_xf.MultiplyPoint3x4(p));
                part.N.Add(_xf.MultiplyVector(dir).normalized);
                part.Uv.Add(new Vector2(arc * s / sides, height * k));
            }
        }

        for(int s = 0; s < sides; s++)
        {
            int i = start + s * 2;
            part.T.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
        }

        if(caps == false)
        {
            return;
        }

        for(int k = 0; k < 2; k++)
        {
            Vector3 n = k == 0 ? Vector3.down : Vector3.up;
            int center = part.V.Count;
            Vector3 cp = bottom + Vector3.up * height * k;
            part.V.Add(_xf.MultiplyPoint3x4(cp));
            part.N.Add(_xf.MultiplyVector(n).normalized);
            part.Uv.Add(new Vector2(cp.x, cp.z));
            for(int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 p = cp + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                part.V.Add(_xf.MultiplyPoint3x4(p));
                part.N.Add(_xf.MultiplyVector(n).normalized);
                part.Uv.Add(new Vector2(p.x, p.z));
            }

            for(int s = 0; s < sides; s++)
            {
                if(k == 0)
                {
                    part.T.AddRange(new[] { center, center + 1 + s, center + 2 + s });
                }
                else
                {
                    part.T.AddRange(new[] { center, center + 2 + s, center + 1 + s });
                }
            }
        }
    }

    (List<Vector3> V, List<Vector3> N, List<Vector2> Uv, List<int> T) Part(Material m)
    {
        if(_parts.TryGetValue(m, out var part) == false)
        {
            part = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
            _parts[m] = part;
        }

        return part;
    }

    // 모은 도형 → 메시 하나(재질마다 서브메시)로 굽고 부모 아래 놓음. 피벗 = 바닥, 정면 +z 를 yaw 만큼 돌림
    GameObject Build(string name, Transform parent, Vector3 position, float yaw)
    {
        Mesh mesh = new Mesh { name = name };
        List<Vector3> v = new List<Vector3>();
        List<Vector3> n = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Material> mats = new List<Material>();
        List<List<int>> subs = new List<List<int>>();
        foreach(var kv in _parts)
        {
            int offset = v.Count;
            v.AddRange(kv.Value.V);
            n.AddRange(kv.Value.N);
            uv.AddRange(kv.Value.Uv);
            List<int> t = new List<int>(kv.Value.T.Count);
            foreach(int i in kv.Value.T)
            {
                t.Add(i + offset);
            }

            subs.Add(t);
            mats.Add(kv.Key);
        }

        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = subs.Count;
        for(int s = 0; s < subs.Count; s++)
        {
            mesh.SetTriangles(subs[s], s);
        }

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));   // 에디터 도구의 씬 구성
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        _parts.Clear();
        _xf = Matrix4x4.identity;
        return go;
    }

    // ───────── 부품 ─────────
    // 지면 판(도로 · 보도 · 연석 · 차선) — 부모 공간 좌표 그대로라 UV(m)가 옆 판과 이어짐
    internal GameObject Block(string name, Transform parent, Vector3 a, Vector3 b, Material m)
    {
        Box(a, b, m);
        return Build(name, parent, Vector3.zero, 0f);
    }

    // 현대식 가로등: 기둥 5.5 m + 길 쪽(+z)으로 뻗은 팔 + 납작한 등
    internal GameObject ModernLamp(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Cylinder(Vector3.zero, 0.16f, 0.5f, p.Concrete);
        Cylinder(Vector3.zero, 0.075f, 5.6f, p.Pole);
        Box(new Vector3(-0.04f, 5.45f, -0.04f), new Vector3(0.04f, 5.53f, 1.3f), p.Pole);
        Box(new Vector3(-0.16f, 5.38f, 1.0f), new Vector3(0.16f, 5.5f, 1.6f), p.Pole);
        Box(new Vector3(-0.13f, 5.36f, 1.04f), new Vector3(0.13f, 5.38f, 1.56f), p.Lamp);
        return Build("Lamp", parent, at, yaw);
    }

    // 고전식 가로등(게헨나): 받침 + 녹색 철 기둥 + 사각 등롱 + 금색 모자
    internal GameObject ClassicLamp(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Cylinder(Vector3.zero, 0.2f, 0.55f, p.Pole, 10);
        Cylinder(new Vector3(0f, 0.55f, 0f), 0.14f, 0.12f, p.Accent, 10);
        Cylinder(Vector3.zero, 0.07f, 3.6f, p.Pole, 10);
        Box(new Vector3(-0.2f, 3.55f, -0.2f), new Vector3(0.2f, 3.62f, 0.2f), p.Pole);
        Box(new Vector3(-0.17f, 3.62f, -0.17f), new Vector3(0.17f, 4.05f, 0.17f), p.Lamp);
        for(int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? -0.19f : 0.15f;
            float z = (i & 2) == 0 ? -0.19f : 0.15f;
            Box(new Vector3(x, 3.62f, z), new Vector3(x + 0.04f, 4.05f, z + 0.04f), p.Pole);
        }

        Box(new Vector3(-0.23f, 4.05f, -0.23f), new Vector3(0.23f, 4.12f, 0.23f), p.Pole);
        Cylinder(new Vector3(0f, 4.12f, 0f), 0.1f, 0.18f, p.Accent, 8);
        return Build("ClassicLamp", parent, at, yaw);
    }

    internal GameObject Bollard(Palette p, Transform parent, Vector3 at)
    {
        Cylinder(Vector3.zero, 0.09f, 0.85f, p.Bollard, 12);
        Cylinder(new Vector3(0f, 0.68f, 0f), 0.095f, 0.06f, p.Accent, 12, false);
        return Build("Bollard", parent, at, 0f);
    }

    // 벤치 1.8 m: 판 5장(앉는 판 3 · 등판 2) + 다리 2
    internal GameObject Bench(Palette p, Transform parent, Vector3 at, float yaw)
    {
        for(int i = 0; i < 3; i++)
        {
            float z = -0.22f + i * 0.15f;
            Box(new Vector3(-0.9f, 0.42f, z), new Vector3(0.9f, 0.46f, z + 0.12f), p.Wood);
        }

        for(int i = 0; i < 2; i++)
        {
            float y = 0.58f + i * 0.17f;
            Box(new Vector3(-0.9f, y, -0.3f), new Vector3(0.9f, y + 0.12f, -0.27f), p.Wood);
        }

        foreach(float x in new[] { -0.7f, 0.66f })
        {
            Box(new Vector3(x, 0f, -0.25f), new Vector3(x + 0.04f, 0.42f, 0.2f), p.Steel);
            Box(new Vector3(x, 0.42f, -0.31f), new Vector3(x + 0.04f, 0.9f, -0.27f), p.Steel);
        }

        return Build("Bench", parent, at, yaw);
    }

    // 화단(콘크리트 턱 + 덤불 덩어리 몇 개)
    internal GameObject Planter(Palette p, Transform parent, Vector3 at, float yaw, float length = 2.4f, int seed = 0)
    {
        float h = length * 0.5f;
        Box(new Vector3(-h, 0f, -0.45f), new Vector3(h, 0.5f, -0.35f), p.Concrete);
        Box(new Vector3(-h, 0f, 0.35f), new Vector3(h, 0.5f, 0.45f), p.Concrete);
        Box(new Vector3(-h, 0f, -0.35f), new Vector3(-h + 0.1f, 0.5f, 0.35f), p.Concrete);
        Box(new Vector3(h - 0.1f, 0f, -0.35f), new Vector3(h, 0.5f, 0.35f), p.Concrete);
        Box(new Vector3(-h + 0.1f, 0f, -0.35f), new Vector3(h - 0.1f, 0.42f, 0.35f), p.Dark);
        System.Random r = new System.Random(seed);
        int clumps = Mathf.Max(2, Mathf.RoundToInt(length / 0.5f));
        for(int i = 0; i < clumps; i++)
        {
            float x = -h + 0.25f + (length - 0.5f) * (i + 0.5f) / clumps + (float)(r.NextDouble() - 0.5) * 0.15f;
            float s = 0.22f + (float)r.NextDouble() * 0.12f;
            float y = 0.42f + s * (0.9f + (float)r.NextDouble() * 0.6f);
            Box(new Vector3(x - s, 0.4f, -s * 0.9f), new Vector3(x + s, y, s * 0.9f), p.Leaf);
            if(p.Flower != null && r.NextDouble() < 0.6)
            {
                float f = s * 0.45f;
                Box(new Vector3(x - f, y - 0.02f, -f), new Vector3(x + f, y + 0.06f, f), p.Flower);
            }
        }

        return Build("Planter", parent, at, yaw);
    }

    // 자판기 1.0 × 1.83 × 0.75 — 정면 = +z. 진열창(발광) · 버튼 줄 · 꺼내는 칸
    internal GameObject Vending(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-0.5f, 0.05f, -0.37f), new Vector3(0.5f, 1.83f, 0.37f), p.Paint);
        Box(new Vector3(-0.52f, 0f, -0.39f), new Vector3(0.52f, 0.05f, 0.39f), p.Dark);
        Box(new Vector3(-0.42f, 0.95f, 0.37f), new Vector3(0.3f, 1.72f, 0.39f), p.Screen);
        Box(new Vector3(-0.42f, 0.86f, 0.37f), new Vector3(0.3f, 0.92f, 0.385f), p.Dark);
        Box(new Vector3(0.34f, 0.7f, 0.37f), new Vector3(0.45f, 1.2f, 0.385f), p.Dark);
        Box(new Vector3(-0.38f, 0.18f, 0.37f), new Vector3(0.26f, 0.42f, 0.39f), p.Dark);
        Box(new Vector3(-0.5f, 1.83f, -0.37f), new Vector3(0.5f, 1.86f, 0.37f), p.Sign);
        return Build("Vending", parent, at, yaw);
    }

    internal GameObject TrashBin(Palette p, Transform parent, Vector3 at)
    {
        Cylinder(Vector3.zero, 0.24f, 0.85f, p.Steel, 14);
        Cylinder(new Vector3(0f, 0.85f, 0f), 0.26f, 0.06f, p.Dark, 14);
        return Build("TrashBin", parent, at, 0f);
    }

    // 배전함 0.8 × 1.25 × 0.4 + 받침
    internal GameObject UtilityBox(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-0.45f, 0f, -0.25f), new Vector3(0.45f, 0.15f, 0.25f), p.Concrete);
        Box(new Vector3(-0.4f, 0.15f, -0.2f), new Vector3(0.4f, 1.4f, 0.2f), p.Paint);
        Box(new Vector3(-0.42f, 1.4f, -0.22f), new Vector3(0.42f, 1.44f, 0.22f), p.Paint);
        Box(new Vector3(-0.01f, 0.25f, 0.2f), new Vector3(0.01f, 1.3f, 0.205f), p.Dark);
        return Build("UtilityBox", parent, at, yaw);
    }

    // 표지판: 가는 기둥 + 사각 판(앞 = Sign · 뒤 = Steel)
    internal GameObject SignPost(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Cylinder(Vector3.zero, 0.03f, 2.7f, p.Pole, 8);
        Box(new Vector3(-0.3f, 2.05f, 0.03f), new Vector3(0.3f, 2.65f, 0.045f), p.Sign);
        Box(new Vector3(-0.3f, 2.05f, 0.015f), new Vector3(0.3f, 2.65f, 0.03f), p.Steel);
        return Build("SignPost", parent, at, yaw);
    }

    // 카페 탁자(둥근 상판 + 다리) + 의자 2
    internal GameObject CafeSet(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Cylinder(Vector3.zero, 0.22f, 0.03f, p.Pole, 12);
        Cylinder(Vector3.zero, 0.035f, 0.72f, p.Pole, 8);
        Cylinder(new Vector3(0f, 0.72f, 0f), 0.36f, 0.03f, p.Wood, 16);
        foreach(float side in new[] { -1f, 1f })
        {
            _xf = Matrix4x4.TRS(new Vector3(side * 0.62f, 0f, 0f), Quaternion.Euler(0f, side * -90f, 0f), Vector3.one);
            Box(new Vector3(-0.2f, 0.44f, -0.2f), new Vector3(0.2f, 0.47f, 0.2f), p.Wood);
            Box(new Vector3(-0.2f, 0.47f, -0.22f), new Vector3(0.2f, 0.85f, -0.19f), p.Wood);
            foreach(Vector2 leg in new[] { new Vector2(-0.18f, -0.18f), new Vector2(0.15f, -0.18f), new Vector2(-0.18f, 0.15f), new Vector2(0.15f, 0.15f) })
            {
                Box(new Vector3(leg.x, 0f, leg.y), new Vector3(leg.x + 0.03f, 0.44f, leg.y + 0.03f), p.Pole);
            }
        }

        _xf = Matrix4x4.identity;
        return Build("CafeSet", parent, at, yaw);
    }

    // ───────── 벽 부품 — 피벗 = 벽면(뒤 가운데 아래), 정면 +z = 벽에서 밖으로 ─────────
    // 실외기 0.82 × 0.56 × 0.3 + 받침 쇠 2 + 팬 덮개 + 옆 배관
    internal GameObject AcUnit(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-0.41f, 0f, 0.04f), new Vector3(0.41f, 0.56f, 0.34f), p.Unit);
        foreach(float x in new[] { -0.3f, 0.27f })
        {
            Box(new Vector3(x, -0.04f, 0f), new Vector3(x + 0.03f, 0f, 0.38f), p.Steel);
            Box(new Vector3(x, -0.3f, 0f), new Vector3(x + 0.03f, -0.04f, 0.03f), p.Steel);
        }

        _xf = Matrix4x4.TRS(new Vector3(-0.1f, 0.28f, 0.34f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
        Cylinder(Vector3.zero, 0.21f, 0.012f, p.Dark, 20);
        Cylinder(Vector3.zero, 0.05f, 0.02f, p.Unit, 10);
        _xf = Matrix4x4.identity;
        Box(new Vector3(0.18f, 0.08f, 0.335f), new Vector3(0.36f, 0.48f, 0.345f), p.Dark);
        Cylinder(new Vector3(0.44f, -1.2f, 0.12f), 0.018f, 1.45f, p.Unit, 6);
        return Build("AcUnit", parent, at, yaw);
    }

    // 세로 배관(빗물받이) — 위 깔때기 + 1.5 m 마다 고정 띠
    internal GameObject Downpipe(Palette p, Transform parent, Vector3 at, float yaw, float height)
    {
        Cylinder(new Vector3(0f, 0f, 0.09f), 0.05f, height, p.Pole, 10);
        Box(new Vector3(-0.1f, height - 0.05f, 0f), new Vector3(0.1f, height + 0.18f, 0.2f), p.Pole);
        for(float y = 1.2f; y < height - 0.3f; y += 1.5f)
        {
            Box(new Vector3(-0.065f, y, 0f), new Vector3(0.065f, y + 0.04f, 0.15f), p.Pole);
        }

        Box(new Vector3(-0.06f, 0f, 0.09f), new Vector3(0.06f, 0.06f, 0.3f), p.Pole);   // 아래 토출구
        return Build("Downpipe", parent, at, yaw);
    }

    // 돌출 간판 — modern = 벽에 붙은 세로 상자(앞뒤 발광면) · 고전 = 쇠 팔 + 사슬 + 매단 판
    internal GameObject BladeSign(Palette p, Transform parent, Vector3 at, float yaw, bool modern)
    {
        if(modern)
        {
            Box(new Vector3(-0.06f, 0f, 0.05f), new Vector3(0.06f, 1.7f, 0.7f), p.Unit);
            Box(new Vector3(-0.065f, 0.1f, 0.1f), new Vector3(0.065f, 1.6f, 0.65f), p.SignFace);
            Box(new Vector3(-0.03f, 0.3f, 0f), new Vector3(0.03f, 1.4f, 0.05f), p.Steel);
        }
        else
        {
            Box(new Vector3(-0.08f, 0.55f, 0f), new Vector3(0.08f, 0.62f, 0.04f), p.Pole);
            Box(new Vector3(-0.02f, 0.55f, 0f), new Vector3(0.02f, 0.59f, 0.95f), p.Pole);
            Box(new Vector3(-0.02f, 0.3f, 0f), new Vector3(0.02f, 0.34f, 0.04f), p.Pole);
            _xf = Matrix4x4.TRS(new Vector3(0f, 0.32f, 0.02f), Quaternion.Euler(-30f, 0f, 0f), Vector3.one);
            Box(new Vector3(-0.015f, 0f, 0f), new Vector3(0.015f, 0.03f, 0.5f), p.Pole);   // 받침 사선
            _xf = Matrix4x4.identity;
            foreach(float z in new[] { 0.2f, 0.82f })
            {
                Box(new Vector3(-0.006f, 0.08f, z), new Vector3(0.006f, 0.55f, z + 0.012f), p.Pole);
            }

            Box(new Vector3(-0.03f, -0.38f, 0.14f), new Vector3(0.03f, 0.1f, 0.9f), p.SignFace);
            Box(new Vector3(-0.035f, -0.4f, 0.12f), new Vector3(0.035f, -0.36f, 0.92f), p.Accent);
            Box(new Vector3(-0.035f, 0.08f, 0.12f), new Vector3(0.035f, 0.12f, 0.92f), p.Accent);
        }

        return Build("BladeSign", parent, at, yaw);
    }

    // 계량기 함 0.36 × 0.5 × 0.16 + 들여다보는 창 + 아래 배관
    internal GameObject MeterBox(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-0.18f, 0f, 0f), new Vector3(0.18f, 0.5f, 0.16f), p.Unit);
        Box(new Vector3(-0.1f, 0.26f, 0.16f), new Vector3(0.1f, 0.4f, 0.165f), p.Dark);
        Cylinder(new Vector3(-0.08f, -0.9f, 0.06f), 0.02f, 0.9f, p.Steel, 6);
        Cylinder(new Vector3(0.08f, -0.9f, 0.06f), 0.02f, 0.9f, p.Steel, 6);
        return Build("MeterBox", parent, at, yaw);
    }

    // 벽등(게헨나) — 쇠 받침 + 팔 + 작은 등롱
    internal GameObject WallLamp(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-0.07f, -0.15f, 0f), new Vector3(0.07f, 0.15f, 0.03f), p.Pole);
        Box(new Vector3(-0.02f, 0.05f, 0f), new Vector3(0.02f, 0.09f, 0.32f), p.Pole);
        Box(new Vector3(-0.1f, -0.22f, 0.22f), new Vector3(0.1f, 0.05f, 0.42f), p.Lamp);
        foreach(Vector2 c in new[] { new Vector2(-0.11f, 0.21f), new Vector2(0.08f, 0.21f), new Vector2(-0.11f, 0.4f), new Vector2(0.08f, 0.4f) })
        {
            Box(new Vector3(c.x, -0.22f, c.y), new Vector3(c.x + 0.03f, 0.05f, c.y + 0.03f), p.Pole);
        }

        Box(new Vector3(-0.13f, 0.05f, 0.19f), new Vector3(0.13f, 0.1f, 0.45f), p.Pole);
        Cylinder(new Vector3(0f, 0.1f, 0.32f), 0.05f, 0.1f, p.Accent, 8);
        return Build("WallLamp", parent, at, yaw);
    }

    // 나무 꽃 상자(1.2 m) + 잎 · 꽃
    internal GameObject FlowerBox(Palette p, Transform parent, Vector3 at, float yaw, int seed = 0)
    {
        Box(new Vector3(-0.6f, 0f, -0.25f), new Vector3(0.6f, 0.5f, 0.25f), p.Wood);
        Box(new Vector3(-0.62f, 0.5f, -0.27f), new Vector3(0.62f, 0.54f, 0.27f), p.Wood);
        System.Random r = new System.Random(seed);
        for(int i = 0; i < 4; i++)
        {
            float x = -0.45f + i * 0.3f;
            float s = 0.16f + (float)r.NextDouble() * 0.06f;
            float y = 0.54f + s * (1.2f + (float)r.NextDouble() * 0.5f);
            Box(new Vector3(x - s, 0.5f, -s), new Vector3(x + s, y, s), p.Leaf);
            Box(new Vector3(x - s * 0.55f, y - 0.03f, -s * 0.55f), new Vector3(x + s * 0.55f, y + 0.05f, s * 0.55f), p.Flower);
        }

        return Build("FlowerBox", parent, at, yaw);
    }
    // ───────── 아비도스 · 파괴된 도시 부품 (12-06) ─────────
    // 돌린 상자: 가운데 c · 반 크기 half · 회전 rot (잔해 · 철근 · 전선 토막)
    void RotBox(Vector3 c, Vector3 half, Quaternion rot, Material m)
    {
        Matrix4x4 keep = _xf;
        _xf = keep * Matrix4x4.TRS(c, rot, Vector3.one);
        Box(-half, half, m);
        _xf = keep;
    }

    // 전신주 9 m(콘크리트 기둥 + 가로대 + 애자 + 변압기 통). 전선 거는 점 = 가로대 양끝(WirePoints)
    internal GameObject UtilityPole(Palette p, Transform parent, Vector3 at, float yaw, bool transformer)
    {
        Cylinder(Vector3.zero, 0.17f, 4.5f, p.Concrete, 12);
        Cylinder(new Vector3(0f, 4.5f, 0f), 0.13f, 4.6f, p.Concrete, 12);
        Box(new Vector3(-1.0f, 8.3f, -0.06f), new Vector3(1.0f, 8.42f, 0.06f), p.Steel);
        Box(new Vector3(-0.7f, 7.4f, -0.05f), new Vector3(0.7f, 7.5f, 0.05f), p.Steel);
        foreach(float x in new[] { -0.9f, -0.3f, 0.3f, 0.9f })
        {
            Cylinder(new Vector3(x, 8.42f, 0f), 0.045f, 0.16f, p.Accent, 6);
        }

        if(transformer)
        {
            Cylinder(new Vector3(0f, 6.1f, 0.38f), 0.26f, 0.85f, p.Unit, 14);
            Box(new Vector3(-0.08f, 6.4f, 0.1f), new Vector3(0.08f, 6.5f, 0.2f), p.Steel);
        }

        Box(new Vector3(-0.08f, 2.4f, 0.13f), new Vector3(0.08f, 2.9f, 0.16f), p.Sign);   // 번호판
        return Build("UtilityPole", parent, at, yaw);
    }

    internal static Vector3[] WirePoints(Vector3 at, float yaw)
    {
        Quaternion r = Quaternion.Euler(0f, yaw, 0f);
        return new[] { at + r * new Vector3(-0.9f, 8.5f, 0f), at + r * new Vector3(-0.3f, 8.5f, 0f), at + r * new Vector3(0.3f, 8.5f, 0f), at + r * new Vector3(0.9f, 8.5f, 0f) };
    }

    // 전선 — 두 점 사이를 늘어진 곡선(포물선)으로, 토막 상자 12개
    internal GameObject Wire(Palette p, Transform parent, Vector3 a, Vector3 b, float sag)
    {
        const int Segments = 12;
        Vector3 prev = a;
        for(int i = 1; i <= Segments; i++)
        {
            float t = i / (float)Segments;
            Vector3 q = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
            Vector3 d = q - prev;
            RotBox((prev + q) * 0.5f - a, new Vector3(0.012f, 0.012f, d.magnitude * 0.5f + 0.01f), Quaternion.LookRotation(d), p.Dark);
            prev = q;
        }

        return Build("Wire", parent, a, 0f);
    }

    // 버려진 차(4.3 × 1.75) — 몸체 + 지붕 + 창 띠 + 바퀴. burnt = 바퀴 없이 주저앉은 그을린 몸체
    internal GameObject CarWreck(Palette p, Transform parent, Vector3 at, float yaw, Material body, bool burnt)
    {
        float lift = burnt ? 0.12f : 0.32f;
        Box(new Vector3(-0.87f, lift, -2.15f), new Vector3(0.87f, lift + 0.68f, 2.15f), body);
        Box(new Vector3(-0.78f, lift + 0.68f, -1.1f), new Vector3(0.78f, lift + 1.12f, 0.95f), body);
        Box(new Vector3(-0.8f, lift + 0.74f, -1.05f), new Vector3(0.8f, lift + 1.06f, 0.9f), p.Dark);   // 창 띠(깨졌으면 속이 검음)
        Box(new Vector3(-0.88f, lift + 0.2f, 2.1f), new Vector3(0.88f, lift + 0.42f, 2.18f), burnt ? body : p.Steel);   // 범퍼
        Box(new Vector3(-0.88f, lift + 0.2f, -2.18f), new Vector3(0.88f, lift + 0.42f, -2.1f), burnt ? body : p.Steel);
        foreach(Vector2 w in new[] { new Vector2(-0.8f, 1.35f), new Vector2(0.8f, 1.35f), new Vector2(-0.8f, -1.35f), new Vector2(0.8f, -1.35f) })
        {
            float sx = Mathf.Sign(w.x);
            _xf = Matrix4x4.TRS(new Vector3(w.x - sx * 0.1f, burnt ? 0.2f : 0.33f, w.y), Quaternion.Euler(0f, 0f, sx * 90f), Vector3.one);
            Cylinder(Vector3.zero, burnt ? 0.2f : 0.33f, 0.2f, burnt ? body : p.Dark, 14);
            _xf = Matrix4x4.identity;
        }

        return Build(burnt ? "CarBurnt" : "CarAbandoned", parent, at, yaw);
    }

    // 잔해 더미 — 반지름 radius · 높이 height 원뿔 안에 돌린 콘크리트 조각 + 납작한 판 + 철근
    internal GameObject Rubble(Material concrete, Material rebar, Transform parent, Vector3 at, float radius, float height, int seed)
    {
        System.Random r = new System.Random(seed);
        float Rand(float a, float b) => a + (float)r.NextDouble() * (b - a);
        int chunks = Mathf.RoundToInt(radius * radius * 9f) + 8;
        for(int i = 0; i < chunks; i++)
        {
            float d = radius * Mathf.Sqrt((float)r.NextDouble());
            float ang = Rand(0f, Mathf.PI * 2f);
            float top = height * (1f - d / radius);
            float s = Rand(0.12f, 0.45f) * (0.6f + 0.6f * (1f - d / radius));
            Vector3 c = new Vector3(Mathf.Cos(ang) * d, Rand(0f, top) * 0.85f + s * 0.3f, Mathf.Sin(ang) * d);
            RotBox(c, new Vector3(s * Rand(0.6f, 1.4f), s * Rand(0.35f, 0.9f), s * Rand(0.6f, 1.4f)), Quaternion.Euler(Rand(-40f, 40f), Rand(0f, 360f), Rand(-40f, 40f)), concrete);
        }

        for(int i = 0; i < Mathf.Max(1, Mathf.RoundToInt(radius)); i++)   // 깨진 바닥판
        {
            float ang = Rand(0f, Mathf.PI * 2f);
            float d = Rand(0f, radius * 0.6f);
            RotBox(new Vector3(Mathf.Cos(ang) * d, height * 0.35f, Mathf.Sin(ang) * d), new Vector3(Rand(0.6f, 1.3f), 0.1f, Rand(0.5f, 1.0f)), Quaternion.Euler(Rand(-35f, 35f), Rand(0f, 360f), Rand(-30f, 30f)), concrete);
        }

        for(int i = 0; i < Mathf.RoundToInt(radius * 3f); i++)   // 철근
        {
            float ang = Rand(0f, Mathf.PI * 2f);
            float d = Rand(0f, radius * 0.8f);
            RotBox(new Vector3(Mathf.Cos(ang) * d, height * (1f - d / radius) * 0.7f, Mathf.Sin(ang) * d), new Vector3(0.012f, 0.012f, Rand(0.4f, 1.1f)), Quaternion.Euler(Rand(-70f, 20f), Rand(0f, 360f), 0f), rebar);
        }

        return Build("Rubble", parent, at, 0f);
    }

    // 콘크리트 방호벽(저지 배리어) 2 m — 아래 넓은 단 + 위 좁은 몸
    internal GameObject JerseyBarrier(Palette p, Transform parent, Vector3 at, float yaw)
    {
        Box(new Vector3(-1f, 0f, -0.3f), new Vector3(1f, 0.25f, 0.3f), p.Concrete);
        Box(new Vector3(-1f, 0.25f, -0.18f), new Vector3(1f, 0.55f, 0.18f), p.Concrete);
        Box(new Vector3(-1f, 0.55f, -0.1f), new Vector3(1f, 0.82f, 0.1f), p.Concrete);
        return Build("JerseyBarrier", parent, at, yaw);
    }

    internal GameObject TrafficCone(Palette p, Transform parent, Vector3 at, float tilt)
    {
        Box(new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 0.04f, 0.2f), p.Dark);
        Cylinder(new Vector3(0f, 0.04f, 0f), 0.13f, 0.2f, p.Accent, 10);
        Cylinder(new Vector3(0f, 0.24f, 0f), 0.1f, 0.14f, p.Paint, 10);
        Cylinder(new Vector3(0f, 0.38f, 0f), 0.07f, 0.16f, p.Accent, 10);
        Cylinder(new Vector3(0f, 0.54f, 0f), 0.035f, 0.14f, p.Accent, 8);
        GameObject go = Build("TrafficCone", parent, at, 0f);
        go.transform.localRotation = Quaternion.Euler(tilt, (at.x * 37f) % 360f, 0f);
        return go;
    }
}
