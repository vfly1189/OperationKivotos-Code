using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 지역 하나의 조명 · 색 분위기 (2026-12-05)
//  해(방향광) · 환경광(위 · 옆 · 아래 3색) · 맵 그림자 색과 채도 · 후처리(노출 · 대비 · 채도 · 색 필터)를 한 묶음으로.
//  지역(WorldRegion.Look)마다 하나. 편집 씬은 켠 지역의 것을 적용한다 (WorldLookSync).
//  기준 = 원작 인게임 화면: 밝고 채도 낮은 낮 · 그림자는 검정이 아니라 지역 색이 도는 중간 밝기.
[CreateAssetMenu(menuName = "Kivotos/Map/Region Look", fileName = "Look_")]
public class RegionLook : ScriptableObject
{
    [Header("Sun")]
    [SerializeField] Color _sunColor = new Color(1f, 0.97f, 0.92f);
    [SerializeField, Range(0f, 3f)] float _sunIntensity = 1.3f;
    [SerializeField, Range(5f, 90f)] float _sunPitch = 52f;     // 높을수록 그림자 짧음
    [SerializeField, Range(0f, 360f)] float _sunYaw = 130f;     // 카메라가 북쪽을 보므로 130° ≒ 그림자가 오른쪽 아래(화면 앞쪽)로 떨어짐
    [SerializeField, Range(0f, 1f)] float _shadowStrength = 0.85f;

    [Header("Ambient (Trilight)")]
    [SerializeField] Color _ambientSky = new Color(0.78f, 0.8f, 0.86f);
    [SerializeField] Color _ambientEquator = new Color(0.7f, 0.7f, 0.72f);
    [SerializeField] Color _ambientGround = new Color(0.55f, 0.52f, 0.5f);

    [Header("Map (MapSoft · MapGround)")]
    [SerializeField, Range(0f, 2f)] float _mapSaturation = 1f;
    [SerializeField, Range(0f, 2f)] float _mapShadowSaturation = 1f;
    [SerializeField] Color _mapShadowColor = new Color(0.62f, 0.64f, 0.74f);

    [Header("Post (Color Adjustments)")]
    [SerializeField, Range(-2f, 2f)] float _postExposure = 0f;
    // 하늘 (12-06): 시점이 원신식 3인칭이라 하늘이 화면에 들어온다 → 지역마다 스카이박스. 비우면 지금 하늘 그대로
    [SerializeField] Material _skybox;
    [SerializeField, Range(-50f, 50f)] float _contrast = 8f;
    [SerializeField, Range(-50f, 50f)] float _saturation = 0f;
    [SerializeField] Color _colorFilter = Color.white;

    // 거리 안개 (12-06): 3인칭이라 길 끝까지 보인다 → 멀수록 하늘색으로 옅어져 깊이가 생김. Exponential Squared(가까이는 거의 0, 멀리서 빠르게)
    //  MapSoft · CharToon 은 MixFog 로 받는다. 끄면 안개 없음(다른 지역 기본값)
    [Header("Fog")]
    [SerializeField] bool _fog = false;
    [SerializeField] Color _fogColor = new Color(0.80f, 0.85f, 0.92f);
    [SerializeField, Range(0f, 0.05f)] float _fogDensity = 0.008f;   // 0.008 = 30유닛(45m) 약 6% · 80유닛(120m) 약 34%

    // 씬에 적용. 없는 대상(null)은 건너뛴다. Undo · 저장 표시는 부르는 쪽(에디터)이 맡는다.
    public void Apply(Light sun, LookSettings look, VolumeProfile profile)
    {
        if (sun != null)
        {
            sun.color = _sunColor;
            sun.intensity = _sunIntensity;
            sun.shadowStrength = _shadowStrength;
            sun.transform.rotation = Quaternion.Euler(_sunPitch, _sunYaw, 0f);
        }

        if (_skybox != null) RenderSettings.skybox = _skybox;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = _ambientSky;
        RenderSettings.ambientEquatorColor = _ambientEquator;
        RenderSettings.ambientGroundColor = _ambientGround;

        if (look != null) look.SetMap(_mapSaturation, _mapShadowSaturation, _mapShadowColor);

        ApplyFog();

        if (profile != null)
        {
            if (!profile.TryGet(out ColorAdjustments ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.active = true;
            ca.postExposure.Override(_postExposure);
            ca.contrast.Override(_contrast);
            ca.saturation.Override(_saturation);
            ca.colorFilter.Override(_colorFilter);
        }
    }

    // 안개만 적용 (RenderSettings = 씬에 저장됨). Apply 가 부르고, 해 · 볼륨은 그대로 두고 안개만 바꿀 때도 쓴다
    public void ApplyFog()
    {
        RenderSettings.fog = _fog;
        if (_fog == false) return;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = _fogColor;
        RenderSettings.fogDensity = _fogDensity;
    }
}
