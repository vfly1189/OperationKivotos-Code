using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 조각 데이터의 칠한 칸 → 편집 씬 바닥 메시 (미리보기).
//
//  · 씬 맨 위 "@WorldSurface" 아래 조각마다 "Surface_x_z" (메시 + 재질). 이 오브젝트와 메시는 씬에 저장하지 않는다
//    → 씬 파일이 커지지 않고, 씬을 열 때 · 스크립트를 다시 읽을 때 · Undo 뒤에 데이터에서 다시 만든다.
//    저장용 메시 에셋은 4단계 조각 굽기에서 만든다.
//  · 고르기 막음: 바닥을 클릭해도 바닥이 아니라 위의 건물이 잡히게.
//
// 에디터 전용 미리보기라 new GameObject · DestroyImmediate를 직접 쓴다 (오브젝트 풀 규칙은 게임 실행 중 대상).
[InitializeOnLoad]
public static class WorldSurfaceSync
{
    public const string RootName = "@WorldSurface";
    const string Prefix = "Surface_";

    static WorldSurfaceSync()
    {
        EditorSceneManager.sceneOpened += (scene, _) => RebuildScene(scene);
        EditorSceneManager.sceneClosing += (scene, _) => ClearScene(scene);
        Undo.undoRedoPerformed += RebuildOpenScenes;
        EditorApplication.delayCall += RebuildOpenScenes;   // 스크립트 다시 읽은 뒤 (메시가 남아 있어도 데이터 기준으로 새로)
    }

    // ───────────────────────── 다시 만들기 ─────────────────────────

    // 열린 씬의 월드 바닥을 전부 새로 (Undo 뒤 · 스타일을 고친 뒤)
    public static void RebuildOpenScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++) RebuildScene(SceneManager.GetSceneAt(i));
    }

    static void RebuildScene(Scene scene)
    {
        if (!scene.isLoaded) return;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            WorldRoot root = go.GetComponent<WorldRoot>();
            if (root != null) RebuildAll(root);
        }
    }

    // 편집 범위 조각을 전부 새로. 범위 밖 조각 바닥은 지운다.
    public static void RebuildAll(WorldRoot root)
    {
        if (root.World == null) return;
        HashSet<Vector2Int> chunks = root.EditChunks();
        Transform parent = Root(root, create: chunks.Count > 0);
        if (parent == null) return;
        foreach (Transform child in parent.Cast<Transform>().ToList())
        {
            if (!TryParse(child.name, out Vector2Int c) || !chunks.Contains(c)) Destroy(child.gameObject);
        }
        foreach (Vector2Int c in chunks) Rebuild(root, c);
    }

    // 몇 조각만 새로 (칠하기 · 블록 옮기기 뒤). 경계 띠가 옆 조각 칸을 보므로 바로 옆 조각도 같이.
    public static void RebuildAround(WorldRoot root, IEnumerable<Vector2Int> chunks)
    {
        if (root == null || root.World == null) return;
        HashSet<Vector2Int> edit = root.EditChunks();
        HashSet<Vector2Int> todo = new HashSet<Vector2Int>();
        foreach (Vector2Int c in chunks)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                Vector2Int n = new Vector2Int(c.x + dx, c.y + dz);
                if (edit.Contains(n)) todo.Add(n);
            }
        }
        foreach (Vector2Int c in todo) Rebuild(root, c);
    }

    // 정해 준 조각만 새로 (칠하기가 어느 조각을 다시 만들지 직접 고른다). 편집 범위 밖은 건너뛴다.
    public static void RebuildChunks(WorldRoot root, IEnumerable<Vector2Int> chunks)
    {
        HashSet<Vector2Int> edit = root.EditChunks();
        foreach (Vector2Int c in chunks)
        {
            if (edit.Contains(c)) Rebuild(root, c);
        }
    }

    public static void Rebuild(WorldRoot root, Vector2Int chunk)
    {
        WorldDef world = root.World;
        RoadStyleDef style = world.RoadStyleOf(chunk);
        Transform parent = Root(root, create: true);
        Transform t = parent.Find(Name(chunk));

        WorldSurfaceMesh.Grid grid = ReadGrid(world, chunk);
        Mesh mesh = t != null ? t.GetComponent<MeshFilter>().sharedMesh : null;
        if (mesh == null) mesh = new Mesh { name = Name(chunk), hideFlags = HideFlags.DontSave };
        bool blend = style != null && style.GroundMaterial != null;
        bool built = blend ? WorldSurfaceMesh.BuildBlend(mesh, grid, world.CellSize)
                           : WorldSurfaceMesh.Build(mesh, grid, world.CellSize, chunk, style);
        if (!built)
        {
            if (t != null) Destroy(t.gameObject);
            else Object.DestroyImmediate(mesh);
            return;
        }

        if (t == null)
        {
            GameObject go = new GameObject(Name(chunk), typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
            t = go.transform;
            t.SetParent(parent, false);
            SceneVisibilityManager.instance.DisablePicking(go, false);
        }
        Rect r = world.ChunkRect(chunk);
        t.localPosition = new Vector3(r.x, 0f, r.y);
        t.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = t.GetComponent<MeshRenderer>();
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mr.GetPropertyBlock(mpb);
        Texture2D oldMask = mpb.GetTexture(MaskId) as Texture2D;
        if (blend)
        {
            // 섞는 바닥: 재질은 지역 공용, 조각마다 다른 거리 마스크만 속성 블록으로
            // 구운 그림 마스크(SurfaceArt)가 있으면 그걸, 없으면 칸에서 만든다. 만든 것(DontSave)만 재사용 · 삭제한다
            Texture2D generated = oldMask != null && oldMask.hideFlags == HideFlags.DontSave ? oldMask : null;
            WorldChunk data = WorldChunkStore.Get(world, chunk, false);
            Texture2D mask = data != null ? data.SurfaceArt : null;
            if (mask != null) { if (generated != null) Object.DestroyImmediate(generated); }
            else { mask = WorldSurfaceMask.Build(generated, grid, world.CellSize, style.Smooth); mask.name = Name(chunk); }
            mr.sharedMaterial = style.GroundMaterial;
            mpb.SetTexture(MaskId, mask);
            mr.SetPropertyBlock(mpb);
        }
        else
        {
            if (oldMask != null && oldMask.hideFlags == HideFlags.DontSave) Object.DestroyImmediate(oldMask);
            mr.SetPropertyBlock(null);
            mr.sharedMaterial = style.Material;
        }
    }

    static readonly int MaskId = Shader.PropertyToID("_SurfaceMask");

    // 조각 + 둘레 Margin칸을 칸 배열로 읽는다. 블록 바닥 아래 칸은 땅을 깔지 않게 표시한다.
    static WorldSurfaceMesh.Grid ReadGrid(WorldDef world, Vector2Int chunk)
    {
        int n = world.ChunkCells;
        WorldSurfaceMesh.Grid grid = new WorldSurfaceMesh.Grid(n);
        int m = WorldSurfaceMesh.Margin;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            WorldChunk c = WorldChunkStore.Get(world, new Vector2Int(chunk.x + dx, chunk.y + dz), create: false);
            if (c == null || !c.HasSurface) continue;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int lx = dx * n + x, lz = dz * n + z;   // 이 조각 기준 칸 좌표
                if (lx < -m || lz < -m || lx >= n + m || lz >= n + m) continue;
                grid[lx, lz] = c.GetSurface(x, z);
            }
        }

        // 블록 바닥 아래 = 칸 가운데가 블록 바닥 사각형 안
        Vector2[] corners = new Vector2[4];
        float cell = world.CellSize;
        Rect rect = world.ChunkRect(chunk);
        foreach ((WorldChunk _, WorldPlacement p) in WorldChunkStore.Visible(world, new HashSet<Vector2Int> { chunk }))
        {
            if (p.Def is not MapBlockDef) continue;
            WorldPlacement.Corners(p.Position, p.Yaw, p.Def.Footprint, corners);
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                Vector2 center = new Vector2(rect.x + (x + 0.5f) * cell, rect.y + (z + 0.5f) * cell);
                if (Inside(corners, center)) grid.NoGround[z * n + x] = true;
            }
        }
        return grid;
    }

    // 볼록 사각형 안인가 (네 변 모두 같은 쪽)
    static bool Inside(Vector2[] q, Vector2 p)
    {
        int sign = 0;
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = q[i], b = q[(i + 1) % 4];
            float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            int s = cross > 0f ? 1 : cross < 0f ? -1 : 0;
            if (s == 0) continue;
            if (sign == 0) sign = s;
            else if (s != sign) return false;
        }
        return true;
    }

    // ───────────────────────── 오브젝트 도우미 ─────────────────────────

    static Transform Root(WorldRoot root, bool create)
    {
        Scene scene = root.gameObject.scene;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == RootName) return go.transform;
        }
        if (!create) return null;
        GameObject r = new GameObject(RootName) { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(r, scene);
        SceneVisibilityManager.instance.DisablePicking(r, true);
        return r.transform;
    }

    static void ClearScene(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == RootName) Destroy(go);
        }
    }

    // 메시도 같이 지운다 (저장 안 하는 메시는 씬이 닫혀도 저절로 안 지워진다)
    static void Destroy(GameObject go)
    {
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
        }
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))   // 저장 안 하는 마스크 텍스처도
        {
            mr.GetPropertyBlock(mpb);
            if (mpb.GetTexture(MaskId) is Texture2D t && t.hideFlags == HideFlags.DontSave) Object.DestroyImmediate(t);
        }
        Object.DestroyImmediate(go);
    }

    static string Name(Vector2Int c) => $"{Prefix}{c.x:00}_{c.y:00}";

    static bool TryParse(string name, out Vector2Int c)
    {
        c = default;
        if (!name.StartsWith(Prefix)) return false;
        string[] parts = name.Substring(Prefix.Length).Split('_');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int z)) return false;
        c = new Vector2Int(x, z);
        return true;
    }
}
