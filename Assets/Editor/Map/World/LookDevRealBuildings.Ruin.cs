using System.Collections.Generic;
using UnityEngine;

// 무너짐 뒷정리(12-07) — 삼각형을 지운 뒤 남는 어색함 두 가지를 고침
//  1) 떠 있는 조각: 메시를 '붙어 있는 덩어리'로 나눔(정점 위치 1 mm 가 같으면 붙음)
//     면적 20 m² 이상이거나 바닥에 닿은 덩어리 = 몸체(벽), 나머지 = 장식(창틀 · 루버 · 차양 · 유리 한 장 · 실외기)
//     장식은 (a) 한 삼각형이라도 잘렸으면 통째로 지움(반쪽 창틀 없음)
//            (b) 원래 0.5 m 안에 벽이 있던 정점 중 절반 넘게가 벽을 잃었으면 지움(뒤 벽이 사라져 공중에 뜬 것)
//     (b)를 '원래 대비'로 보는 이유: 멀쩡한 건물의 튀어나온 차양 · 간판까지 지우지 않으려고
//  2) 잘린 면 두께: 몸체 삼각형 중 '지워진 삼각형과 맞닿은 변'(그 변을 쓰는 남은 몸체 삼각형이 하나뿐)을
//     벽 안쪽으로 0.25 m 밀어낸 띠(거친 콘크리트) + 띠에서 삐져나온 철근
//  쉽게 말하면: 종이 상자를 가위로 자른 것처럼 보이던 걸, 두께 있는 벽이 부서진 것처럼 보이게
internal static partial class LookDevRealBuildings
{
    const float BodyArea = 20f;          // 이 면적 이상 덩어리 = 몸체
    const float SupportDistance = 0.5f;  // 장식이 벽에 '붙어 있다'고 보는 거리
    const float WallThickness = 0.25f;   // 잘린 면 두께
    const float RebarRadius = 0.012f;
    internal const string CutSlot = "cut";
    internal const string RebarSlot = "rebar";

    // 삼각형마다 덩어리 번호 · 몸체 여부
    static bool[] FindBody(Vector3[] pos, int[] tri, int triCount, out int[] pieceOf)
    {
        int[] parent = new int[triCount];
        for(int t = 0; t < triCount; t++)
        {
            parent[t] = t;
        }

        Dictionary<long, int> firstAt = new Dictionary<long, int>();
        float groundY = float.MaxValue;
        for(int t = 0; t < triCount; t++)
        {
            for(int k = 0; k < 3; k++)
            {
                Vector3 p = pos[tri[t * 3 + k]];
                groundY = Mathf.Min(groundY, p.y);
                long key = PositionKey(p);
                if(firstAt.TryGetValue(key, out int other))
                {
                    Union(parent, other, t);
                }
                else
                {
                    firstAt[key] = t;
                }
            }
        }

        Dictionary<int, float> area = new Dictionary<int, float>();
        HashSet<int> grounded = new HashSet<int>();
        pieceOf = new int[triCount];
        for(int t = 0; t < triCount; t++)
        {
            int root = Find(parent, t);
            pieceOf[t] = root;
            Vector3 a = pos[tri[t * 3]], b = pos[tri[t * 3 + 1]], c = pos[tri[t * 3 + 2]];
            area.TryGetValue(root, out float sum);
            area[root] = sum + Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            if(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) < groundY + 0.3f)
            {
                grounded.Add(root);
            }
        }

        bool[] body = new bool[triCount];
        for(int t = 0; t < triCount; t++)
        {
            body[t] = area[pieceOf[t]] >= BodyArea || grounded.Contains(pieceOf[t]);
        }

        return body;
    }

    // 1) 떠 있는 장식 지우기 → 더 지운 삼각형 수
    static int RemoveLoosePieces(Vector3[] pos, int[] tri, int triCount, bool[] removed, bool[] body, int[] pieceOf)
    {
        // (a) 잘린 장식
        HashSet<int> cutPieces = new HashSet<int>();
        for(int t = 0; t < triCount; t++)
        {
            if(removed[t] && body[t] == false)
            {
                cutPieces.Add(pieceOf[t]);
            }
        }

        // (b) 받침 검사 — 몸체 삼각형을 1 m 격자에 넣어 두고(받침 거리만큼 넓혀서), 정점이 든 칸만 봄
        Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        for(int t = 0; t < triCount; t++)
        {
            if(body[t] == false)
            {
                continue;
            }

            Vector3 a = pos[tri[t * 3]], b = pos[tri[t * 3 + 1]], c = pos[tri[t * 3 + 2]];
            Vector3Int lo = Vector3Int.FloorToInt(Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * SupportDistance);
            Vector3Int hi = Vector3Int.FloorToInt(Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * SupportDistance);
            for(int x = lo.x; x <= hi.x; x++)
            {
                for(int y = lo.y; y <= hi.y; y++)
                {
                    for(int z = lo.z; z <= hi.z; z++)
                    {
                        long key = CellKey(x, y, z);
                        if(grid.TryGetValue(key, out List<int> list) == false)
                        {
                            list = new List<int>();
                            grid[key] = list;
                        }

                        list.Add(t);
                    }
                }
            }
        }

        Dictionary<int, (int Before, int After)> support = new Dictionary<int, (int, int)>();
        for(int t = 0; t < triCount; t++)
        {
            if(body[t] || cutPieces.Contains(pieceOf[t]))
            {
                continue;
            }

            support.TryGetValue(pieceOf[t], out (int Before, int After) s);
            for(int k = 0; k < 3; k++)
            {
                Vector3 p = pos[tri[t * 3 + k]];
                Vector3Int cell = Vector3Int.FloorToInt(p);
                if(grid.TryGetValue(CellKey(cell.x, cell.y, cell.z), out List<int> near) == false)
                {
                    continue;
                }

                bool before = false, after = false;
                foreach(int w in near)
                {
                    Vector3 q = ClosestOnTriangle(p, pos[tri[w * 3]], pos[tri[w * 3 + 1]], pos[tri[w * 3 + 2]]);
                    if((q - p).sqrMagnitude <= SupportDistance * SupportDistance)
                    {
                        before = true;
                        after |= removed[w] == false;
                        if(after)
                        {
                            break;
                        }
                    }
                }

                s.Before += before ? 1 : 0;
                s.After += after ? 1 : 0;
            }

            support[pieceOf[t]] = s;
        }

        int extra = 0;
        for(int t = 0; t < triCount; t++)
        {
            if(body[t] || removed[t])
            {
                continue;
            }

            bool drop = cutPieces.Contains(pieceOf[t]);
            if(drop == false && support.TryGetValue(pieceOf[t], out (int Before, int After) s))
            {
                drop = s.Before > 0 && s.After * 2 < s.Before;   // 원래 받침의 절반 넘게를 잃음
            }

            if(drop)
            {
                removed[t] = true;
                extra++;
            }
        }

        return extra;
    }

    // 2) 잘린 면 두께 + 철근. addTri(슬롯, a, b, c, 노멀) 로 출력 메시에 붙임 → 붙인 띠 수
    static int AddCutFaces(Vector3[] pos, int[] tri, int triCount, bool[] removed, bool[] body, bool[] glass, Vector3[] faceN, int seed,
                           System.Action<string, Vector3, Vector3, Vector3, Vector3> addTri)
    {
        // 변(정점 위치 두 개) → 그 변을 쓰는 몸체 삼각형: 남은 것 수 · 지운 것 수 · 남은 삼각형
        Dictionary<(long, long), (int Kept, int Gone, int Tri, int I0, int I1)> edges = new Dictionary<(long, long), (int, int, int, int, int)>();
        for(int t = 0; t < triCount; t++)
        {
            if(body[t] == false)
            {
                continue;
            }

            for(int k = 0; k < 3; k++)
            {
                int i0 = tri[t * 3 + k], i1 = tri[t * 3 + (k + 1) % 3];
                long k0 = PositionKey(pos[i0]), k1 = PositionKey(pos[i1]);
                (long, long) key = k0 < k1 ? (k0, k1) : (k1, k0);
                edges.TryGetValue(key, out var e);
                if(removed[t])
                {
                    e.Gone++;
                }
                else
                {
                    e.Kept++;
                    e.Tri = t;
                    e.I0 = i0;
                    e.I1 = i1;
                }

                edges[key] = e;
            }
        }

        int strips = 0;
        foreach(var e in edges.Values)
        {
            if(e.Kept != 1 || e.Gone == 0 || glass[e.Tri])
            {
                continue;
            }

            int t = e.Tri;
            Vector3 a = pos[e.I0], b = pos[e.I1];
            Vector3 n = faceN[t];
            Vector3 center = (pos[tri[t * 3]] + pos[tri[t * 3 + 1]] + pos[tri[t * 3 + 2]]) / 3f;
            Vector3 side = Vector3.Cross(b - a, n).normalized;   // 면 위에서 변에 수직 — 잘린 쪽(바깥)을 향하게
            if(Vector3.Dot(side, (a + b) * 0.5f - center) < 0f)
            {
                side = -side;
            }

            // 안쪽 모서리는 정점 위치마다 조금씩 뒤로(0 ~ 0.12 m) — 반듯한 자른 면 대신 깨진 면. 위치로 정하므로 옆 띠와 맞물림
            Vector3 ai = a - n * WallThickness - side * 0.12f * Hash(Fold(PositionKey(a)) + seed);
            Vector3 bi = b - n * WallThickness - side * 0.12f * Hash(Fold(PositionKey(b)) + seed);
            Vector3 fn = Vector3.Cross(b - a, ai - a).normalized;
            if(Vector3.Dot(fn, side) < 0f)
            {
                fn = -fn;
            }

            Quad(CutSlot, a, b, bi, ai, fn, addTri);
            strips++;

            // 철근: 0.45 m 마다 절반쯤, 잘린 면 가운데 깊이에서 바깥으로 0.25 ~ 0.7 m(조금씩 휘어진 방향)
            float length = (b - a).magnitude;
            int slots = Mathf.FloorToInt(length / 0.45f);
            int h = Fold(PositionKey(a)) * 31 + Fold(PositionKey(b)) + seed * 7;
            for(int j = 0; j < slots; j++)
            {
                if(Hash(h + j * 13) > 0.45f)
                {
                    continue;
                }

                Vector3 root = Vector3.Lerp(a, b, (j + 0.5f) / slots) - n * WallThickness * 0.5f;
                Vector3 dir = (side + n * (Hash(h + j * 13 + 1) - 0.5f) * 0.8f + Vector3.up * (Hash(h + j * 13 + 2) - 0.4f) * 0.6f).normalized;
                Rebar(root - dir * 0.05f, root + dir * Mathf.Lerp(0.25f, 0.7f, Hash(h + j * 13 + 3)), addTri);
            }
        }

        return strips;
    }

    // 사각형 하나 = 삼각형 둘(노멀 쪽이 앞면)
    static void Quad(string slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n,
                     System.Action<string, Vector3, Vector3, Vector3, Vector3> addTri)
    {
        if(Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f)
        {
            (b, d) = (d, b);
        }

        addTri(slot, a, b, c, n);
        addTri(slot, a, c, d, n);
    }

    // 가는 사각 막대(옆면 4개 + 끝 1개)
    static void Rebar(Vector3 from, Vector3 to, System.Action<string, Vector3, Vector3, Vector3, Vector3> addTri)
    {
        Vector3 axis = (to - from).normalized;
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized * RebarRadius;
        Vector3 v = Vector3.Cross(axis, u).normalized * RebarRadius;
        Vector3[] ring = { u + v, -u + v, -u - v, u - v };
        for(int k = 0; k < 4; k++)
        {
            Vector3 p = ring[k], q = ring[(k + 1) % 4];
            Quad(RebarSlot, from + p, from + q, to + q, to + p, (p + q).normalized, addTri);
        }

        Quad(RebarSlot, to + ring[0], to + ring[1], to + ring[2], to + ring[3], axis, addTri);
    }

    // 점에서 가장 가까운 삼각형 위 점(Ericson, Real-Time Collision Detection 5.1.5)
    static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if(d1 <= 0f && d2 <= 0f)
        {
            return a;
        }

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if(d3 >= 0f && d4 <= d3)
        {
            return b;
        }

        float vc = d1 * d4 - d3 * d2;
        if(vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            return a + ab * (d1 / (d1 - d3));
        }

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if(d6 >= 0f && d5 <= d6)
        {
            return c;
        }

        float vb = d5 * d2 - d1 * d6;
        if(vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            return a + ac * (d2 / (d2 - d6));
        }

        float va = d3 * d6 - d5 * d4;
        if(va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
        {
            return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        }

        float denom = 1f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    static long CellKey(int x, int y, int z)
    {
        return ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);
    }

    static int Fold(long k)
    {
        return (int)(k ^ (k >> 32));
    }
}
