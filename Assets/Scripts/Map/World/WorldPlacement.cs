using System.Collections.Generic;
using UnityEngine;

public enum WorldPlacementSource
{
    Hand,    // 배치 도구로 손으로 놓은 것
    Brush,   // 건물 브러시가 채운 것 (다시 채우면 바뀔 수 있음. 고정하면 안 바뀜)
}

// 배치 한 줄 — "무엇을, 어디에, 몇 도로". 조각 파일(WorldChunk)에 담긴다.
// 월드는 평평하다. 건물은 높이 · 기울기 · 크기 기본값(0 · 0 · 1)으로 두고,
// 장식(모래에 묻힌 기차 · 땅에서 솟은 수정)만 높이 · 기울기 · 크기를 쓴다.
[System.Serializable]
public class WorldPlacement
{
    public string Id;                    // 편집 씬 오브젝트와 짝을 맞추는 이름표 — 오브젝트 이름 "[Id] 프리팹"
    public MapPlaceableDef Def;
    public Vector2 Position;             // 월드 x, z (루트 = 바닥 가운데)
    public float Yaw;                    // Y축 회전 (도, 0~360)
    public bool Locked;                  // 고정 — 건물 브러시가 다시 채워도 건드리지 않는다
    public WorldPlacementSource Source;
    [Tooltip("y 위치. 음수 = 땅에 묻힘")]
    public float Height;
    [Tooltip("기울기 (x = 앞뒤, y = 좌우, 도). 회전 순서는 유니티와 같다 (z → x → y)")]
    public Vector2 Tilt;
    [Tooltip("크기 배율 (같은 비율). 0 = 1 — 이 칸이 생기기 전 데이터는 0으로 읽히므로")]
    public float Scale;
    [Tooltip("바닥이 걸친 조각 (자기 조각 포함). 이 중 하나라도 켜지면 같이 불러온다 — 자동 계산")]
    public List<Vector2Int> Covered = new List<Vector2Int>();

    public Vector3 WorldPosition => new Vector3(Position.x, Height, Position.y);
    public Quaternion Rotation => Quaternion.Euler(Tilt.x, Yaw, Tilt.y);
    public float ScaleOrOne => Scale > 0f ? Scale : 1f;
    public Vector2 Footprint => Def.Footprint * ScaleOrOne;   // 크기를 반영한 바닥 사각형

    // 돌린 바닥 사각형을 감싸는 축 정렬 상자의 반 크기
    public static Vector2 RotatedHalfExtents(float yaw, Vector2 footprint)
    {
        float r = yaw * Mathf.Deg2Rad;
        float c = Mathf.Abs(Mathf.Cos(r)), s = Mathf.Abs(Mathf.Sin(r));
        return new Vector2(footprint.x * c + footprint.y * s, footprint.x * s + footprint.y * c) * 0.5f;
    }

    // 돌린 바닥 사각형의 네 꼭짓점 (월드 x, z) — 겹침 검사 · 바닥 테두리 그리기에 쓴다
    public static void Corners(Vector2 position, float yaw, Vector2 footprint, Vector2[] result)
    {
        float r = -yaw * Mathf.Deg2Rad;   // 유니티 Y축 회전은 위에서 볼 때 시계 방향 → x,z 평면에서는 반대 부호
        Vector2 ax = new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * (footprint.x * 0.5f);
        Vector2 az = new Vector2(-Mathf.Sin(r), Mathf.Cos(r)) * (footprint.y * 0.5f);
        result[0] = position - ax - az;
        result[1] = position + ax - az;
        result[2] = position + ax + az;
        result[3] = position - ax + az;
    }

    // 돌린 사각형 두 개가 겹치는가 (분리축 검사). shrink만큼 안쪽으로 줄여서 맞닿은 건 겹침으로 안 본다.
    public static bool Overlaps(Vector2[] a, Vector2[] b, float shrink = 0.05f)
    {
        return !HasSeparatingAxis(a, b, shrink) && !HasSeparatingAxis(b, a, shrink);
    }

    static bool HasSeparatingAxis(Vector2[] a, Vector2[] b, float shrink)
    {
        for (int i = 0; i < 2; i++)   // 사각형은 마주 보는 변이 평행 → 변 두 개의 법선만 보면 된다
        {
            Vector2 edge = a[i + 1] - a[i];
            Vector2 axis = new Vector2(-edge.y, edge.x).normalized;
            Project(a, axis, out float aMin, out float aMax);
            Project(b, axis, out float bMin, out float bMax);
            if (aMax - shrink <= bMin || bMax - shrink <= aMin) return true;
        }
        return false;
    }

    static void Project(Vector2[] pts, Vector2 axis, out float min, out float max)
    {
        min = max = Vector2.Dot(pts[0], axis);
        for (int i = 1; i < pts.Length; i++)
        {
            float d = Vector2.Dot(pts[i], axis);
            min = Mathf.Min(min, d);
            max = Mathf.Max(max, d);
        }
    }
}
