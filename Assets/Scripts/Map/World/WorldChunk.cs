using System.Collections.Generic;
using UnityEngine;

// 조각 하나(64×64유닛)의 배치 목록 + 칸마다 칠한 바닥(차도 · 인도) + 구역 — 월드 원본 데이터를 조각마다 나눈 파일.
//  · 배치는 루트(바닥 가운데)가 있는 조각에 들어간다. 옮겨서 경계를 넘으면 옆 조각 파일로 옮겨 간다.
//  · 바닥은 32×32칸 배열 하나 (칸 = 1바이트). 도로가 건물과 같은 파일에 있어서 5단계 스트리머가 파일 하나만 읽으면 된다.
//  · 빈 조각은 파일을 만들지 않는다. 파일 이름 = Chunk_x_z (WorldDef 옆 Chunks 폴더)
//  · 나눈 이유: 파일 하나가 월드 전체를 담으면 너무 커지고, 4단계 굽기에서 바뀐 조각만 다시 굽기 위해서.
public class WorldChunk : ScriptableObject
{
    [SerializeField] WorldDef _world;
    [SerializeField] Vector2Int _coord;
    [SerializeField] List<WorldPlacement> _placements = new List<WorldPlacement>();
    [Tooltip("칸마다 칠한 바닥 종류 (z * 조각칸수 + x). 비어 있으면 전부 땅")]
    [SerializeField] byte[] _surface;
    [Tooltip("이 조각이 주인인 구역 (사냥 구역)")]
    [SerializeField] List<WorldZone> _zones = new List<WorldZone>();
    // 그림용 바닥 경계 — 칸(2유닛)으로는 원 · 곡선이 계단이 된다. 계획기가 모양 함수에서 바로 구운 거리 마스크
    // (WorldSurfaceMask 와 같은 형식)가 있으면 바닥 그림은 이걸 쓰고, 칸은 판정용으로만 남는다. 칸을 바꾸면 지워진다.
    [SerializeField] Texture2D _surfaceArt;

    public WorldDef World => _world;
    public Vector2Int Coord => _coord;
    public List<WorldPlacement> Placements => _placements;
    public List<WorldZone> Zones => _zones;
    public Texture2D SurfaceArt => _surfaceArt;

    // 칠한 칸이 하나라도 있나
    public bool HasSurface
    {
        get
        {
            if (_surface == null) return false;
            foreach (byte b in _surface) if (b != 0) return true;
            return false;
        }
    }

    // 배치도 칠한 칸도 구역도 없다 = 파일이 필요 없는 조각
    public bool IsEmpty => _placements.Count == 0 && _zones.Count == 0 && !HasSurface;

    // 조각 안 칸 좌표 (0 ~ 조각칸수-1)
    public WorldSurface GetSurface(int x, int z)
    {
        int n = _world.ChunkCells;
        if (_surface == null || _surface.Length != n * n) return WorldSurface.Ground;
        return (WorldSurface)_surface[z * n + x];
    }

#if UNITY_EDITOR
    // 바뀌었으면 true (같은 값이면 아무것도 안 함 → 칠하기에서 Undo 기록을 아낀다)
    public bool SetSurface(int x, int z, WorldSurface surface)
    {
        if (GetSurface(x, z) == surface) return false;
        int n = _world.ChunkCells;
        if (_surface == null || _surface.Length != n * n) _surface = new byte[n * n];
        _surface[z * n + x] = (byte)surface;
        _surfaceArt = null;   // 칸과 그림이 어긋나지 않게 — 다시 굽기 전까지는 칸으로 그린다
        return true;
    }

    public void EditorSetSurfaceArt(Texture2D art) => _surfaceArt = art;

    public void EditorInit(WorldDef world, Vector2Int coord)
    {
        _world = world;
        _coord = coord;
    }
#endif
}
