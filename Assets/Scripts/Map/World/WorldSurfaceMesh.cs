using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 조각 하나의 바닥 메시 만들기 — 칸마다 사각형 하나 + 종류가 바뀌는 변에 경계 띠.
//
//  · 메시 원점 = 조각 왼쪽 아래 모서리. 높이 0 (평평한 월드). 재질 하나(지역 도로 스타일의 아틀라스 재질).
//  · 칸 사각형 UV = 스타일이 고른 아틀라스 구역. 구역 한 장이 Cells×Cells칸을 덮고, 월드 칸 번호로 이어 붙이므로
//    조각 경계를 넘어도 무늬가 끊기지 않는다.
//  · 경계 띠: 칸의 네 변 중 이웃이 "더 낮은" 종류인 변에 띠를 깐다 (인도 > 차도 > 땅).
//    → 직선 · 모서리 · T · 십자 모양이 규칙 하나로 저절로 나온다. 안쪽 모서리(대각선만 다른 칸)는 작은 네모로 메운다.
//  · 결 방향: 차도 칸은 가로로 이어진 길이가 세로보다 길면 그림을 90° 눕힌다 (긁힌 자국 · 줄무늬가 길 방향을 따르게).
//  · 땅은 블록 바닥 아래 칸에 깔지 않는다 (같은 높이 두 면이 겹쳐 깜빡이는 것 방지).
//
// 에디터(편집 씬 미리보기)와 4단계 굽기가 같이 쓰려고 게임 코드 쪽에 둔다. 에디터 API를 쓰지 않는다.
public static class WorldSurfaceMesh
{
    public const int Margin = 8;   // 조각 밖으로 읽는 칸 수 (경계 띠 = 1, 결 방향 길이 재기 = 8)

    const float LiftEdgeZ = 0.005f;   // 남북 변 띠
    const float LiftEdgeX = 0.010f;   // 동서 변 띠 (모서리에서 남북 띠와 겹칠 때 깜빡이지 않게 높이를 다르게)
    const float LiftCorner = 0.015f;

    // 조각 둘레 Margin칸까지 담은 칸 배열. 조각 안 칸 좌표(-Margin ~ Cells-1+Margin)로 읽고 쓴다.
    public sealed class Grid
    {
        public readonly int Cells;
        public readonly bool[] NoGround;   // 조각 안 칸 중 땅을 깔지 않을 칸 (블록 바닥 아래)
        readonly WorldSurface[] _data;
        readonly int _size;

        public Grid(int cells)
        {
            Cells = cells;
            _size = cells + Margin * 2;
            _data = new WorldSurface[_size * _size];
            NoGround = new bool[cells * cells];
        }

        public WorldSurface this[int x, int z]
        {
            get
            {
                x += Margin; z += Margin;
                return x < 0 || z < 0 || x >= _size || z >= _size ? WorldSurface.Ground : _data[z * _size + x];
            }
            set
            {
                x += Margin; z += Margin;
                if (x >= 0 && z >= 0 && x < _size && z < _size) _data[z * _size + x] = value;
            }
        }
    }

    // 빈 메시면(그릴 칸이 없으면) false
    public static bool Build(Mesh mesh, Grid grid, float cell, Vector2Int chunk, RoadStyleDef style)
    {
        mesh.Clear();
        if (style == null || style.Material == null) return false;

        Builder b = new Builder(style);
        int n = grid.Cells;
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            WorldSurface s = grid[x, z];
            if (s == WorldSurface.Ground && grid.NoGround[z * n + x]) continue;
            int gx = chunk.x * n + x, gz = chunk.y * n + z;   // 월드 칸 번호
            float x0 = x * cell, z0 = z * cell;

            // ① 칸 바닥
            RoadTile tile = style.Tile(s);
            if (tile.IsSet)
            {
                bool across = s == WorldSurface.Road && Run(grid, x, z, 1, 0) > Run(grid, x, z, 0, 1);
                b.Cell(tile, x0, z0, cell, gx, gz, across);
            }
            if (s == WorldSurface.Ground || !style.Edge.IsSet) continue;

            // ② 경계 띠: 이웃이 더 낮은 종류인 변
            int p = (int)s;
            bool e = (int)grid[x + 1, z] < p, w = (int)grid[x - 1, z] < p;
            bool nn = (int)grid[x, z + 1] < p, so = (int)grid[x, z - 1] < p;
            if (e) b.Strip(x0, z0, cell, +1, 0, gz);
            if (w) b.Strip(x0, z0, cell, -1, 0, gz);
            if (nn) b.Strip(x0, z0, cell, 0, +1, gx);
            if (so) b.Strip(x0, z0, cell, 0, -1, gx);

            // ③ 안쪽 모서리: 양옆 변엔 띠가 없는데 대각선 이웃만 낮을 때
            for (int dx = -1; dx <= 1; dx += 2)
            for (int dz = -1; dz <= 1; dz += 2)
            {
                bool sideX = dx > 0 ? e : w, sideZ = dz > 0 ? nn : so;
                if (!sideX && !sideZ && (int)grid[x + dx, z + dz] < p) b.Corner(x0, z0, cell, dx, dz);
            }
        }
        return b.Apply(mesh);
    }

    // 섞는 바닥(MapGround)용: 칸마다 사각형, UV = 조각 안 위치(0~1) — 셰이더가 이 UV로 조각 마스크를 읽고,
    // 그림은 월드 좌표로 깐다. 블록 바닥 아래 칸은 건너뛴다.
    public static bool BuildBlend(Mesh mesh, Grid grid, float cell)
    {
        mesh.Clear();
        int n = grid.Cells;
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            if (grid[x, z] == WorldSurface.Ground && grid.NoGround[z * n + x]) continue;
            int i = verts.Count;
            verts.Add(new Vector3(x * cell, 0f, z * cell)); verts.Add(new Vector3(x * cell, 0f, (z + 1) * cell));
            verts.Add(new Vector3((x + 1) * cell, 0f, (z + 1) * cell)); verts.Add(new Vector3((x + 1) * cell, 0f, z * cell));
            uvs.Add(new Vector2((float)x / n, (float)z / n)); uvs.Add(new Vector2((float)x / n, (float)(z + 1) / n));
            uvs.Add(new Vector2((float)(x + 1) / n, (float)(z + 1) / n)); uvs.Add(new Vector2((float)(x + 1) / n, (float)z / n));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
        if (verts.Count == 0) return false;
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        Vector3[] normals = new Vector3[verts.Count];
        for (int k = 0; k < normals.Length; k++) normals[k] = Vector3.up;
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return true;
    }

    // (dx, dz) 방향으로 같은 차도가 몇 칸 이어지나 (양쪽 합, 최대 Margin씩)
    static int Run(Grid grid, int x, int z, int dx, int dz)
    {
        int count = 0;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            for (int i = 1; i <= Margin && grid[x + dx * i * sign, z + dz * i * sign] == WorldSurface.Road; i++) count++;
        }
        return count;
    }

    static int Mod(int v, int m) => ((v % m) + m) % m;

    // 정점 · UV를 모아 메시로 만든다
    sealed class Builder
    {
        readonly List<Vector3> _verts = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<int> _tris = new List<int>();
        readonly RoadStyleDef _style;
        readonly Vector2 _inset;            // UV 단위 안쪽 여백
        readonly Vector2 _scale, _offset;   // 재질 타일링 (UV를 거꾸로 맞춰 둔다)
        readonly bool _edgeAlongU;          // 경계 띠 그림의 긴 쪽이 가로(U)인가

        public Builder(RoadStyleDef style)
        {
            _style = style;
            Texture tex = style.Material.mainTexture;
            Vector2 size = tex != null ? new Vector2(tex.width, tex.height) : new Vector2(1024f, 1024f);
            _inset = new Vector2(style.InsetTexels / size.x, style.InsetTexels / size.y);
            _scale = style.Material.mainTextureScale;
            _offset = style.Material.mainTextureOffset;
            if (Mathf.Approximately(_scale.x, 0f)) _scale.x = 1f;
            if (Mathf.Approximately(_scale.y, 0f)) _scale.y = 1f;
            Rect edge = style.Edge.Uv;
            _edgeAlongU = edge.width * size.x >= edge.height * size.y;
        }

        Rect Shrink(Rect r) =>
            new Rect(r.x + _inset.x, r.y + _inset.y, Mathf.Max(0f, r.width - _inset.x * 2f), Mathf.Max(0f, r.height - _inset.y * 2f));

        // 아틀라스 UV → 메시 UV (셰이더가 타일링 · 오프셋을 곱하므로 미리 나눠 둔다)
        Vector2 Uv(Rect r, float u, float v) =>
            new Vector2((r.x + u * r.width - _offset.x) / _scale.x, (r.y + v * r.height - _offset.y) / _scale.y);

        public void Cell(RoadTile tile, float x0, float z0, float cell, int gx, int gz, bool across)
        {
            Rect r = Shrink(tile.Uv);
            int n = tile.Cells;
            int a = Mod(gx, n), c = Mod(gz, n);
            Vector2 UvAt(int fx, int fz) => across
                ? Uv(r, (c + fz) / (float)n, (a + fx) / (float)n)    // 눕힘: 가로(u) ← z, 세로(v) ← x
                : Uv(r, (a + fx) / (float)n, (c + fz) / (float)n);
            Quad(new Vector3(x0, 0f, z0), new Vector3(x0 + cell, 0f, z0), new Vector3(x0 + cell, 0f, z0 + cell), new Vector3(x0, 0f, z0 + cell),
                 UvAt(0, 0), UvAt(1, 0), UvAt(1, 1), UvAt(0, 1));
        }

        // 칸 안쪽, (dx, dz) 쪽 변을 따라 띠 하나. along = 변을 따라가는 월드 칸 번호 (반복 무늬 이어 붙이기)
        public void Strip(float x0, float z0, float cell, int dx, int dz, int along)
        {
            RoadEdge edge = _style.Edge;
            float w = Mathf.Min(edge.Width, cell);
            float lift = dx != 0 ? LiftEdgeX : LiftEdgeZ;
            int n = edge.Cells;
            float t0 = Mod(along, n) / (float)n, t1 = (Mod(along, n) + 1) / (float)n;   // 변 방향 구간

            // 네 꼭짓점: (변 시작, 경계) (변 끝, 경계) (변 끝, 안쪽) (변 시작, 안쪽)
            Vector3 p0, p1, p2, p3;
            if (dz != 0)
            {
                float zb = dz > 0 ? z0 + cell : z0, zi = dz > 0 ? zb - w : zb + w;
                p0 = new Vector3(x0, lift, zb); p1 = new Vector3(x0 + cell, lift, zb);
                p2 = new Vector3(x0 + cell, lift, zi); p3 = new Vector3(x0, lift, zi);
            }
            else
            {
                float xb = dx > 0 ? x0 + cell : x0, xi = dx > 0 ? xb - w : xb + w;
                p0 = new Vector3(xb, lift, z0); p1 = new Vector3(xb, lift, z0 + cell);
                p2 = new Vector3(xi, lift, z0 + cell); p3 = new Vector3(xi, lift, z0);
            }
            Quad(p0, p1, p2, p3, EdgeUv(t0, 0f), EdgeUv(t1, 0f), EdgeUv(t1, 1f), EdgeUv(t0, 1f));
        }

        // 안쪽 모서리 메우기: 띠 그림의 첫 부분을 w×w 네모로
        public void Corner(float x0, float z0, float cell, int dx, int dz)
        {
            RoadEdge edge = _style.Edge;
            float w = Mathf.Min(edge.Width, cell);
            float xb = dx > 0 ? x0 + cell : x0, zb = dz > 0 ? z0 + cell : z0;
            float xi = xb - dx * w, zi = zb - dz * w;
            float len = w / (cell * edge.Cells);   // 띠 그림에서 w만큼의 길이
            Quad(new Vector3(xb, LiftCorner, zb), new Vector3(xi, LiftCorner, zb), new Vector3(xi, LiftCorner, zi), new Vector3(xb, LiftCorner, zi),
                 EdgeUv(0f, 0f), EdgeUv(0f, 1f), EdgeUv(len, 1f), EdgeUv(len, 0f));
        }

        // along: 변을 따라 0~1 · across: 경계 0 → 안쪽 1
        Vector2 EdgeUv(float along, float across)
        {
            RoadEdge edge = _style.Edge;
            if (edge.Flip) across = 1f - across;
            Rect r = Shrink(edge.Uv);
            return _edgeAlongU ? Uv(r, along, across) : Uv(r, across, along);
        }

        // 꼭짓점 순서와 상관없이 위(+Y)를 보게 삼각형 방향을 맞춘다
        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            int i = _verts.Count;
            _verts.Add(p0); _verts.Add(p1); _verts.Add(p2); _verts.Add(p3);
            _uvs.Add(u0); _uvs.Add(u1); _uvs.Add(u2); _uvs.Add(u3);
            bool up = Vector3.Cross(p1 - p0, p2 - p0).y > 0f;   // 유니티는 위에서 봐서 시계 방향이 앞면
            if (up) { _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2); _tris.Add(i); _tris.Add(i + 2); _tris.Add(i + 3); }
            else { _tris.Add(i); _tris.Add(i + 2); _tris.Add(i + 1); _tris.Add(i); _tris.Add(i + 3); _tris.Add(i + 2); }
        }

        public bool Apply(Mesh mesh)
        {
            if (_verts.Count == 0) return false;
            mesh.indexFormat = _verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_verts);
            mesh.SetUVs(0, _uvs);
            Vector3[] normals = new Vector3[_verts.Count];
            for (int k = 0; k < normals.Length; k++) normals[k] = Vector3.up;
            mesh.SetNormals(normals);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            return true;
        }
    }
}
