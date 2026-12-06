using UnityEngine;

// 모래 덮임 지역(아비도스) — Kivotos/Map · Kivotos/MapGlass 가 읽는 전역값을 켜고 끔 (12-06)
//  · 켜져 있는 동안: 건물 · 소품 아래쪽이 모래에 묻히고(벽 모래), 위를 보는 면에 모래가 얼룩지게 쌓임(윗면 모래)
//  · 값은 실제 m 로 받고, 이 물체의 배율(lossyScale.y)을 곱해 월드 단위로 넘김 → 1/1.5 배 세트에서도 같은 모양
//  · 한 장면에 하나만 켜 두는 전제(전역값이라 둘이면 나중에 켜진 쪽이 이김). 꺼지면 모래도 꺼짐
//  쉽게 말하면: "여기는 모래 지역" 스위치. 셰이더 쪽 계산은 KivotosMapCommon.hlsl KivotosSandAmount
[ExecuteAlways]
public sealed class KivotosSandArea : MonoBehaviour
{
    static readonly int SandOnId = Shader.PropertyToID("_KivotosSandOn");
    static readonly int SandId = Shader.PropertyToID("_KivotosSand");
    static readonly int SandTexId = Shader.PropertyToID("_KivotosSandTex");
    static readonly int SandColorId = Shader.PropertyToID("_KivotosSandColor");
    static readonly int SandMapId = Shader.PropertyToID("_KivotosSandMap");
    static readonly int SandNormalId = Shader.PropertyToID("_KivotosSandNormal");
    static readonly int SandBoundsId = Shader.PropertyToID("_KivotosSandBounds");

    [SerializeField] Texture2D _albedo;
    [SerializeField] Texture2D _normal;
    [SerializeField] Color _color = Color.white;
    [SerializeField, Tooltip("벽 모래 높이(m, 물체 바닥 기준)")] float _wallHeight = 0.5f;
    [SerializeField, Tooltip("벽 모래 선 흔들림(m)")] float _wobble = 0.35f;
    [SerializeField, Range(0f, 1f), Tooltip("윗면 덮임 문턱 — 낮을수록 넓게 덮임")] float _topThreshold = 0.5f;
    [SerializeField, Tooltip("얼룩 한 덩어리 크기(m)")] float _patchSize = 3f;
    [SerializeField, Tooltip("모래 사진 한 장 크기(m)")] float _tileSize = 4f;
    [SerializeField, Range(0f, 2f)] float _normalStrength = 0.6f;
    [SerializeField, Tooltip("모래 지역 범위(이 물체 기준 xz, 실제 m) — 밖은 모래 없음")] Vector2 _areaMin = new Vector2(-70f, -50f);
    [SerializeField] Vector2 _areaMax = new Vector2(80f, 65f);

    void OnEnable()
    {
        Apply();
    }

    void OnValidate()
    {
        if(isActiveAndEnabled)
        {
            Apply();
        }
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(SandOnId, 0f);
    }

    public void Apply()
    {
        float scale = transform.lossyScale.y;
        Shader.SetGlobalFloat(SandOnId, 1f);
        Shader.SetGlobalVector(SandId, new Vector4(_wallHeight * scale, _wobble * scale, _topThreshold, _patchSize * scale));
        Shader.SetGlobalVector(SandTexId, new Vector4(_tileSize * scale, _normalStrength, 0f, 0f));
        Shader.SetGlobalColor(SandColorId, _color);
        Vector3 a = transform.TransformPoint(new Vector3(_areaMin.x, 0f, _areaMin.y));
        Vector3 b = transform.TransformPoint(new Vector3(_areaMax.x, 0f, _areaMax.y));
        Shader.SetGlobalVector(SandBoundsId, new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
        if(_albedo != null)
        {
            Shader.SetGlobalTexture(SandMapId, _albedo);
        }

        if(_normal != null)
        {
            Shader.SetGlobalTexture(SandNormalId, _normal);
        }
    }

    public void Set(Texture2D albedo, Texture2D normal, float wallHeight, float wobble, float topThreshold, float patchSize)
    {
        _albedo = albedo;
        _normal = normal;
        _wallHeight = wallHeight;
        _wobble = wobble;
        _topThreshold = topThreshold;
        _patchSize = patchSize;
        Apply();
    }
}
