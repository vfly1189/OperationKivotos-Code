using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// MapLayout(원본) → 씬(결과). MapLayoutRoot의 자식 "Generated" 아래를 레이아웃대로 맞춘다.
//
//  · 블록 인스턴스 이름 = "[배치 Id] 프리팹 이름" — 이름으로 배치와 짝을 맞춘다(따로 표시 컴포넌트를 붙이지 않음).
//  · 프리팹 연결을 유지한 인스턴스로 놓는다 → 블록을 다시 추출하면 맵에 바로 반영된다.
//  · 모든 생성 · 삭제는 Undo로 기록한다 → Ctrl+Z로 되돌릴 수 있다.
//
// 에디터 전용 도구라 PrefabUtility.InstantiatePrefab · Undo.DestroyObjectImmediate를 직접 쓴다.
// (오브젝트 풀 규칙은 게임 실행 중 대상. 여기서 놓은 블록은 씬에 저장되는 정적 지형이다.)
public static class MapLayoutGenerator
{
    // 전부 다시: 레이아웃에 없는 인스턴스는 지우고, 있는 배치는 전부 새로 놓는다.
    public static void RegenerateAll(MapLayoutRoot root)
    {
        MapLayout layout = root.Layout;
        if (layout == null) return;

        EnsureIds(layout);
        Transform parent = GeneratedParent(root);

        foreach (Transform child in parent.Cast<Transform>().ToList())
        {
            Undo.DestroyObjectImmediate(child.gameObject);
        }
        foreach (MapBlockPlacement p in layout.Blocks)
        {
            Place(root, parent, p);
        }
        MarkDirty(root);
    }

    // 배치 하나만 다시 — 블록 도구가 놓기 · 옮기기 · 돌리기 할 때 쓴다 (전부 다시는 블록이 많으면 느리다).
    public static void RegenerateBlock(MapLayoutRoot root, MapBlockPlacement p)
    {
        Transform parent = GeneratedParent(root);
        RemoveBlock(root, p.Id);
        Place(root, parent, p);
        MarkDirty(root);
    }

    public static void RemoveBlock(MapLayoutRoot root, string id)
    {
        Transform existing = Find(GeneratedParent(root), id);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        MarkDirty(root);
    }

    // 손으로 목록에 추가한 배치는 Id가 비어 있다 → 짧은 고유값을 채운다.
    public static void EnsureIds(MapLayout layout)
    {
        HashSet<string> used = new HashSet<string>();
        bool changed = false;
        foreach (MapBlockPlacement p in layout.Blocks)
        {
            if (string.IsNullOrEmpty(p.Id) || !used.Add(p.Id))   // 비었거나 중복(목록 복제 시)이면 새로
            {
                if (!changed) Undo.RecordObject(layout, "배치 Id 채우기");
                p.Id = NewId();
                used.Add(p.Id);
                changed = true;
            }
        }
        if (changed) EditorUtility.SetDirty(layout);
    }

    public static string NewId() => System.Guid.NewGuid().ToString("N").Substring(0, 8);

    // ───────────────────────── 내부 ─────────────────────────

    static void Place(MapLayoutRoot root, Transform parent, MapBlockPlacement p)
    {
        if (p.Block == null || p.Block.Prefab == null) return;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(p.Block.Prefab, parent);
        go.name = $"[{p.Id}] {p.Block.Prefab.name}";
        go.transform.localPosition = root.Layout.LocalCenter(p);
        go.transform.localRotation = MapLayout.LocalRotation(p);
        Undo.RegisterCreatedObjectUndo(go, "블록 생성");
    }

    static Transform Find(Transform parent, string id)
    {
        string prefix = $"[{id}]";
        foreach (Transform child in parent)
        {
            if (child.name.StartsWith(prefix)) return child;
        }
        return null;
    }

    static Transform GeneratedParent(MapLayoutRoot root)
    {
        Transform t = root.transform.Find(MapLayoutRoot.GeneratedName);
        if (t != null) return t;

        GameObject go = new GameObject(MapLayoutRoot.GeneratedName);
        Undo.RegisterCreatedObjectUndo(go, "Generated 만들기");
        go.transform.SetParent(root.transform, false);
        return go.transform;
    }

    static void MarkDirty(MapLayoutRoot root)
    {
        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
    }
}
