using UnityEngine;

// 씬 전체 룩 조절 — 캐릭터(CharToon)와 맵(MapSoft)이 읽는 전역값을 한 곳에서 넣는다.
//  슬라이더는 대부분 "배율"이다: 각 재질 값에 곱해지므로 재질별 차이(머리 그림자 채도 1.0, 몸 1.4 등)는 그대로 남는다.
//  컴포넌트가 없거나 꺼지면 _LookActive = 0 → 셰이더는 배율을 전부 1로 본다(재질 값 그대로).
//  에디터에서도 바로 보이도록 ExecuteAlways + OnValidate.
[ExecuteAlways]
public class LookSettings : MonoBehaviour
{
    static readonly int LookActiveId = Shader.PropertyToID("_LookActive");
    static readonly int LookShadowTintId = Shader.PropertyToID("_LookShadowTint");
    static readonly int LookCharId = Shader.PropertyToID("_LookChar");
    static readonly int LookCharLineId = Shader.PropertyToID("_LookCharLine");
    static readonly int LookMapId = Shader.PropertyToID("_LookMap");
    static readonly int LookShadowId = Shader.PropertyToID("_LookShadow");
    static readonly int LookCharInnerId = Shader.PropertyToID("_LookCharInner");
    static readonly int LookCharInnerColorId = Shader.PropertyToID("_LookCharInnerColor");
    static readonly int LookCharSkinId = Shader.PropertyToID("_LookCharSkin");
    static readonly int LookMapShadowId = Shader.PropertyToID("_LookMapShadow");

    [Header("Saturation (x material value)")]
    [SerializeField, Range(0f, 2f)] float _charSaturation = 1f;        // 캐릭터 재질 색 전체(밝은 면 포함)
    [SerializeField, Range(0f, 2f)] float _charShadowSaturation = 1f;  // 캐릭터 그림자 쪽 채도
    [SerializeField, Range(0f, 2f)] float _mapSaturation = 1f;         // 맵 재질 색 전체
    [SerializeField, Range(0f, 2f)] float _mapShadowSaturation = 1f;   // 맵 그림자 쪽 채도

    [Header("Skin")]
    // 피부 픽셀에서만 노란기를 덜어낸다: 해 색 중립화 + 녹색 살짝 빼기 (0 = 그대로, 1 = 원작 캡처 피부색에 맞춘 값)
    [SerializeField, Range(0f, 1f)] float _skinYellowReduce = 1f;

    [Header("Gloss (x material value)")]
    [SerializeField, Range(0f, 3f)] float _hairHighlight = 1f;         // 머리 하이라이트
    [SerializeField, Range(0f, 3f)] float _rimLight = 1f;              // 깊이 림라이트

    [Header("Shadow")]
    // 이름은 예전 LookShadowTint 컴포넌트와 같게 둔다 — 씬에 저장된 값이 그대로 이어진다
    [SerializeField] Color _tint = new Color(0.78f, 0.74f, 0.86f, 1f);   // 캐릭터 그림자 색
    [SerializeField, Range(0f, 1f)] float _blend = 1f;                   // 캐릭터 그림자 색을 섞는 비율
    [SerializeField, Range(0.5f, 1.5f)] float _shadowBrightness = 1f;    // 캐릭터 그림자 밝기 배율
    // 맵 그림자 색 (밝기 포함) — 캐릭터와 분리. 원작 맵 그림자는 진하고 거의 무채색
    [SerializeField] Color _mapShadowColor = new Color(0.6f, 0.62f, 0.7f, 1f);

    [Header("Outline (x material value)")]
    [SerializeField, Range(0f, 3f)] float _outlineWidth = 1f;
    [SerializeField, Range(0f, 3f)] float _outlineBrightness = 1f;     // 선 색 = 그 자리 재질 색 × 재질 선 색 × 이 값. 1보다 작으면 진하게. 안쪽 선(Inner Line)도 이 값을 따른다
    // 클로즈업 보정: 카메라가 이 거리(m)보다 가까우면 외곽선을 "거리 / 깊이"만큼 굵게 — EX 컷인에서 선이 얇아 보이지 않게.
    //  게임 카메라는 캐릭터에서 약 6.4m(CameraController delta (0,4,-5)) → 5m 이상은 보정 없음
    [SerializeField, Range(1f, 20f)] float _outlineRefDistance = 5f;
    [SerializeField, Range(1f, 8f)] float _outlineCloseUpMax = 1f;     // 최대 배율 — 1 = 끔(기본). 유저 판단으로 보류, 다른 방법이 없을 때만 올린다

    [Header("Inner Line (screen-space, CharLineFeature)")]
    // 반전 메시가 못 긋는 맞닿은 부위 안쪽 선. 화면 색에 곱하는 색이라 그 자리 색이 진해진다
    [SerializeField, Range(0f, 1f)] float _innerLineStrength = 1f;
    [SerializeField, Range(0.5f, 4f)] float _innerLineWidth = 1f;          // 1080p 기준 px
    [SerializeField, Range(0.02f, 1f)] float _innerLineNormal = 0.25f;     // 노멀이 이만큼(1 − cos) 꺾이면 선. 작을수록 선이 많아진다
    [SerializeField, Range(0.005f, 0.3f)] float _innerLineDepth = 0.03f;   // 이웃이 거리의 이 비율만큼 멀면 선
    [SerializeField] Color _innerLineColor = new Color(0.4f, 0.36f, 0.42f, 1f);  // 곱할 색 (반전 메시 외곽선 기본색과 같다)

    // 켜질 때 · 인스펙터 값이 바뀔 때마다 전역값을 다시 넣는다. 꺼지면 셰이더가 재질 값 그대로 쓰게 표시를 내린다
    // 지역 분위기(RegionLook)가 맵 쪽 값만 바꾼다 — 캐릭터 값은 지역과 상관없이 그대로
    public void SetMap(float saturation, float shadowSaturation, Color shadowColor)
    {
        _mapSaturation = saturation;
        _mapShadowSaturation = shadowSaturation;
        _mapShadowColor = shadowColor;
        ApplyGlobals();
    }

    void OnEnable() => ApplyGlobals();
    void OnValidate() => ApplyGlobals();
    void OnDisable()
    {
        Shader.SetGlobalFloat(LookActiveId, 0f);
        Shader.SetGlobalColor(LookShadowTintId, new Color(0f, 0f, 0f, 0f));
    }

    // 슬라이더 값을 셰이더 전역값으로
    void ApplyGlobals()
    {
        Shader.SetGlobalFloat(LookActiveId, 1f);
        // SetGlobalColor는 선형 색 공간이면 rgb를 선형으로 바꿔 넣는다 — 재질 Color 속성과 같은 규칙
        Shader.SetGlobalColor(LookShadowTintId, new Color(_tint.r, _tint.g, _tint.b, _blend));
        // 숫자 배율은 색 변환이 없도록 Vector로 넣는다
        Shader.SetGlobalVector(LookCharId, new Vector4(_charSaturation, _charShadowSaturation, _hairHighlight, _rimLight));
        Shader.SetGlobalVector(LookCharLineId, new Vector4(_outlineWidth, _outlineBrightness, _outlineRefDistance, _outlineCloseUpMax));
        Shader.SetGlobalVector(LookMapId, new Vector4(_mapSaturation, _mapShadowSaturation, 0f, 0f));
        Shader.SetGlobalVector(LookShadowId, new Vector4(_shadowBrightness, 0f, 0f, 0f));
        Shader.SetGlobalVector(LookCharInnerId, new Vector4(_innerLineWidth, _innerLineNormal, _innerLineDepth, _innerLineStrength));
        Shader.SetGlobalColor(LookCharInnerColorId, _innerLineColor);
        Shader.SetGlobalVector(LookCharSkinId, new Vector4(_skinYellowReduce, 0f, 0f, 0f));
        Shader.SetGlobalColor(LookMapShadowId, new Color(_mapShadowColor.r, _mapShadowColor.g, _mapShadowColor.b, 1f));
    }
}
