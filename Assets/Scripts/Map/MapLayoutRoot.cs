using UnityEngine;

// 맵 씬의 대표 — MapLayout(원본 데이터)과 씬을 잇는다.
//  · 자식 "Generated" 아래 = MapLayout에서 생성된 결과물. 손으로 고치지 않는다 (다시 생성하면 덮임).
//  · 생성 · 편집은 에디터 코드(MapLayoutGenerator · 블록 도구)가 한다. 게임 실행 중에는 아무것도 하지 않는다.
//  · 칸 (0,0)의 왼쪽 아래 모서리 = 이 오브젝트 위치. 이 오브젝트는 회전 · 크기 없이 둔다.
public class MapLayoutRoot : MonoBehaviour
{
    public const string GeneratedName = "Generated";

    [SerializeField] MapLayout _layout;

    public MapLayout Layout => _layout;

    public Vector3 CellToWorld(Vector2 cell) =>
        transform.position + new Vector3(cell.x * _layout.CellSize, 0f, cell.y * _layout.CellSize);

    public Vector2Int WorldToCell(Vector3 world)
    {
        Vector3 local = world - transform.position;
        return new Vector2Int(Mathf.FloorToInt(local.x / _layout.CellSize), Mathf.FloorToInt(local.z / _layout.CellSize));
    }

    // 선택했을 때 블록이 차지하는 칸 사각형과 출입구를 그린다 (블록 프리팹이 아직 없거나 겹쳤을 때 보기 쉽게).
    void OnDrawGizmosSelected()
    {
        if (_layout == null) return;
        foreach (MapBlockPlacement p in _layout.Blocks)
        {
            if (p.Block == null) continue;
            RectInt r = MapLayout.Footprint(p);
            bool overlap = _layout.Overlaps(r, p);

            Gizmos.color = overlap ? new Color(1f, 0.25f, 0.3f) : new Color(0.3f, 0.6f, 1f);
            Vector3 a = CellToWorld(r.min), b = CellToWorld(r.max);
            Vector3 center = (a + b) * 0.5f + Vector3.up * 0.05f;
            Gizmos.DrawWireCube(center, new Vector3(b.x - a.x, 0.1f, b.z - a.z));

            Gizmos.color = new Color(0.2f, 0.85f, 0.4f);
            Quaternion rot = MapLayout.LocalRotation(p);
            Vector3 origin = transform.position + _layout.LocalCenter(p);
            Vector2 half = (Vector2)p.Block.SizeCells * _layout.CellSize * 0.5f;
            foreach (MapBlockEntrance e in p.Block.Entrances)
            {
                // 출입구 = 그 변 위, 실측한 길 가운데. 공 = 가운데, 선 = 실측 폭 (블록 로컬에서 계산 후 배치 회전 적용)
                (Vector3 at, Vector3 along) = e.Side switch
                {
                    MapBlockSide.PlusZ => (new Vector3(e.MeasuredCenter, 0f, half.y), Vector3.right),
                    MapBlockSide.MinusZ => (new Vector3(e.MeasuredCenter, 0f, -half.y), Vector3.right),
                    MapBlockSide.PlusX => (new Vector3(half.x, 0f, e.MeasuredCenter), Vector3.forward),
                    _ => (new Vector3(-half.x, 0f, e.MeasuredCenter), Vector3.forward),
                };
                Vector3 world = origin + rot * at + Vector3.up * 0.3f;
                Vector3 halfWidth = rot * along * (e.MeasuredWidth * 0.5f);
                Gizmos.DrawSphere(world, 0.4f);
                Gizmos.DrawLine(world - halfWidth, world + halfWidth);
            }
        }
    }
}
