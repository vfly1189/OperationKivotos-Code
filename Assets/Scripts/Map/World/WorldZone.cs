using System.Collections.Generic;
using UnityEngine;

// 월드 구역 하나 — 지금은 사냥 구역(몬스터가 나오는 블록 안 공터)만 있다.
//  · 칸 단위 사각형 (회전 없음). 주인 조각 = 사각형 가운데 칸이 있는 조각, 걸친 조각은 Covered에 적는다 (배치와 같은 규칙)
//  · 씬 오브젝트를 만들지 않는다. 편집 씬에서는 Scene 뷰에 사각형으로만 그린다 (WorldZoneDrawer)
//  · 몬스터 목록 · 마리 수 · 스폰 규칙은 아직 없다 → 6단계에서 몬스터 시스템과 같이 정한다
[System.Serializable]
public class WorldZone
{
    public string Id;
    public string Name;
    [Tooltip("월드 칸 좌표 사각형 (칸 = 2유닛)")]
    public RectInt Cells;
    public List<Vector2Int> Covered = new List<Vector2Int>();

    // 월드 x, z 사각형
    public Rect WorldRect(float cell) => new Rect(Cells.x * cell, Cells.y * cell, Cells.width * cell, Cells.height * cell);

    public Vector2Int CenterCell => new Vector2Int(Cells.x + Cells.width / 2, Cells.y + Cells.height / 2);
}
