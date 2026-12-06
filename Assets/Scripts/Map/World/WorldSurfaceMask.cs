using UnityEngine;

// 조각 하나의 바닥 마스크 만들기 — 칸 데이터(땅 · 차도 · 인도)를 "경계까지의 거리" 그림으로 바꾼다.
//
//  왜 거리인가: 칸을 사각형으로 그리면 휜 길이 2유닛 계단으로 보인다. 경계까지의 부호 있는 거리(SDF)를
//  텍스처에 담으면, 셰이더가 텍셀 사이를 보간해도 경계가 매끈하게 이어지고, "경계에서 0.3유닛 안쪽에 선"
//  같은 것도 유닛 단위로 그릴 수 있다 (MapGroundBlend.hlsl).
//
//  만드는 순서 (채널마다)
//   1. 고운 격자(칸당 Fine 텍셀)에 칸 값을 찍는다 — 조각 + 둘레 Margin칸까지 (옆 조각과 이어지게)
//   2. 상자 흐림 두 번(≈가우스) → 0.5에서 다시 자른다 = 각진 모서리가 둥글어진다. smooth = 흐림 반지름(유닛)
//   3. 거리 변환(Felzenszwalb, 정확한 유클리드) 두 번: 바깥 → 안까지, 안 → 바깥까지 = 부호 있는 거리
//   4. 조각 부분만 칸당 Texels 텍셀로 줄여서 담는다. 값 = 0.5 + d / (2 · Range), 안쪽이 음수
//  R = 걷는 길(Road) · G = 포장(Road + Sidewalk) · B, A = 비움
//
// 에디터 미리보기와 나중의 굽기가 같이 쓰려고 게임 코드 쪽에 둔다.
public static class WorldSurfaceMask
{
    public const float Range = 4f;   // 담는 거리 범위 ±유닛 (MapGround 재질의 _MaskRange와 같아야 함)
    public const int Texels = 4;     // 결과: 칸당 텍셀 (2유닛 칸 → 0.5유닛/텍셀)
    const int Fine = 8;              // 계산: 칸당 텍셀 (0.25유닛)
    const int Margin = 6;            // 조각 밖으로 읽는 칸 (Range + 흐림보다 넓게, WorldSurfaceMesh.Margin 이하)

    public static Texture2D Build(Texture2D tex, WorldSurfaceMesh.Grid grid, float cell, float smooth)
    {
        int n = grid.Cells;
        int size = n * Texels;
        if (tex == null || tex.width != size)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
        }
        float[] path = Signed(grid, cell, smooth, s => s == WorldSurface.Road);
        float[] pave = Signed(grid, cell, smooth, s => s != WorldSurface.Ground);

        int big = (n + Margin * 2) * Fine, step = Fine / Texels;
        Color32[] px = new Color32[size * size];
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            // 결과 텍셀 하나 = 고운 텍셀 step×step 평균
            float a = 0f, b = 0f;
            int fx0 = Margin * Fine + x * step, fz0 = Margin * Fine + z * step;
            for (int dz = 0; dz < step; dz++)
            for (int dx = 0; dx < step; dx++)
            {
                int i = (fz0 + dz) * big + fx0 + dx;
                a += path[i]; b += pave[i];
            }
            a /= step * step; b /= step * step;
            px[z * size + x] = new Color32(Encode(a), Encode(b), 128, 255);
        }
        tex.SetPixels32(px);
        tex.Apply(false);
        return tex;
    }

    static byte Encode(float d) => (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + d / (2f * Range)) * 255f), 0, 255);

    // 조건을 만족하는 칸 = 안. 결과 = 고운 격자 텍셀마다 부호 있는 거리(유닛, 안쪽 음수)
    static float[] Signed(WorldSurfaceMesh.Grid grid, float cell, float smooth, System.Func<WorldSurface, bool> inside)
    {
        int n = grid.Cells;
        int big = (n + Margin * 2) * Fine;
        float[] f = new float[big * big];
        for (int z = 0; z < big; z++)
        for (int x = 0; x < big; x++)
        {
            int cx = Mathf.FloorToInt((float)x / Fine) - Margin, cz = Mathf.FloorToInt((float)z / Fine) - Margin;
            f[z * big + x] = inside(grid[cx, cz]) ? 1f : 0f;
        }

        // 각 둥글게: 흐린 뒤 반에서 자르기
        int r = Mathf.RoundToInt(smooth / cell * Fine * 0.5f);
        if (r > 0)
        {
            float[] tmp = new float[f.Length];
            for (int pass = 0; pass < 2; pass++) { Box(f, tmp, big, r, true); Box(tmp, f, big, r, false); }
            for (int i = 0; i < f.Length; i++) f[i] = f[i] >= 0.5f ? 1f : 0f;
        }

        // 바깥 텍셀 → 가장 가까운 안 텍셀까지, 안 텍셀 → 가장 가까운 바깥까지 (텍셀 단위 제곱 거리)
        float[] toIn = Edt(f, big, 1f), toOut = Edt(f, big, 0f);
        float unit = cell / Fine;
        float[] d = new float[f.Length];
        for (int i = 0; i < f.Length; i++)
        {
            d[i] = f[i] > 0.5f
                ? -(Mathf.Sqrt(toOut[i]) - 0.5f) * unit   // 경계는 텍셀 사이 = 0.5텍셀 빼기
                : (Mathf.Sqrt(toIn[i]) - 0.5f) * unit;
        }
        return d;
    }

    // 가로(horizontal) 또는 세로 상자 흐림
    static void Box(float[] src, float[] dst, int size, int r, bool horizontal)
    {
        float inv = 1f / (r * 2 + 1);
        for (int a = 0; a < size; a++)
        {
            float sum = 0f;
            for (int k = -r; k <= r; k++) sum += src[Index(a, Mathf.Clamp(k, 0, size - 1), size, horizontal)];
            for (int b = 0; b < size; b++)
            {
                dst[Index(a, b, size, horizontal)] = sum * inv;
                int add = Mathf.Min(b + r + 1, size - 1), rem = Mathf.Max(b - r, 0);
                sum += src[Index(a, add, size, horizontal)] - src[Index(a, rem, size, horizontal)];
            }
        }
    }

    static int Index(int line, int along, int size, bool horizontal) => horizontal ? line * size + along : along * size + line;

    // 정확한 유클리드 거리 변환 (Felzenszwalb & Huttenlocher 2012) — 값이 target인 텍셀까지의 제곱 거리
    static float[] Edt(float[] f, int size, float target)
    {
        const float Inf = 1e12f;
        float[] g = new float[f.Length];
        for (int i = 0; i < f.Length; i++) g[i] = Mathf.Approximately(f[i], target) ? 0f : Inf;
        float[] line = new float[size], outLine = new float[size], zz = new float[size + 1];
        int[] v = new int[size];
        for (int pass = 0; pass < 2; pass++)
        {
            bool horizontal = pass == 1;
            for (int a = 0; a < size; a++)
            {
                for (int b = 0; b < size; b++) line[b] = g[Index(a, b, size, horizontal)];
                Edt1D(line, outLine, v, zz, size);
                for (int b = 0; b < size; b++) g[Index(a, b, size, horizontal)] = outLine[b];
            }
        }
        return g;
    }

    static void Edt1D(float[] f, float[] d, int[] v, float[] z, int n)
    {
        int k = 0;
        v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
        for (int q = 1; q < n; q++)
        {
            float s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
            while (s <= z[k])
            {
                k--;
                s = ((f[q] + q * q) - (f[v[k]] + v[k] * v[k])) / (2f * q - 2f * v[k]);
            }
            k++; v[k] = q; z[k] = s; z[k + 1] = float.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++)
        {
            while (z[k + 1] < q) k++;
            float dq = q - v[k];
            d[q] = dq * dq + f[v[k]];
        }
    }
}
