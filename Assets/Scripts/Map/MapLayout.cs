using System.Collections.Generic;
using UnityEngine;

// 블록 하나를 맵 어디에 어떻게 놓았나.
[System.Serializable]
public class MapBlockPlacement
{
    [Tooltip("배치 식별값. 씬에 생성된 오브젝트와 짝을 맞출 때 쓴다 (비어 있으면 생성할 때 자동으로 채움)")]
    public string Id;
    public MapBlockDef Block;
    [Tooltip("차지하는 칸 사각형의 왼쪽 아래(최소 X · 최소 Z) 칸")]
    public Vector2Int Cell;
    [Tooltip("Y축 90° 단위 회전 (0~3)")]
    [Range(0, 3)] public int Rotation;
}

// 맵 한 장의 원본 데이터. 씬은 이걸로 "다시 생성"되는 결과물이다.
//  · 씬에서 생성된 오브젝트를 손으로 고쳐도 다시 생성하면 사라진다 → 고칠 땐 이 SO를 고친다.
//  · 좌표는 MapLayoutRoot 기준 칸 단위. 칸 (0,0)의 왼쪽 아래 모서리 = MapLayoutRoot 위치.
// 지금은 블록만 담는다. 도로 · 고정 건물 · 스포너는 다음 단계에서 이 SO에 추가한다.
[CreateAssetMenu(menuName = "Kivotos/Map/Layout", fileName = "MapLayout")]
public class MapLayout : ScriptableObject
{
    [SerializeField] float _cellSize = 2f;
    [SerializeField] int _seed;
    [SerializeField] List<MapBlockPlacement> _blocks = new List<MapBlockPlacement>();

    public float CellSize => _cellSize;
    public int Seed => _seed;
    public List<MapBlockPlacement> Blocks => _blocks;   // 편집 도구가 직접 고친다 (Undo는 도구가 기록)

    // 회전하면 가로 · 세로 칸 수가 바뀐다 (90° · 270°일 때 맞바꿈).
    public static Vector2Int RotatedSize(Vector2Int size, int rotation) =>
        rotation % 2 == 0 ? size : new Vector2Int(size.y, size.x);

    // 이 배치가 차지하는 칸 사각형
    public static RectInt Footprint(MapBlockPlacement p) =>
        new RectInt(p.Cell, RotatedSize(p.Block.SizeCells, p.Rotation));

    // 블록 루트를 놓을 위치(루트 기준 로컬). 블록 루트 = 바닥 가운데이므로 칸 사각형의 가운데에 놓는다.
    public Vector3 LocalCenter(MapBlockPlacement p)
    {
        RectInt r = Footprint(p);
        return new Vector3((r.x + r.width * 0.5f) * _cellSize, 0f, (r.y + r.height * 0.5f) * _cellSize);
    }

    public static Quaternion LocalRotation(MapBlockPlacement p) => Quaternion.Euler(0f, 90f * p.Rotation, 0f);

    // 다른 블록과 겹치나 (ignore = 자기 자신 · 옮기는 중인 블록은 빼고 본다)
    public bool Overlaps(RectInt area, MapBlockPlacement ignore = null)
    {
        foreach (MapBlockPlacement other in _blocks)
        {
            if (other == ignore || other.Block == null) continue;
            if (Footprint(other).Overlaps(area)) return true;
        }
        return false;
    }
}
