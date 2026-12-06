using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 조각 데이터(원본) ↔ 편집 씬(결과).
//
//  데이터 → 씬 : 편집 범위의 배치를 @World/Chunk_x_z/"[Id] 프리팹" 으로 생성한다. 프리팹 연결은 유지한다.
//  씬 → 데이터 : 유니티 기본 도구(W/E)로 옮기거나 돌리면 그 결과를 데이터에 되쓴다 (y는 0, 회전은 Y축만 남김).
//               되쓰기는 Undo에 따로 기록하지 않는다. 대신 Undo/Redo가 일어나면 씬을 훑어서 데이터를 씬에 맞춘다
//               → Ctrl+Z로 오브젝트가 돌아가면 데이터도 따라 돌아간다.
//
// 에디터 전용 도구라 PrefabUtility.InstantiatePrefab · Undo.DestroyObjectImmediate를 직접 쓴다
// (오브젝트 풀 규칙은 게임 실행 중 대상. 여기서 만든 것은 굽기 전 편집용 결과물이다).
[InitializeOnLoad]
public static class WorldSceneSync
{
    const float Epsilon = 0.001f;
    static readonly HashSet<Transform> Pending = new HashSet<Transform>();
    static bool _flushQueued;

    static WorldSceneSync()
    {
        Undo.postprocessModifications += OnModifications;
        Undo.undoRedoPerformed += SyncAllFromScene;
    }

    // ───────────────────────── 데이터 → 씬 ─────────────────────────

    // 편집 범위 전부 다시: 조각 오브젝트를 지우고 보이는 배치를 전부 새로 놓는다.
    public static int RegenerateEdit(WorldRoot root)
    {
        if (root.World == null) return 0;
        foreach (Transform child in root.transform.Cast<Transform>().ToList())
        {
            if (child.name.StartsWith(WorldRoot.ChunkPrefix)) Undo.DestroyObjectImmediate(child.gameObject);
        }
        int count = 0;
        foreach ((WorldChunk chunk, WorldPlacement p) in WorldChunkStore.Visible(root.World, root.EditChunks()))
        {
            if (Place(root, chunk.Coord, p) != null) count++;
        }
        WorldSurfaceSync.RebuildAll(root);
        WorldLookSync.ApplyEditRegion(root);   // 켠 지역의 조명 · 색 분위기
        MarkDirty(root);
        return count;
    }

    // 배치 하나를 씬에 놓는다 (이미 있으면 지우고 새로). 놓을 조각 오브젝트 = 데이터상 자기 조각.
    public static GameObject Place(WorldRoot root, Vector2Int chunk, WorldPlacement p)
    {
        Remove(root, p.Id);
        if (p.Def == null || p.Def.Prefab == null) return null;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.Def.Prefab, ChunkParent(root, chunk));
        go.name = $"[{p.Id}] {p.Def.Prefab.name}";
        go.transform.SetPositionAndRotation(p.WorldPosition, p.Rotation);
        go.transform.localScale = Vector3.one * p.ScaleOrOne;
        Undo.RegisterCreatedObjectUndo(go, "배치");
        MarkDirty(root);
        return go;
    }

    public static void Remove(WorldRoot root, string id)
    {
        Transform t = Find(root, id);
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        MarkDirty(root);
    }

    public static Transform Find(WorldRoot root, string id)
    {
        string prefix = $"[{id}]";
        foreach (Transform chunk in root.transform)
        {
            if (!chunk.name.StartsWith(WorldRoot.ChunkPrefix)) continue;
            foreach (Transform child in chunk)
            {
                if (child.name.StartsWith(prefix)) return child;
            }
        }
        return null;
    }

    // 생성된 배치 오브젝트면 (루트, Id)를 돌려준다. 자식(메시 등)을 골라도 배치 오브젝트로 올라간다.
    public static bool TryGetPlacement(Transform t, out WorldRoot root, out Transform placed, out string id)
    {
        for (; t != null; t = t.parent)
        {
            Transform chunk = t.parent;
            if (chunk == null || chunk.parent == null || !chunk.name.StartsWith(WorldRoot.ChunkPrefix)) continue;
            root = chunk.parent.GetComponent<WorldRoot>();
            if (root == null || !t.name.StartsWith("[")) continue;
            int end = t.name.IndexOf(']');
            if (end <= 1) continue;
            placed = t;
            id = t.name.Substring(1, end - 1);
            return true;
        }
        root = null; placed = null; id = null;
        return false;
    }

    static Transform ChunkParent(WorldRoot root, Vector2Int chunk)
    {
        string name = WorldRoot.ChunkName(chunk);
        Transform t = root.transform.Find(name);
        if (t != null) return t;
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "조각 만들기");
        go.transform.SetParent(root.transform, false);
        return go.transform;
    }

    static void MarkDirty(WorldRoot root)
    {
        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
    }

    // ───────────────────────── 씬 → 데이터 ─────────────────────────

    // 기본 도구 · 인스펙터로 Transform이 바뀌면 여기로 온다. 끌고 있는 동안 계속 오므로 모았다가 한 번에 처리한다.
    static UndoPropertyModification[] OnModifications(UndoPropertyModification[] mods)
    {
        foreach (UndoPropertyModification mod in mods)
        {
            if (mod.currentValue?.target is Transform t && TryGetPlacement(t, out _, out Transform placed, out _) && placed == t)
            {
                Pending.Add(t);
            }
        }
        if (Pending.Count > 0 && !_flushQueued)
        {
            _flushQueued = true;
            EditorApplication.delayCall += Flush;   // 값이 실제로 들어간 뒤에 읽는다
        }
        return mods;
    }

    static void Flush()
    {
        _flushQueued = false;
        foreach (Transform t in Pending.ToList())
        {
            if (t != null) WriteBack(t);
        }
        Pending.Clear();
    }

    // Undo/Redo 뒤: 편집 씬에 떠 있는 배치를 전부 훑어 데이터를 씬에 맞춘다.
    static void SyncAllFromScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                WorldRoot root = go.GetComponent<WorldRoot>();
                if (root == null || root.World == null) continue;
                foreach (Transform chunk in root.transform)
                {
                    if (!chunk.name.StartsWith(WorldRoot.ChunkPrefix)) continue;
                    foreach (Transform child in chunk) WriteBack(child);
                }
            }
        }
    }

    // 오브젝트 위치 · 각도 · 높이 · 기울기 · 크기를 데이터에 되쓴다.
    // 크기는 같은 비율만 — x 배율을 대표로 쓰고 오브젝트도 그 비율로 맞춘다.
    public static void WriteBack(Transform t)
    {
        if (!TryGetPlacement(t, out WorldRoot root, out Transform placed, out string id) || placed != t) return;
        WorldPlacement p = WorldChunkStore.Find(root.World, id, out _);
        if (p == null) return;   // 데이터에 없는 오브젝트(지운 직후 등) — 다시 생성하면 사라진다

        Vector2 position = new Vector2(t.position.x, t.position.z);
        float yaw = Mathf.Repeat(t.eulerAngles.y, 360f);
        bool moved = (position - p.Position).sqrMagnitude > Epsilon * Epsilon || Mathf.Abs(Mathf.DeltaAngle(yaw, p.Yaw)) > Epsilon;
        List<Vector2Int> before = p.Covered.ToList();
        if (moved && !WorldChunkStore.Move(root.World, id, position, yaw, recordUndo: false))
        {
            position = p.Position;   // 월드 밖으로 끌었으면 원래 자리로
            yaw = p.Yaw;
        }
        else if (moved && p.Def is MapBlockDef)
        {
            WorldSurfaceSync.RebuildAround(root, before.Concat(p.Covered));   // 블록 바닥 아래는 땅을 비우므로
        }

        Vector3 e = t.eulerAngles;
        float height = t.position.y;
        Vector2 tilt = new Vector2(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.z));   // -180~180로
        float scale = Mathf.Max(0.01f, t.localScale.x);
        if (Mathf.Abs(height - p.Height) > Epsilon || (tilt - p.Tilt).sqrMagnitude > Epsilon * Epsilon || Mathf.Abs(scale - p.ScaleOrOne) > Epsilon)
        {
            WorldChunkStore.SetPose(root.World, id, height, tilt, scale, recordUndo: false);
        }

        Vector3 pos = new Vector3(position.x, p.Height, position.y);
        Quaternion rot = p.Rotation;
        if ((t.position - pos).sqrMagnitude > Epsilon * Epsilon || Quaternion.Angle(t.rotation, rot) > Epsilon)
        {
            t.SetPositionAndRotation(pos, rot);
        }
        if ((t.localScale - Vector3.one * p.ScaleOrOne).sqrMagnitude > Epsilon * Epsilon) t.localScale = Vector3.one * p.ScaleOrOne;
    }
}
