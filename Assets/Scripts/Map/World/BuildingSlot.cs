using UnityEngine;

// 건물 자리 하나 (docs/08_Field/World_Import.md)
//  가져오기 도구가 시안의 건물 자리마다 하나씩 만든다. 이 오브젝트 위치 = 바닥 가운데, 회전 = 로컬 +X가 길 방향.
//  지금은 자식 "Box"(회색 상자)를 폭 · 깊이 · 층수대로 늘려 보여 주고, 나중엔 조립 건물이 같은 값으로 쌓인다.
//  쉽게 말하면: 땅에 박아 둔 "여기 몇 층짜리 건물" 말뚝. 숫자를 바꾸면 상자가 따라 바뀐다.
public class BuildingSlot : MonoBehaviour
{
    public const float FloorHeight = 2f;   // 한 층 = 3m = 2유닛 (export_unity.py FLOOR_M ÷ 1.5)

    [SerializeField] float _width = 6f;    // 길 방향 폭 (로컬 X, 유닛)
    [SerializeField] float _depth = 6f;    // 안쪽 깊이 (로컬 Z, 유닛)
    [SerializeField, Min(1)] int _floors = 3;
    [SerializeField] Transform _box;

    public float Width => _width;
    public float Depth => _depth;
    public int Floors => _floors;
    public float Height => _floors * FloorHeight;

    public void Setup(float width, float depth, int floors, Transform box)
    {
        _width = width;
        _depth = depth;
        _floors = Mathf.Max(1, floors);
        _box = box;
        ApplyBox();
    }

    void OnValidate()
    {
        ApplyBox();
    }

    // 상자(한 변 1짜리 큐브)를 크기대로 늘리고 바닥에 붙인다
    void ApplyBox()
    {
        if(_box == null)
        {
            return;
        }

        _box.localScale = new Vector3(_width, Height, _depth);
        _box.localPosition = new Vector3(0f, Height * 0.5f, 0f);
        _box.localRotation = Quaternion.identity;
    }
}
