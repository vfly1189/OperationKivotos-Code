using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Real_City 블록 → Field 임시 맵 (12-07)
//  · 유저 결정: 프리팹으로 굽기(12-05 FieldTest와 같은 임시 방식) · 건물마다 Box 콜라이더 · Real_City 조명 그대로 · 성능은 에디터 1차
//  · 순서: Real_City 의 Region_City 를 프리팹으로 저장 → 콜라이더 · 레이어 붙임(구경용 호시노 제거)
//          → Field 씬: BackStreetMap 끔(삭제 X) · 프리팹 배치 · NavMesh 굽기 · SpawnPoint_City 로 시작 자리 교체
//          → 조명: Field 의 LookRig 끄고 Real_City 의 LookRig 값을 복사한 LookRig_City + RenderSettings(하늘 · 환경광) 복사
//  · 콜라이더 규칙
//      바닥(차도 · 보도 · 연석 · 뒤 땅) = MeshCollider, 레이어 MapGround
//      건물(seoul_ · city_) = Box, 레이어 Buildings / 소품(가로등 · 벤치 …) = Box, 레이어 Wall
//      Box 바닥면 = 땅에서 2 m 아래에 있는 정점만으로 잡음(가로등 팔 · 간판 · 차양처럼 위로 튀어나온 부분이 길을 막지 않게), 높이 = 물체 전체
//      차선 · 횡단보도 · 얼룩 데칼 = 콜라이더 없음
//  · 되돌리기: Field 에서 Field_RealCity · LookRig_City · SpawnPoint_City 지우고, BackStreetMap · LookRig 켜고, FieldScene._spawnPoint = StartPoint
//  쉽게 말하면: 룩데브 동네 하나를 통째로 떠서 게임 필드에 '임시 맵'으로 끼워 넣는 도구
public static class FieldCityBlockBaker
{
    const string SourceScenePath = "Assets/Scenes/LookDev/Region/Real_City.unity";
    const string FieldScenePath = "Assets/Scenes/Field.unity";
    const string LookRigPrefab = "Assets/Scenes/LookDev/LookRig.prefab";
    const string OutDir = "Assets/Map/World/Kivotos/FieldTest";
    const string PrefabPath = OutDir + "/Field_RealCity.prefab";
    const string NavPath = OutDir + "/NavMesh-Field_RealCity.asset";
    const string MeshPath = OutDir + "/Field_RealCity_Meshes.asset";
    const string BlockName = "Field_RealCity";
    const float FootHeight = 2f;

    static readonly HashSet<string> GroundNames = new HashSet<string> { "Road_Main", "Road_Side", "Walk", "Curb", "Back" };
    static readonly HashSet<string> PropNames = new HashSet<string> { "Lamp", "Bollard", "Vending", "TrashBin", "Bench", "Planter", "UtilityBox", "SignPost" };

    [MenuItem("Kivotos/Map/World/Real_City → Field 임시 맵")]
    static void Menu()
    {
        Debug.Log(Bake());
    }

    public static string Bake()
    {
        int layerGround = LayerMask.NameToLayer("MapGround");
        int layerBuilding = LayerMask.NameToLayer("Buildings");
        int layerProp = LayerMask.NameToLayer("Wall");

        Scene active = SceneManager.GetActiveScene();
        Scene src = OpenAdditive(SourceScenePath, out bool srcWasOpen);
        Scene field = OpenAdditive(FieldScenePath, out bool fieldWasOpen);

        // ───────── 1. 프리팹 굽기 ─────────
        GameObject region = Find(src, "Region_City");
        Transform hoshino = region.transform.Find("Hoshino_InGame");
        Vector3 spawnPos = hoshino.position;
        Quaternion spawnRot = hoshino.rotation;

        // 바닥 · 차선 · 소품 메시는 Real_City 씬 안에만 있음(에셋 아님) → 프리팹으로 옮기면 비어 버림 → 에셋 파일 하나에 모아 저장
        if(AssetDatabase.LoadAssetAtPath<Object>(MeshPath) != null)
        {
            AssetDatabase.DeleteAsset(MeshPath);
        }

        Dictionary<Mesh, Mesh> saved = new Dictionary<Mesh, Mesh>();
        foreach(MeshFilter mf in region.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if(m == null || AssetDatabase.Contains(m))
            {
                continue;
            }

            if(!saved.TryGetValue(m, out Mesh copy))
            {
                copy = Object.Instantiate(m);
                copy.name = $"{m.name}_{saved.Count}";
                if(saved.Count == 0)
                {
                    AssetDatabase.CreateAsset(copy, MeshPath);
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(copy, MeshPath);
                }

                saved[m] = copy;
            }

            mf.sharedMesh = copy;
        }

        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(region, PrefabPath);
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        root.name = BlockName;
        Object.DestroyImmediate(root.transform.Find("Hoshino_InGame").gameObject);

        int ground = 0, buildings = 0, props = 0;
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string key = Regex.Replace(t.name, @"[\s_]*[\d\(\)]+$", "");
            if(GroundNames.Contains(key))
            {
                MeshFilter mf = t.GetComponent<MeshFilter>();
                if(mf == null)
                {
                    continue;
                }

                MeshCollider mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                t.gameObject.layer = layerGround;
                ground++;
            }
            else if(t.name.StartsWith("seoul_") || t.name.StartsWith("city_"))
            {
                if(AddFootBox(t))
                {
                    t.gameObject.layer = layerBuilding;
                    buildings++;
                }
            }
            else if(PropNames.Contains(key))
            {
                if(AddFootBox(t))
                {
                    t.gameObject.layer = layerProp;
                    props++;
                }
            }
        }

        NavMeshSurface surface = root.GetComponent<NavMeshSurface>();
        if(surface == null)
        {
            surface = root.AddComponent<NavMeshSurface>();
        }

        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = (1 << layerGround) | (1 << layerBuilding) | (1 << layerProp);
        surface.agentTypeID = 0;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        // ───────── 2. Field 배치 ─────────
        GameObject backStreet = Find(field, "BackStreetMap");
        if(backStreet != null)
        {
            backStreet.SetActive(false);
        }

        DestroyRoot(field, BlockName);
        GameObject block = (GameObject)PrefabUtility.InstantiatePrefab(prefab, field);
        block.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        NavMeshSurface placed = block.GetComponent<NavMeshSurface>();
        placed.navMeshData = null;
        placed.BuildNavMesh();
        if(AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null)
        {
            AssetDatabase.DeleteAsset(NavPath);
        }

        AssetDatabase.CreateAsset(placed.navMeshData, NavPath);
        placed.RemoveData();
        placed.navMeshData = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(NavPath);
        placed.AddData();
        UnityEngine.AI.NavMeshTriangulation tri = UnityEngine.AI.NavMesh.CalculateTriangulation();

        GameObject spawn = Find(field, "SpawnPoint_City") ?? NewRoot(field, "SpawnPoint_City");
        spawn.transform.SetPositionAndRotation(spawnPos, spawnRot);
        foreach(MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if(m.gameObject.scene != field || m.GetType().Name != "FieldScene")
            {
                continue;
            }

            SerializedObject so = new SerializedObject(m);
            so.FindProperty("_spawnPoint").objectReferenceValue = spawn.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────── 3. 조명 · 하늘 ─────────
        GameObject fieldRig = Find(field, "LookRig");
        if(fieldRig != null)
        {
            fieldRig.SetActive(false);
        }

        DestroyRoot(field, "LookRig_City");
        GameObject srcRig = Find(src, "LookRig");
        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LookRigPrefab), field);
        rig.name = "LookRig_City";
        CopyHierarchy(srcRig.transform, rig.transform);

        MethodInfo getRs = typeof(RenderSettings).GetMethod("GetRenderSettings", BindingFlags.NonPublic | BindingFlags.Static);
        SceneManager.SetActiveScene(src);
        Object srcRs = (Object)getRs.Invoke(null, null);
        SceneManager.SetActiveScene(field);
        Object dstRs = (Object)getRs.Invoke(null, null);
        EditorUtility.CopySerialized(srcRs, dstRs);
        SerializedObject rs = new SerializedObject(dstRs);
        Light sun = rig.GetComponentInChildren<Light>(true);
        rs.FindProperty("m_Sun").objectReferenceValue = sun;
        rs.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(field);
        EditorSceneManager.SaveScene(field);

        if(active.IsValid() && active.isLoaded)
        {
            SceneManager.SetActiveScene(active);
        }

        if(!srcWasOpen)
        {
            EditorSceneManager.CloseScene(src, true);
        }

        if(!fieldWasOpen)
        {
            EditorSceneManager.CloseScene(field, true);
        }

        AssetDatabase.SaveAssets();
        return $"[Field 임시 맵] {PrefabPath} · 바닥 콜라이더 {ground} · 건물 Box {buildings} · 소품 Box {props} · NavMesh 삼각형 {tri.indices.Length / 3} · 시작 {spawnPos}";
    }

    // 땅에서 FootHeight 아래 정점으로 바닥면, 높이는 물체 전체 — 위로 튀어나온 팔 · 간판이 길을 막지 않게
    static bool AddFootBox(Transform t)
    {
        bool has = false;
        Vector3 min = Vector3.zero, max = Vector3.zero;
        float top = float.MinValue, bottom = float.MaxValue;
        Matrix4x4 toLocal = t.worldToLocalMatrix;
        foreach(MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
        {
            if(mf.sharedMesh == null)
            {
                continue;
            }

            Matrix4x4 m = toLocal * mf.transform.localToWorldMatrix;
            Matrix4x4 w = mf.transform.localToWorldMatrix;
            foreach(Vector3 v in mf.sharedMesh.vertices)
            {
                Vector3 wv = w.MultiplyPoint3x4(v);
                Vector3 lv = m.MultiplyPoint3x4(v);
                top = Mathf.Max(top, lv.y);
                bottom = Mathf.Min(bottom, lv.y);
                if(wv.y > FootHeight)
                {
                    continue;
                }

                if(!has)
                {
                    min = max = lv;
                    has = true;
                }
                else
                {
                    min = Vector3.Min(min, lv);
                    max = Vector3.Max(max, lv);
                }
            }
        }

        if(!has)
        {
            return false;
        }

        BoxCollider box = t.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3((min.x + max.x) * 0.5f, (bottom + top) * 0.5f, (min.z + max.z) * 0.5f);
        box.size = new Vector3(max.x - min.x, top - bottom, max.z - min.z);
        return true;
    }

    // 같은 구조(LookRig 프리팹) 두 벌 사이에서 이름 경로가 같은 컴포넌트 값을 통째로 복사
    static void CopyHierarchy(Transform from, Transform to)
    {
        to.SetLocalPositionAndRotation(from.localPosition, from.localRotation);
        to.localScale = from.localScale;
        to.gameObject.SetActive(from.gameObject.activeSelf);
        foreach(Component c in from.GetComponents<Component>())
        {
            if(c is Transform)
            {
                continue;
            }

            Component d = to.GetComponent(c.GetType()) ?? to.gameObject.AddComponent(c.GetType());
            EditorUtility.CopySerialized(c, d);
        }

        foreach(Transform child in from)
        {
            Transform dst = to.Find(child.name);
            if(dst != null)
            {
                CopyHierarchy(child, dst);
            }
        }
    }

    static Scene OpenAdditive(string path, out bool wasOpen)
    {
        Scene s = SceneManager.GetSceneByPath(path);
        wasOpen = s.IsValid() && s.isLoaded;
        return wasOpen ? s : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    static GameObject Find(Scene s, string name)
    {
        foreach(GameObject g in s.GetRootGameObjects())
        {
            if(g.name == name)
            {
                return g;
            }
        }

        return null;
    }

    static void DestroyRoot(Scene s, string name)
    {
        GameObject g;
        while((g = Find(s, name)) != null)
        {
            Object.DestroyImmediate(g);
        }
    }

    static GameObject NewRoot(Scene s, string name)
    {
        GameObject g = new GameObject(name);
        SceneManager.MoveGameObjectToScene(g, s);
        return g;
    }
}
