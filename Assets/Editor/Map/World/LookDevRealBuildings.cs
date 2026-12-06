using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 트림 메시(밀레니엄 v3 · 게헨나) → 사실풍 메시 변환 (12-06)
//  · 형태는 그대로 두고 재질만 바꿈: 삼각형마다 원래 UV 의 띠(v × 4 = 시트 위 위치, bands.txt)를 읽어 재질 슬롯을 정함
//  · UV0 다시 만들기 = 실제 m
//      일반 면 = 물체 공간 평면 투영(면 노멀의 주축) → 옆 면끼리 무늬가 이어짐
//      유리 면 = 면 안 좌표(면 왼쪽 아래 = 0, 가로 = 바깥에서 봐서 오른쪽) → 방 · 창살이 면에 맞음
//  · 유리 면 정점 색 = R · G 면 크기 ÷ 16 m · B 면 난수 (Kivotos/MapGlass 가 읽음)
//  · 유리 '면' = 정점 번호를 공유하는 삼각형 묶음(같은 평면). 트림 UV 가 이어지는 곳만 정점이 공유되므로
//    커튼월 한 층 · 창 하나가 각각 한 면이 됨
//  · Blender Z-up 노드 회전(270°)을 메시에 구워 Y-up. 피벗 = 바닥 그대로
//  쉽게 말하면: 띠지(트림)를 붙여 둔 건물에서 '어느 띠지 자리가 무슨 재료인지' 표로 읽어, 진짜 재료로 다시 입히는 것
internal static partial class LookDevRealBuildings
{
    const string OutDir = "Assets/Map/World/Realistic/Buildings";

    internal sealed class Region
    {
        public string Name;
        public string BandsPath;
        public Dictionary<string, string> BandToSlot;   // 띠 이름 → 슬롯 이름
        public Dictionary<string, Material> Slots;      // 슬롯 이름 → 재질
        public HashSet<string> GlassSlots;              // 면 안 좌표 UV + 면 정보 정점 색을 받을 슬롯
        public HashSet<string> FrontSlots;              // 정면 찾기(쇼윈도 · 로비 · 차양이 있는 쪽 = 길 쪽)
        public HashSet<string> MergeByPosition = new HashSet<string>();   // 정점 번호 대신 위치(1 mm)가 같으면 한 면 — 줄줄이 잘라 붙인 쇼윈도처럼 UV 가 끊긴 유리
        public List<(float A, float B, string Name)> Overrides = new List<(float, float, string)>();   // 띠 안을 더 잘게(먼저 봄) — 예: 쇼윈도 띠 맨 위 간판 줄
        public HashSet<string> KeepUvSlots = new HashSet<string>();   // 원래 UV(시트 좌표) 그대로 둘 슬롯 — 간판처럼 시트 그림 자체를 재질 텍스처로 쓸 때(12-07 서울)
        public Vector3 FrontFallback = Vector3.back;   // 정면 슬롯이 없는 건물(학교 등)의 물체 공간 정면 — Blender 정면 −y 는 가져오면 +z
    }

    // 무너짐(파괴된 도시) — 들쭉날쭉한 선 위 삼각형을 지움. 선 = 건물 높이 × Keep + 1.5 m 칸마다 계단 + 큰 물결
    //  뒷정리(떠 있는 장식 지우기 · 잘린 면 두께 · 철근) = LookDevRealBuildings.Ruin.cs
    internal sealed class Collapse
    {
        public float Keep = 0.65f;     // 남는 높이 비율(평균)
        public float Jag = 3.5f;       // 칸마다 들쭉날쭉(m)
        public float Slope = 0.4f;     // 한쪽으로 기운 무너짐(건물 폭 전체에서 높이 비율)
        public int Bites;              // 정면 중간 높이에 뜯겨 나간 구멍 수(포격 · 붕괴 자국) — 눈높이에서 보이는 파손
        public int Seed = 1;
    }

    internal sealed class Result
    {
        public Mesh Mesh;
        public Material[] Materials;
        public Vector3 Front;   // 물체 공간 정면 방향(수평)
        public int Faces;       // 유리 면 수
        public int Flipped;     // 감기 순서를 바로잡은 삼각형 수
        public string[] Slots;  // 서브메시마다 슬롯 이름(재질 바꿔 끼우기용)
        public int Removed;     // 무너짐으로 지운 삼각형 수
    }

    // fbxPath → 변환 메시(에셋으로 저장) + 슬롯 순서대로 재질
    internal static Result Convert(string fbxPath, Region region, Collapse collapse = null)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        MeshFilter filter = src.GetComponentInChildren<MeshFilter>();
        Mesh mesh = filter.sharedMesh;
        // 메시 하나짜리 FBX 는 루트 자신이 회전(270°)을 들고 있음 → 루트 위치만 빼고 회전 · 배율은 그대로 구움
        Matrix4x4 toRoot = Matrix4x4.Translate(-src.transform.position) * filter.transform.localToWorldMatrix;
        List<(float A, float B, string Name)> bands = ReadBands(region.BandsPath);

        Vector3[] srcPos = mesh.vertices;
        Vector3[] srcNrm = mesh.normals;
        Vector2[] srcUv = mesh.uv;
        int[] srcTri = mesh.triangles;
        int triCount = srcTri.Length / 3;
        Vector3[] pos = new Vector3[srcPos.Length];
        Vector3[] nrm = new Vector3[srcPos.Length];
        for(int i = 0; i < srcPos.Length; i++)
        {
            pos[i] = toRoot.MultiplyPoint3x4(srcPos[i]);
            nrm[i] = toRoot.MultiplyVector(srcNrm[i]).normalized;
        }

        // 1) 삼각형마다 슬롯 · 면 노멀
        string[] slotOf = new string[triCount];
        Vector3[] faceN = new Vector3[triCount];
        bool[] flip = new bool[triCount];   // 감기 순서가 정점 노멀과 반대인 삼각형(원래 트림 재질은 양면이라 보였음 → 뒷면 자르는 새 셰이더에선 사라짐)
        for(int t = 0; t < triCount; t++)
        {
            int a = srcTri[t * 3], b = srcTri[t * 3 + 1], c = srcTri[t * 3 + 2];
            float s = (srcUv[a].y + srcUv[b].y + srcUv[c].y) / 3f * 4f;   // 시트 위 위치(0 ~ 4)
            string band = BandAt(region.Overrides, s) ?? BandAt(bands, s);
            slotOf[t] = band != null && region.BandToSlot.TryGetValue(band, out string slot) ? slot : "default";
            Vector3 n = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            Vector3 avg = nrm[a] + nrm[b] + nrm[c];
            n = n.sqrMagnitude > 1e-12f ? n.normalized : avg.normalized;
            flip[t] = Vector3.Dot(n, avg) < 0f;
            faceN[t] = flip[t] ? -n : n;   // 감기 방향과 무관하게 정점 노멀 쪽(바깥)
        }

        // 1-2) 무너짐 — 지울 삼각형 표시(무게중심이 선 위면). 선은 건물 바닥 · 높이 · 가로 범위로 정함
        //      + 구멍(Bites): 정면(쇼윈도 · 차양 쪽) 벽 위 무작위 자리에서 반지름 안 삼각형을 지움(가장자리는 칸마다 들쭉날쭉)
        bool[] removed = new bool[triCount];
        int removedCount = 0;
        bool[] body = null;   // 무너짐 때만: 몸체(벽) 삼각형인가 — LookDevRealBuildings.Ruin.cs
        if(collapse != null)
        {
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 hi = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            foreach(Vector3 v in pos)
            {
                lo = Vector3.Min(lo, v);
                hi = Vector3.Max(hi, v);
            }

            float height = hi.y - lo.y;
            Vector3 span = hi - lo;
            Vector3 fd = Vector3.zero;   // 정면(삼각형 면적 가중) — 출력 단계와 같은 규칙
            for(int t = 0; t < triCount; t++)
            {
                if(region.FrontSlots.Contains(slotOf[t]))
                {
                    Vector3 ar = Vector3.Cross(pos[srcTri[t * 3 + 1]] - pos[srcTri[t * 3]], pos[srcTri[t * 3 + 2]] - pos[srcTri[t * 3]]);
                    fd += new Vector3(faceN[t].x, 0f, faceN[t].z) * ar.magnitude;
                }
            }

            fd = fd.sqrMagnitude > 1e-6f ? fd.normalized : Vector3.back;
            Vector3 sd = Vector3.Cross(Vector3.up, fd);
            float frontAt = float.MinValue, sideMin = float.MaxValue, sideMax = float.MinValue;
            foreach(Vector3 v in pos)
            {
                frontAt = Mathf.Max(frontAt, Vector3.Dot(v, fd));
                sideMin = Mathf.Min(sideMin, Vector3.Dot(v, sd));
                sideMax = Mathf.Max(sideMax, Vector3.Dot(v, sd));
            }

            List<(Vector3 C, float R)> bites = new List<(Vector3, float)>();
            for(int b = 0; b < collapse.Bites; b++)
            {
                float u = Mathf.Lerp(0.15f, 0.85f, Hash(collapse.Seed * 31 + b * 7 + 1));
                float hgt = lo.y + Mathf.Lerp(4.5f, Mathf.Min(height * 0.55f, 14f), Hash(collapse.Seed * 31 + b * 7 + 2));
                float r = Mathf.Lerp(2.2f, 4.2f, Hash(collapse.Seed * 31 + b * 7 + 3));
                bites.Add((fd * frontAt + sd * Mathf.Lerp(sideMin, sideMax, u) + Vector3.up * hgt, r));
            }

            for(int t = 0; t < triCount; t++)
            {
                Vector3 c = (pos[srcTri[t * 3]] + pos[srcTri[t * 3 + 1]] + pos[srcTri[t * 3 + 2]]) / 3f;
                float u = (c.x - lo.x) / Mathf.Max(span.x, 0.01f);
                float w = (c.z - lo.z) / Mathf.Max(span.z, 0.01f);
                int cellX = Mathf.FloorToInt((c.x - lo.x) / 1.5f);
                int cellZ = Mathf.FloorToInt((c.z - lo.z) / 1.5f);
                float jag = (Hash(cellX * 73 + cellZ * 151 + collapse.Seed * 997) - 0.5f) * 2f * collapse.Jag;
                float line = lo.y + height * (collapse.Keep + collapse.Slope * ((u + w) * 0.5f - 0.5f)) + jag
                    + Mathf.Sin((u + w) * 5.3f + collapse.Seed) * height * 0.06f;
                bool bitten = false;
                foreach((Vector3 bc, float br) in bites)
                {
                    float rough = 0.7f + 0.6f * Hash(Mathf.FloorToInt(c.x / 0.9f) * 17 + Mathf.FloorToInt(c.y / 0.9f) * 131 + Mathf.FloorToInt(c.z / 0.9f) * 389 + collapse.Seed);
                    bitten |= (c - bc).magnitude < br * rough;
                }

                if(c.y > line || bitten)
                {
                    removed[t] = true;
                    removedCount++;
                }
            }

            // 뒤 벽을 잃고 떠 있는 장식 · 반쯤 잘린 장식 지우기
            body = FindBody(pos, srcTri, triCount, out int[] pieceOf);
            removedCount += RemoveLoosePieces(pos, srcTri, triCount, removed, body, pieceOf);
        }

        // 2) 유리 면 묶기 — 정점 번호를 공유하고 같은 평면인 유리 삼각형끼리
        int[] parent = new int[triCount];
        for(int t = 0; t < triCount; t++)
        {
            parent[t] = t;
        }

        Dictionary<long, int> firstAt = new Dictionary<long, int>();
        for(int t = 0; t < triCount; t++)
        {
            if(removed[t] || region.GlassSlots.Contains(slotOf[t]) == false)
            {
                continue;
            }

            bool byPosition = region.MergeByPosition.Contains(slotOf[t]);
            for(int k = 0; k < 3; k++)
            {
                long v = byPosition ? PositionKey(pos[srcTri[t * 3 + k]]) : srcTri[t * 3 + k];
                if(firstAt.TryGetValue(v, out int other) == false)
                {
                    firstAt[v] = t;
                }
                else if(slotOf[other] == slotOf[t] && Vector3.Dot(faceN[other], faceN[t]) > 0.995f)
                {
                    Union(parent, other, t);
                }
            }
        }

        // 묶음마다 면 좌표틀(가로 u · 세로 v) · 최소값 · 크기
        Dictionary<int, (Vector3 U, Vector3 V, Vector2 Min, Vector2 Max)> faces = new Dictionary<int, (Vector3, Vector3, Vector2, Vector2)>();
        for(int t = 0; t < triCount; t++)
        {
            if(removed[t] || region.GlassSlots.Contains(slotOf[t]) == false)
            {
                continue;
            }

            int root = Find(parent, t);
            if(faces.TryGetValue(root, out var f) == false)
            {
                Vector3 n = faceN[root];
                Vector3 u = Mathf.Abs(n.y) > 0.95f ? Vector3.right : Vector3.Cross(n, Vector3.up).normalized;
                Vector3 v = Vector3.Cross(u, n).normalized;
                f = (u, v, new Vector2(float.MaxValue, float.MaxValue), new Vector2(float.MinValue, float.MinValue));
            }

            for(int k = 0; k < 3; k++)
            {
                Vector3 p = pos[srcTri[t * 3 + k]];
                Vector2 q = new Vector2(Vector3.Dot(p, f.U), Vector3.Dot(p, f.V));
                f.Min = Vector2.Min(f.Min, q);
                f.Max = Vector2.Max(f.Max, q);
            }

            faces[root] = f;
        }

        // 3) 새 메시 — 삼각형마다 정점 3개(면마다 UV 가 달라서 공유 안 함), 슬롯마다 서브메시
        List<string> slots = new List<string>();
        Dictionary<string, List<int>> trisOf = new Dictionary<string, List<int>>();
        List<Vector3> outPos = new List<Vector3>(triCount * 3);
        List<Vector3> outNrm = new List<Vector3>(triCount * 3);
        List<Vector2> outUv = new List<Vector2>(triCount * 3);
        List<Color> outColor = new List<Color>(triCount * 3);
        Vector3 front = Vector3.zero;
        int flippedTris = 0;
        for(int t = 0; t < triCount; t++)
        {
            if(removed[t])
            {
                continue;
            }

            flippedTris += flip[t] ? 1 : 0;
            string slot = slotOf[t];
            if(trisOf.TryGetValue(slot, out List<int> list) == false)
            {
                list = new List<int>();
                trisOf[slot] = list;
                slots.Add(slot);
            }

            bool glass = region.GlassSlots.Contains(slot);
            bool keepUv = region.KeepUvSlots.Contains(slot);
            (Vector3 U, Vector3 V, Vector2 Min, Vector2 Max) face = glass ? faces[Find(parent, t)] : default;
            Vector2 size = face.Max - face.Min;
            Color color = glass
                ? new Color(size.x / 16f, size.y / 16f, Hash(Find(parent, t)), 1f)
                : new Color(0f, 0f, 0f, 1f);
            Vector3 n = faceN[t];
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            for(int kk = 0; kk < 3; kk++)
            {
                int k = flip[t] ? 2 - kk : kk;   // 뒤집힌 삼각형은 정점 순서를 거꾸로 → 앞면이 노멀 쪽
                int i = srcTri[t * 3 + k];
                Vector3 p = pos[i];
                Vector2 uv;
                if(keepUv)
                {
                    uv = srcUv[i];
                }
                else if(glass)
                {
                    uv = new Vector2(Vector3.Dot(p, face.U), Vector3.Dot(p, face.V)) - face.Min;
                }
                else if(ay >= ax && ay >= az)
                {
                    uv = new Vector2(p.x, p.z);
                }
                else if(ax >= az)
                {
                    uv = new Vector2(p.z, p.y);
                }
                else
                {
                    uv = new Vector2(p.x, p.y);
                }

                list.Add(outPos.Count);
                outPos.Add(p);
                outNrm.Add(nrm[i]);
                outUv.Add(uv);
                outColor.Add(color);
            }

            if(region.FrontSlots.Contains(slot))
            {
                Vector3 area = Vector3.Cross(pos[srcTri[t * 3 + 1]] - pos[srcTri[t * 3]], pos[srcTri[t * 3 + 2]] - pos[srcTri[t * 3]]);
                front += new Vector3(n.x, 0f, n.z) * area.magnitude;
            }
        }

        // 무너짐: 잘린 벽 가장자리에 두께 띠 + 철근(LookDevRealBuildings.Ruin.cs)
        if(collapse != null)
        {
            bool[] glassTri = new bool[triCount];
            for(int t = 0; t < triCount; t++)
            {
                glassTri[t] = region.GlassSlots.Contains(slotOf[t]);
            }

            AddCutFaces(pos, srcTri, triCount, removed, body, glassTri, faceN, collapse.Seed, (slot, a, b, c, n) =>
            {
                if(trisOf.TryGetValue(slot, out List<int> list) == false)
                {
                    list = new List<int>();
                    trisOf[slot] = list;
                    slots.Add(slot);
                }

                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                foreach(Vector3 p in new[] { a, b, c })
                {
                    list.Add(outPos.Count);
                    outPos.Add(p);
                    outNrm.Add(n);
                    outUv.Add(ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                    outColor.Add(new Color(0f, 0f, 0f, 1f));
                }
            });
        }

        Mesh outMesh = new Mesh { name = Path.GetFileNameWithoutExtension(fbxPath) + (collapse != null ? $"_cut{collapse.Seed}" : "_real") };
        outMesh.indexFormat = outPos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        outMesh.SetVertices(outPos);
        outMesh.SetNormals(outNrm);
        outMesh.SetUVs(0, outUv);
        outMesh.SetColors(outColor);
        outMesh.subMeshCount = slots.Count;
        Material[] materials = new Material[slots.Count];
        for(int s = 0; s < slots.Count; s++)
        {
            outMesh.SetTriangles(trisOf[slots[s]], s);
            materials[s] = region.Slots.TryGetValue(slots[s], out Material m) ? m : region.Slots["default"];
        }

        outMesh.RecalculateTangents();
        outMesh.RecalculateBounds();
        Mesh saved = Save(outMesh, region.Name);
        return new Result
        {
            Mesh = saved,
            Materials = materials,
            Front = front.sqrMagnitude > 1e-6f ? front.normalized : region.FrontFallback,
            Faces = faces.Count,
            Flipped = flippedTris,
            Slots = slots.ToArray(),
            Removed = removedCount,
        };
    }

    // 변환 결과를 부모 아래에 놓기 — 정면이 face 방향을 보게 90° 단위로 돌리고, 정면 끝이 frontAt(그 방향 좌표)에 오게
    //  x = 왼쪽 끝 위치. 돌린 뒤 가로 폭을 돌려줌
    internal static float Place(Result result, Transform parent, string name, float x, float y, float frontAt, bool faceForward)
    {
        Vector3 want = faceForward ? Vector3.forward : Vector3.back;
        float yaw = Vector3.SignedAngle(result.Front, want, Vector3.up);
        yaw = Mathf.Round(yaw / 90f) * 90f;
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach(Vector3 v in result.Mesh.vertices)
        {
            Vector3 p = rot * v;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));   // 에디터 도구의 씬 구성
        go.transform.SetParent(parent, false);
        go.transform.localRotation = rot;
        float z = faceForward ? frontAt - max.z : frontAt - min.z;
        go.transform.localPosition = new Vector3(x - min.x, y, z);
        go.GetComponent<MeshFilter>().sharedMesh = result.Mesh;
        go.GetComponent<MeshRenderer>().sharedMaterials = result.Materials;
        return max.x - min.x;
    }

    static Mesh Save(Mesh mesh, string region)
    {
        string dir = $"{OutDir}/{region}";
        if(AssetDatabase.IsValidFolder(OutDir) == false)
        {
            AssetDatabase.CreateFolder("Assets/Map/World/Realistic", "Buildings");
        }

        if(AssetDatabase.IsValidFolder(dir) == false)
        {
            AssetDatabase.CreateFolder(OutDir, region);
        }

        // 기존 에셋에 CopySerialized 로 덮으면 CPU 값만 바뀌고 GPU 버퍼는 옛 메시가 남음 → 지우고 새로 만듦(세트는 매번 새로 세우므로 참조 끊김 없음)
        string path = $"{dir}/{mesh.name}.asset";
        if(AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static List<(float A, float B, string Name)> ReadBands(string path)
    {
        List<(float, float, string)> list = new List<(float, float, string)>();
        foreach(string line in File.ReadAllLines(path))
        {
            string[] cols = line.Split('\t');
            if(cols.Length >= 3)
            {
                list.Add((float.Parse(cols[0], System.Globalization.CultureInfo.InvariantCulture),
                          float.Parse(cols[1], System.Globalization.CultureInfo.InvariantCulture), cols[2]));
            }
        }

        return list;
    }

    static string BandAt(List<(float A, float B, string Name)> bands, float s)
    {
        foreach((float a, float b, string name) in bands)
        {
            if(s >= a && s < b)
            {
                return name;
            }
        }

        return null;
    }

    static int Find(int[] parent, int x)
    {
        while(parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }

        return x;
    }

    static void Union(int[] parent, int a, int b)
    {
        int ra = Find(parent, a), rb = Find(parent, b);
        if(ra != rb)
        {
            parent[Mathf.Max(ra, rb)] = Mathf.Min(ra, rb);
        }
    }

    // 위치 → 1 mm 격자 열쇠(음수 방지로 +1,000,000 mm 밀고 21비트씩). 맨 위 비트를 세워 정점 번호 열쇠와 안 겹치게
    static long PositionKey(Vector3 p)
    {
        long x = Mathf.RoundToInt(p.x * 1000f) + 1000000;
        long y = Mathf.RoundToInt(p.y * 1000f) + 1000000;
        long z = Mathf.RoundToInt(p.z * 1000f) + 1000000;
        return (1L << 62) | ((x & 0x1FFFFF) << 42) | ((y & 0x1FFFFF) << 21) | (z & 0x1FFFFF);
    }

    static float Hash(int x)
    {
        uint h = (uint)x * 2654435761u;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 0xFFFF) / 65535f;
    }
}
