using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// 거리 세트 꾸미기 (12-06) — 1층 · 보도 디테일: 벽 부품 + 데칼
//  · 벽 부품(실외기 · 배관 · 돌출 간판 · 계량기 · 벽등)은 길에서 건물 쪽으로 레이캐스트해 '진짜 벽면'을 찾아 붙임
//      후보 자리 = 부품 크기 네 모서리 + 가운데가 모두 같은 깊이(±6 cm)의 불투명 벽(유리 · 경사면 아님)일 때만
//  · 데칼(URP DecalProjector, 화면 공간) = 물자국(실외기 밑 · 창턱 밑) · 바닥 얼룩 · 껌 자국 · 기름 자국 · 맨홀
//  · 건물에 잠깐 MeshCollider 를 붙였다가 끝나면 뗌(레이캐스트용)
//  쉽게 말하면: 건물 정면을 손으로 더듬어 평평한 벽을 찾고, 그 자리에 실외기 · 간판을 달고 물때를 칠하는 도구
internal static class LookDevRealDressing
{
    const string DecalDir = "Assets/Map/World/Realistic/Decals";
    const float Curb = 0.15f;

    static Transform _set;
    static readonly List<MeshCollider> _colliders = new List<MeshCollider>();
    static readonly Dictionary<string, Material> _decals = new Dictionary<string, Material>();
    static System.Random _rnd;
    static int _count;

    struct Hit
    {
        public bool Ok;        // 불투명 · 길 쪽을 보는 세운 벽
        public bool Glass;
        public bool Facing;    // 길 쪽을 보는 세운 면(유리 포함)
        public Vector3 Point;  // 세트 공간(실제 m)
        public Vector3 Normal;
    }

    // 지역마다 다른 꾸밈 규칙
    internal sealed class Style
    {
        public float[] AcHeights = { 2.9f, 6.2f, 9.6f };   // 실외기 높이 후보(m)
        public float SignY = 3.3f, SignW = 0.2f, SignH = 1.8f;
        public bool SignModern = true;                     // 세로 상자 간판 · false = 쇠 팔 매단 판
        public bool SignOnGlass = true;                    // 커튼월 프레임에도 간판
        public bool WallParts = true;                      // 간판 · 실외기 · 계량기 · 벽등(학교처럼 큰 공공 건물은 끔)
        public bool WallLamps;
        public bool Downpipes;
        public float[] Manholes = { -30f, 4f, 38f };
        public float ManholeZ = 8.2f;
        public int Stains = 16, Spots = 8, Oil = 10;
        public float LeakChance = 0.22f;                   // 창턱 밑 물자국 비율
        public float SootChance;                           // 창 위 그을음 비율(파괴된 도시)
        public int Cracks;                                 // 바닥 금
        public int Scorches;                               // 바닥 탄 자국
        public int SandPatches;                            // 길 위 흩날린 모래(아비도스)
    }

    internal static readonly Style Millennium = new Style();
    internal static readonly Style Gehenna = new Style
    {
        AcHeights = new[] { 3.7f, 6.6f }, SignY = 2.95f, SignW = 0.2f, SignH = 0.5f, SignModern = false, SignOnGlass = false,
        WallLamps = true, Downpipes = true, Manholes = new[] { -18f, 26f }, ManholeZ = 10f,
    };
    internal static readonly Style School = new Style
    {
        WallParts = false, Manholes = new[] { -18f, 26f }, ManholeZ = 10f, Stains = 6, Spots = 3, Oil = 2, LeakChance = 0.12f,
    };

    // rows: (정면 방향 +1 = 앞줄(+z 를 봄) · −1 = 건너편 줄)
    internal static int Dress(Transform set, LookDevRealKit kit, LookDevRealKit.Palette p, Style style, int seed)
    {
        _set = set;
        _rnd = new System.Random(seed);
        _count = 0;
        PrepareDecals();
        AddColliders();
        try
        {
            foreach(int side in new[] { 1, -1 })
            {
                WallParts(kit, p, style, side);
                SillLeaks(side, style.LeakChance);
                if(style.SootChance > 0f)
                {
                    Soot(side, style.SootChance);
                }
            }

            GroundDecals(style);
        }
        finally
        {
            foreach(MeshCollider c in _colliders)
            {
                Object.DestroyImmediate(c);   // 에디터 도구 — 레이캐스트용 임시 충돌체 제거
            }

            _colliders.Clear();
        }

        return _count;
    }

    // ───────── 벽 부품 ─────────
    static void WallParts(LookDevRealKit kit, LookDevRealKit.Palette p, Style style, int side)
    {
        if(style.WallParts == false)
        {
            if(style.Downpipes)
            {
                Downpipes(kit, p, side);
            }

            return;
        }

        float[] acHeights = style.AcHeights;
        List<float> taken = new List<float>();
        for(float x = -48f; x < 62f; x += 0.6f)
        {
            double roll = _rnd.NextDouble();
            if(roll < 0.07)
            {
                TryPlace(x, style.SignY, style.SignW, style.SignH, side, taken, 3f,
                    (at, yaw) => kit.BladeSign(p, _set, at, yaw, style.SignModern), style.SignOnGlass);
            }
            else if(roll < 0.13)
            {
                float y = acHeights[_rnd.Next(acHeights.Length)];
                if(TryPlace(x, y, 0.9f, 0.6f, side, taken, 1.4f, (at, yaw) => kit.AcUnit(p, _set, at, yaw)) is Hit h && h.Ok && _rnd.NextDouble() < 0.8)
                {
                    WallDecal("leak", h, new Vector2(1.1f, 1.8f), -1.75f);
                }
            }
            else if(roll < 0.16)
            {
                TryPlace(x, 1.0f, 0.4f, 0.55f, side, taken, 1.2f, (at, yaw) => kit.MeterBox(p, _set, at, yaw));
            }
            else if(style.WallLamps && roll < 0.2)
            {
                TryPlace(x, 2.55f, 0.3f, 0.4f, side, taken, 2.5f, (at, yaw) => kit.WallLamp(p, _set, at, yaw));
            }
        }

        if(style.Downpipes)
        {
            Downpipes(kit, p, side);
        }
    }

    // 자리 (x, y) 근처(좌우 ±0.9 m)에서 w × h 부품이 들어가는 첫 자리에 놓고 그 벽 정보를 돌려줌
    //  taken = 이미 놓은 x(간격 gap 안이면 건너뜀) · glass = 유리 면(커튼월 프레임)에도 달 수 있는 부품
    static Hit? TryPlace(float x0, float y, float w, float h, int side, List<float> taken, float gap, System.Func<Vector3, float, GameObject> make, bool glass = false)
    {
        foreach(float dx in new[] { 0f, 0.3f, -0.3f, 0.6f, -0.6f, 0.9f, -0.9f })
        {
            float x = x0 + dx;
            if(Fits(x, y, w, h, side, taken, gap, glass, out Hit c))
            {
                Vector3 at = new Vector3(c.Point.x, y, c.Point.z) + c.Normal * 0.005f;
                make(at, Mathf.Atan2(c.Normal.x, c.Normal.z) * Mathf.Rad2Deg);
                taken.Add(x);
                _count++;
                c.Point = at;
                return c;
            }
        }

        return null;
    }

    // 네 모서리 + 가운데가 모두 길 쪽을 보는 벽이고 깊이 차이 15 cm 안(들보 · 몰딩 정도는 받침 쇠가 메움)
    static bool Fits(float x, float y, float w, float h, int side, List<float> taken, float gap, bool glass, out Hit c)
    {
        c = default;
        foreach(float t in taken)
        {
            if(Mathf.Abs(t - x) < gap)
            {
                return false;
            }
        }

        c = Probe(x, y + h * 0.5f, side);
        if(Usable(c, glass) == false)
        {
            return false;
        }

        foreach(Vector2 o in new[] { new Vector2(-w, 0f), new Vector2(w, 0f), new Vector2(-w, h), new Vector2(w, h) })
        {
            Hit k = Probe(x + o.x * 0.5f, y + o.y, side);
            if(Usable(k, glass) == false || Mathf.Abs(Vector3.Dot(k.Point - c.Point, c.Normal)) > 0.15f)
            {
                return false;
            }
        }

        return true;
    }

    static bool Usable(Hit k, bool glass)
    {
        return k.Ok || (glass && k.Glass && k.Facing);
    }


    // 건물 모서리마다 세로 배관 — 아래에서 0.5 m 씩 올라가며 같은 벽면이 이어지는 높이까지
    static void Downpipes(LookDevRealKit kit, LookDevRealKit.Palette p, int side)
    {
        foreach(MeshCollider col in _colliders)
        {
            Bounds b = col.GetComponent<MeshRenderer>().bounds;
            Vector3 min = _set.InverseTransformPoint(b.min);
            Vector3 max = _set.InverseTransformPoint(b.max);
            bool front = (min.z + max.z) * 0.5f < 10f;
            if(front != (side == 1) || _rnd.NextDouble() < 0.35)
            {
                continue;
            }

            float x = _rnd.NextDouble() < 0.5 ? min.x + 0.3f : max.x - 0.3f;
            Hit start = Probe(x, Curb + 0.4f, side);
            if(start.Ok == false)
            {
                continue;
            }

            float top = Curb + 0.4f;
            for(float y = top + 0.5f; y < 16f; y += 0.5f)
            {
                Hit k = Probe(x, y, side);
                if(k.Ok == false || Mathf.Abs(Vector3.Dot(k.Point - start.Point, start.Normal)) > 0.12f)
                {
                    break;
                }

                top = y;
            }

            if(top - Curb > 2.5f)
            {
                Vector3 at = new Vector3(start.Point.x, Curb, start.Point.z) + start.Normal * 0.005f;
                kit.Downpipe(p, _set, at, Mathf.Atan2(start.Normal.x, start.Normal.z) * Mathf.Rad2Deg, top - Curb);
                _count++;
            }
        }
    }

    // 창턱 밑 물자국 — 유리 바로 아래가 벽이면(=창턱) 일부 창에 흘러내린 자국
    static void SillLeaks(int side, float chance)
    {
        float lastX = -999f;
        for(float x = -48f; x < 62f; x += 0.45f)
        {
            if(x - lastX < 1.6f)
            {
                continue;
            }

            for(float y = 2.2f; y < 15f; y += 0.3f)
            {
                Hit g = Probe(x, y, side);
                if(g.Glass == false)
                {
                    continue;
                }

                Hit below = Probe(x, y - 0.3f, side);
                if(below.Ok && _rnd.NextDouble() < chance)
                {
                    WallDecal("leak", below, new Vector2(0.9f, 1.4f), -1.3f);
                    lastX = x;
                    break;
                }
            }
        }
    }

    // 창 위 그을음(파괴된 도시) — 유리 면을 찾으면 그 창 윗변까지 올라가서, 윗변 바로 위 벽에 위로 번진 그을음
    static void Soot(int side, float chance)
    {
        float lastX = -999f;
        for(float x = -48f; x < 62f; x += 0.5f)
        {
            if(x - lastX < 1.4f)
            {
                continue;
            }

            for(float y = 0.6f; y < 40f; y += 0.35f)
            {
                Hit g = Probe(x, y, side);
                if(g.Glass == false || _rnd.NextDouble() > chance)
                {
                    continue;
                }

                float top = y;
                while(top < y + 4f && Probe(x, top + 0.1f, side).Glass)
                {
                    top += 0.1f;
                }

                Hit above = Probe(x, top + 0.25f, side);
                if(above.Ok)
                {
                    float w = Rand(1.3f, 2.2f);
                    float h = Rand(1.6f, 3.2f);
                    Vector3 at = new Vector3(above.Point.x, top + h * 0.5f - 0.05f, above.Point.z) + above.Normal * 0.15f;
                    Decal("soot", at, Quaternion.LookRotation(-above.Normal, Vector3.up), new Vector3(w, h, 0.5f), Rand(0.7f, 1f));
                    lastX = x;
                    break;
                }

                y = top + 1.5f;   // 이 창은 건너뜀 — 위층 창으로
            }
        }
    }

    // ───────── 레이캐스트 ─────────
    static Hit Probe(float x, float y, int side)
    {
        Vector3 originLocal = new Vector3(x, y, side == 1 ? 4.6f : 15.4f);
        Vector3 dirLocal = side == 1 ? Vector3.back : Vector3.forward;
        Vector3 origin = _set.TransformPoint(originLocal);
        Vector3 dir = _set.TransformDirection(dirLocal).normalized;
        float best = float.MaxValue;
        RaycastHit hit = default;
        foreach(RaycastHit h in Physics.RaycastAll(origin, dir, 40f))
        {
            if(h.collider is MeshCollider mc && _colliders.Contains(mc) && h.distance < best)
            {
                best = h.distance;
                hit = h;
            }
        }

        Hit r = new Hit();
        if(best == float.MaxValue)
        {
            return r;
        }

        r.Point = _set.InverseTransformPoint(hit.point);
        r.Normal = _set.InverseTransformDirection(hit.normal).normalized;
        Material m = MaterialAt((MeshCollider)hit.collider, hit.triangleIndex);
        r.Glass = m != null && m.shader.name == "Kivotos/MapGlass";
        r.Facing = Vector3.Dot(r.Normal, -dirLocal) > 0.9f;
        r.Ok = r.Glass == false && r.Facing;
        return r;
    }

    static Material MaterialAt(MeshCollider col, int triangle)
    {
        Mesh mesh = col.sharedMesh;
        int index = triangle * 3;
        Material[] mats = col.GetComponent<MeshRenderer>().sharedMaterials;
        for(int s = 0; s < mesh.subMeshCount; s++)
        {
            UnityEngine.Rendering.SubMeshDescriptor d = mesh.GetSubMesh(s);
            if(index >= d.indexStart && index < d.indexStart + d.indexCount)
            {
                return s < mats.Length ? mats[s] : null;
            }
        }

        return null;
    }

    static void AddColliders()
    {
        _colliders.Clear();
        foreach(Transform child in _set)
        {
            if(child.name.StartsWith("mil3_") || child.name.StartsWith("gehenna_") || child.name.StartsWith("city_"))
            {
                MeshCollider c = child.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = child.GetComponent<MeshFilter>().sharedMesh;
                _colliders.Add(c);
            }
        }

        Physics.SyncTransforms();
    }

    // ───────── 데칼 ─────────
    static void GroundDecals(Style style)
    {
        for(int i = 0; i < style.Stains; i++)
        {
            bool near = i % 2 == 0;
            float z = near ? Rand(0.8f, 4.4f) : Rand(15.6f, 20f);
            float s = Rand(1.2f, 2.8f);
            GroundDecal("stain", new Vector3(Rand(-46f, 60f), Curb, z), new Vector2(s, s * Rand(0.6f, 1f)), 0.75f);
        }

        for(int i = 0; i < style.Spots; i++)
        {
            GroundDecal("spots", new Vector3(Rand(-46f, 60f), Curb, i % 2 == 0 ? Rand(1f, 4.2f) : Rand(15.8f, 20f)), new Vector2(2.4f, 2.4f), 1f);
        }

        for(int i = 0; i < style.Oil; i++)
        {
            float lane = i % 2 == 0 ? 7.6f : 12.4f;
            GroundDecal("stain", new Vector3(Rand(-46f, 60f), 0f, lane + Rand(-0.4f, 0.4f)), new Vector2(Rand(0.9f, 1.4f), Rand(2f, 3.5f)), 0.55f, 0f);
        }

        foreach(float x in style.Manholes)
        {
            GroundDecal("manhole", new Vector3(x, 0f, style.ManholeZ), new Vector2(1.25f, 1.25f), 1f, Rand(0f, 360f));
        }

        for(int i = 0; i < style.Cracks; i++)   // 금: 차도 · 보도 어디든, 크게
        {
            float z = Rand(-0.4f, 20.5f);
            float s = Rand(2.5f, 5.5f);
            GroundDecal("crack", new Vector3(Rand(-46f, 60f), z > 5f && z < 15f ? 0f : Curb, z), new Vector2(s, s), Rand(0.7f, 1f));
        }

        for(int i = 0; i < style.Scorches; i++)
        {
            float s = Rand(2.5f, 5f);
            GroundDecal("scorch", new Vector3(Rand(-46f, 60f), 0f, Rand(6f, 14f)), new Vector2(s, s * Rand(0.7f, 1f)), Rand(0.6f, 0.95f));
        }

        for(int i = 0; i < style.SandPatches; i++)   // 바람 방향(+x 쪽으로 약간 기운)으로 긴 모래 얼룩
        {
            float z = Rand(-0.4f, 20.5f);
            float s = Rand(2.5f, 6f);
            GroundDecal("sand", new Vector3(Rand(-46f, 60f), z > 5f && z < 15f ? 0f : Curb, z), new Vector2(s, s * 0.6f), Rand(0.6f, 1f), Rand(-20f, 20f));
        }
    }

    // 바닥 데칼: 위에서 아래로 투영(로컬 +z = 아래)
    static void GroundDecal(string key, Vector3 at, Vector2 size, float opacity, float yaw = -1f)
    {
        float angle = yaw < 0f ? Rand(0f, 360f) : yaw;
        Decal(key, at, Quaternion.Euler(90f, angle, 0f), new Vector3(size.x, size.y, 0.6f), opacity);
    }

    // 벽 데칼: 벽 쪽으로 투영. top = 벽 위 기준점, yOffset = 데칼 가운데를 그 아래로
    static void WallDecal(string key, Hit wall, Vector2 size, float yOffset)
    {
        Vector3 at = wall.Point + wall.Normal * 0.15f + Vector3.up * (yOffset * 0.5f + 0.05f);
        Decal(key, at, Quaternion.LookRotation(-wall.Normal, Vector3.up), new Vector3(size.x, size.y, 0.5f), Rand(0.6f, 1f));
    }

    static void Decal(string key, Vector3 localPosition, Quaternion localRotation, Vector3 size, float opacity)
    {
        GameObject go = new GameObject($"Decal_{key}");   // 에디터 도구의 씬 구성
        go.transform.SetParent(_set, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        DecalProjector d = go.AddComponent<DecalProjector>();
        d.material = _decals[key];
        d.scaleMode = DecalScaleMode.InheritFromHierarchy;   // 세트 1/1.5 배를 따라감 → 크기 = 실제 m
        d.size = size;
        d.pivot = Vector3.zero;
        d.fadeFactor = opacity;
        d.drawDistance = 150f;
        _count++;
    }

    static void PrepareDecals()
    {
        _decals.Clear();
        foreach(string key in new[] { "leak", "stain", "spots", "manhole", "soot", "scorch", "crack", "sand" })
        {
            string path = $"{DecalDir}/decal_{key}.png";
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.alphaIsTransparency == false || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            string matPath = $"{DecalDir}/M_Decal_{key}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(m == null)
            {
                m = new Material(Shader.Find("Shader Graphs/Decal"));
                AssetDatabase.CreateAsset(m, matPath);
            }

            m.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.enableInstancing = true;
            if(key == "manhole")
            {
                string normalPath = $"{DecalDir}/decal_manhole_normal.png";
                TextureImporter ni = (TextureImporter)AssetImporter.GetAtPath(normalPath);
                if(ni.textureType != TextureImporterType.NormalMap)
                {
                    ni.textureType = TextureImporterType.NormalMap;
                    ni.wrapMode = TextureWrapMode.Clamp;
                    ni.SaveAndReimport();
                }

                m.SetTexture("Normal_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                m.SetFloat("Normal_Blend", 1f);
            }
            else
            {
                m.SetFloat("Normal_Blend", 0f);
            }

            EditorUtility.SetDirty(m);
            _decals[key] = m;
        }
    }

    static float Rand(float a, float b)
    {
        return a + (float)_rnd.NextDouble() * (b - a);
    }
}
