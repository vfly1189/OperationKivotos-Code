using UnityEngine;

// 씬 전체 룩 조절 — 캐릭터(CharToon)와 맵(MapSoft)이 읽는 전역값을 한 곳에서 넣는다.
//  슬라이더는 대부분 "배율"이다: 각 재질 값에 곱해지므로 재질별 차이(머리 그림자 채도 1.0, 몸 1.4 등)는 그대로 남는다.
//  컴포넌트가 없거나 꺼지면 _LookActive = 0 → 셰이더는 배율을 전부 1로 본다(재질 값 그대로).
//  에디터에서도 바로 보이도록 ExecuteAlways + OnValidate.
[ExecuteAlways]
public class LookSettings : MonoBehaviour
{
    private static readonly int _lookActiveId = Shader.PropertyToID("_LookActive");
    private static readonly int _lookShadowTintId = Shader.PropertyToID("_LookShadowTint");
    private static readonly int _lookCharId = Shader.PropertyToID("_LookChar");
    private static readonly int _lookCharLineId = Shader.PropertyToID("_LookCharLine");
    private static readonly int _lookMapId = Shader.PropertyToID("_LookMap");
    private static readonly int _lookShadowId = Shader.PropertyToID("_LookShadow");
    private static readonly int _lookCharInnerId = Shader.PropertyToID("_LookCharInner");
    private static readonly int _lookCharInnerColorId = Shader.PropertyToID("_LookCharInnerColor");
    private static readonly int _lookCharSkinId = Shader.PropertyToID("_LookCharSkin");
    private static readonly int _lookMapShadowId = Shader.PropertyToID("_LookMapShadow");

    [Header("Saturation (x material value)")]
    [SerializeField, Range(0f, 2f)] private float _charSaturation = 1f;        // 캐릭터 재질 색 전체(밝은 면 포함)
    [SerializeField, Range(0f, 2f)] private float _charShadowSaturation = 1f;  // 캐릭터 그림자 쪽 채도
    [SerializeField, Range(0f, 2f)] private float _mapSaturation = 1f;         // 맵 재질 색 전체
    [SerializeField, Range(0f, 2f)] private float _mapShadowSaturation = 1f;   // 맵 그림자 쪽 채도

    [Header("Skin")]
    // 피부 픽셀에서만 노란기를 덜어낸다: 해 색 중립화 + 녹색 살짝 빼기 (0 = 그대로, 1 = 원작 캡처 피부색에 맞춘 값)
    [SerializeField, Range(0f, 1f)] private float _skinYellowReduce = 1f;

    [Header("Gloss (x material value)")]
    [SerializeField, Range(0f, 3f)] private float _hairHighlight = 1f;         // 머리 하이라이트
    [SerializeField, Range(0f, 3f)] private float _rimLight = 1f;              // 깊이 림라이트

    [Header("Shadow")]
    // 이름은 예전 LookShadowTint 컴포넌트와 같게 둔다 — 씬에 저장된 값이 그대로 이어진다
    [SerializeField] private Color _tint = new Color(0.78f, 0.74f, 0.86f, 1f);   // 캐릭터 그림자 색
    [SerializeField, Range(0f, 1f)] private float _blend = 1f;                   // 캐릭터 그림자 색을 섞는 비율
    [SerializeField, Range(0.5f, 1.5f)] private float _shadowBrightness = 1f;    // 캐릭터 그림자 밝기 배율
    // 맵 그림자 색 (밝기 포함) — 캐릭터와 분리. 원작 맵 그림자는 진하고 거의 무채색
    [SerializeField] private Color _mapShadowColor = new Color(0.6f, 0.62f, 0.7f, 1f);

    [Header("Outline (x material value)")]
    [SerializeField, Range(0f, 3f)] private float _outlineWidth = 1f;
    [SerializeField, Range(0f, 3f)] private float _outlineBrightness = 1f;     // 선 색 = 그 자리 재질 색 × 재질 선 색 × 이 값. 1보다 작으면 진하게. 안쪽 선(Inner Line)도 이 값을 따른다
    // 클로즈업 보정: 카메라가 이 거리(m)보다 가까우면 외곽선을 "거리 / 깊이"만큼 굵게 — EX 컷인에서 선이 얇아 보이지 않게.
    //  게임 카메라는 캐릭터에서 약 6.4m(CameraController delta (0,4,-5)) → 5m 이상은 보정 없음
    [SerializeField, Range(1f, 20f)] private float _outlineRefDistance = 5f;
    [SerializeField, Range(1f, 8f)] private float _outlineCloseUpMax = 1f;     // 최대 배율 — 1 = 끔(기본). 유저 판단으로 보류, 다른 방법이 없을 때만 올린다

    [Header("Inner Line (screen-space, CharLineFeature)")]
    // 반전 메시가 못 긋는 맞닿은 부위 안쪽 선. 화면 색에 곱하는 색이라 그 자리 색이 진해진다
    [SerializeField, Range(0f, 1f)] private float _innerLineStrength = 1f;
    [SerializeField, Range(0.5f, 4f)] private float _innerLineWidth = 1f;          // 1080p 기준 px
    [SerializeField, Range(0.02f, 1f)] private float _innerLineNormal = 0.25f;     // 노멀이 이만큼(1 − cos) 꺾이면 선. 작을수록 선이 많아진다
    [SerializeField, Range(0.005f, 0.3f)] private float _innerLineDepth = 0.03f;   // 이웃이 거리의 이 비율만큼 멀면 선
    [SerializeField] private Color _innerLineColor = new Color(0.4f, 0.36f, 0.42f, 1f);  // 곱할 색 (반전 메시 외곽선 기본색과 같다)

    private void OnEnable() => ApplyGlobals();
    private void OnValidate() => ApplyGlobals();
    private void OnDisable()
    {
        Shader.SetGlobalFloat(_lookActiveId, 0f);
        Shader.SetGlobalColor(_lookShadowTintId, new Color(0f, 0f, 0f, 0f));
    }

    private void ApplyGlobals()
    {
        Shader.SetGlobalFloat(_lookActiveId, 1f);
        // SetGlobalColor는 선형 색 공간이면 rgb를 선형으로 바꿔 넣는다 — 재질 Color 속성과 같은 규칙
        Shader.SetGlobalColor(_lookShadowTintId, new Color(_tint.r, _tint.g, _tint.b, _blend));
        // 숫자 배율은 색 변환이 없도록 Vector로 넣는다
        Shader.SetGlobalVector(_lookCharId, new Vector4(_charSaturation, _charShadowSaturation, _hairHighlight, _rimLight));
        Shader.SetGlobalVector(_lookCharLineId, new Vector4(_outlineWidth, _outlineBrightness, _outlineRefDistance, _outlineCloseUpMax));
        Shader.SetGlobalVector(_lookMapId, new Vector4(_mapSaturation, _mapShadowSaturation, 0f, 0f));
        Shader.SetGlobalVector(_lookShadowId, new Vector4(_shadowBrightness, 0f, 0f, 0f));
        Shader.SetGlobalVector(_lookCharInnerId, new Vector4(_innerLineWidth, _innerLineNormal, _innerLineDepth, _innerLineStrength));
        Shader.SetGlobalColor(_lookCharInnerColorId, _innerLineColor);
        Shader.SetGlobalVector(_lookCharSkinId, new Vector4(_skinYellowReduce, 0f, 0f, 0f));
        Shader.SetGlobalColor(_lookMapShadowId, new Color(_mapShadowColor.r, _mapShadowColor.g, _mapShadowColor.b, 1f));
    }
}
