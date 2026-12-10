using System;
using UnityEngine;
using UnityEngine.Rendering;

// 건물 장면 룩 — Kivotos/Building(사실풍) 건물이 놓인 장면 하나의 '조명 세트 + 노후화 정도'.
//  조명 세트: 해 색 · 세기 · 각도, 환경광(위 · 옆 · 아래), 안개, 후처리 프로필.
//  노후화: 셰이더 전역 값(_BW*) — 재질마다가 아니라 동네 단위로 한 번에 조절한다.
//    큰 얼룩(밝기 · 색 흔들림) · 바닥 때 · 빗물 자국 · 구석 때(마스크 AO) · 처마 밑 때.
//  모래: 아비도스 건물(재질 _SandAmount > 0)에만 — 색 · 위 면 덮임 · 벽 아래 차오름 높이.
//  폭심: 파괴된 도시 건물(재질 _RuinAmount > 0)에만 — 폭심 위치(빈 오브젝트) · 반지름 · 재/먼지/그을음 색.
//    폭심 오브젝트를 옮기면 바램 · 그을음 · 불탄 자국 · 재 ↔ 옅은 먼지 경계가 같이 옮겨 간다.
//  유리 하늘: 유리가 비추는 가짜 하늘 색(_BWSky* · _BWCity* · _BWCloud*) — 해 · 하늘 상자와 맞춰 둔다.
//    + 광택(_BWSheen*): 재질 _GlassSheen > 0인 유리(밀레니엄 · 샬레)의 사선 빛줄기 · 해 쪽 번짐.
//  에디터에서도 바로 보이게 ExecuteAlways + OnValidate.
// 쉽게 말하면: 이 동네가 '몇 시 날씨에, 얼마나 낡았는지'를 정하는 손잡이 모음.
[ExecuteAlways]
public class BuildingLook : MonoBehaviour
{
    [Serializable]
    class ScenePreset
    {
        public Color sunColor = new Color(1f, 0.96f, 0.9f);
        public float sunIntensity = 2.2f;
        public Vector2 sunAngles = new Vector2(38f, -40f);    // x = 높이(°) · y = 방위(°)
        public Color ambientSky = new Color(0.52f, 0.6f, 0.75f);
        public Color ambientEquator = new Color(0.45f, 0.47f, 0.5f);
        public Color ambientGround = new Color(0.28f, 0.27f, 0.27f);
        public Color fogColor = new Color(0.7f, 0.78f, 0.88f);
        public float fogDensity = 0.0035f;
        public VolumeProfile profile;
    }

    [Serializable]
    class Weathering
    {
        public float macroSize = 5f;                              // 큰 얼룩 덩어리 크기(m)
        [Range(0f, 0.5f)] public float macroStrength = 0.14f;     // 밝기 흔들림
        [Range(0f, 0.5f)] public float macroHue = 0.08f;          // 색 흔들림(따뜻 ↔ 차가움)
        public Color grimeColor = new Color(0.58f, 0.53f, 0.48f); // 때 색(곱)
        public float grimeHeight = 1.8f;                          // 바닥 때 높이(m, 게임 크기 기준)
        [Range(0f, 1f)] public float grimeStrength = 0.55f;
        [Range(0f, 1f)] public float streakStrength = 0.45f;      // 빗물 자국
        public float streakSize = 0.45f;                          // 빗물 줄 폭(m)
        [Range(0f, 1.5f)] public float cavityDirt = 0.7f;         // 구석 때(가까운 AO)
        [Range(0f, 1f)] public float shelterDirt = 0.4f;          // 처마 밑 때(넓은 AO)
        [Range(0f, 1f)] public float aoStrength = 1f;             // 마스크 AO → 환경광 가림
    }

    [Serializable]
    class GlassSky
    {
        public Color zenith = new Color(0.22f, 0.45f, 0.85f);     // 하늘 꼭대기
        public Color horizon = new Color(0.72f, 0.84f, 0.95f);    // 지평선
        public Color ground = new Color(0.36f, 0.38f, 0.42f);     // 땅
        public Color city = new Color(0.46f, 0.56f, 0.7f);        // 먼 건물 띠
        [Range(0f, 0.4f)] public float cityHeight = 0.12f;
        public Color cloud = new Color(0.97f, 0.98f, 1f);
        [Range(0f, 1f)] public float cloudAmount = 0.55f;
        // 광택(재질 _GlassSheen > 0인 유리만 — 밀레니엄 · 샬레): 해 쪽 번짐 + 사선 빛줄기
        public Color sheenColor = new Color(0.92f, 0.96f, 1f);
        [Range(0f, 3f)] public float sheenBright = 1.3f;        // 광택 밝기(발광 배율)
        [Range(0f, 1.5f)] public float sheenStrength = 1f;     // 광택 전체 세기
        [Range(0f, 90f)] public float sheenAngle = 55f;         // 빛줄기 기울기(가로에서 °)
        public float sheenSpacing = 6f;                         // 빛줄기 칸 간격(게임 m)
        [Range(0f, 1f)] public float sheenCoverage = 0.45f;     // 줄이 있는 칸 비율
    }

    [Serializable]
    class Sand
    {
        public Color color = new Color(0.86f, 0.71f, 0.47f);
        [Range(0f, 1f)] public float cover = 0.55f;           // 위를 향한 면에 쌓이는 정도
        public float height = 0.9f;                            // 벽 아래에서 차오르는 높이(m)
        public float noiseSize = 1.6f;                         // 얼룩 덩어리 크기(m)
    }

    [Serializable]
    class Ruin
    {
        public Transform blastCenter;                              // 폭심(씬의 빈 오브젝트)
        public float radius = 160f;                                // 영향 반지름(m) — 밖은 '가장 먼 쪽'(먼지만)
        public Color ashColor = new Color(0.56f, 0.55f, 0.53f);    // 폭심 쪽 재
        public Color dustColor = new Color(0.66f, 0.63f, 0.58f);   // 먼 쪽 먼지
        public Color sootColor = new Color(0.12f, 0.11f, 0.10f);   // 그을음(곱)
        [Range(0f, 1f)] public float bleach = 0.5f;               // 폭심 쪽 색 바램
        [Range(0f, 3f)] public float soot = 1.6f;                  // 폭심을 향한 면 그을음
        [Range(0f, 2f)] public float burn = 0.9f;                  // 불탄 얼룩 · 벽 아래 불길 자국
        public float burnHeight = 7f;                              // 폭심 옆 불길 자국 높이(m)
        [Range(0f, 1f)] public float topCover = 0.75f;             // 위 면 덮임(폭심 쪽)
        [Range(0f, 1f)] public float farCover = 0.3f;              // 먼 쪽 덮임 비율
        [Range(0f, 1f)] public float veil = 0.25f;                 // 전체 얇은 먼지 막
        public float noiseSize = 2.2f;                             // 얼룩 덩어리 크기(m)
    }

    static readonly int BlastPosId = Shader.PropertyToID("_BWBlastPos");
    static readonly int AshColorId = Shader.PropertyToID("_BWAshColor");
    static readonly int DustColorId = Shader.PropertyToID("_BWDustColor");
    static readonly int SootColorId = Shader.PropertyToID("_BWSootColor");
    static readonly int BleachId = Shader.PropertyToID("_BWBleach");
    static readonly int SootStrengthId = Shader.PropertyToID("_BWSootStrength");
    static readonly int TopCoverId = Shader.PropertyToID("_BWTopCover");
    static readonly int BurnId = Shader.PropertyToID("_BWBurn");
    static readonly int BurnHeightId = Shader.PropertyToID("_BWBurnHeight");
    static readonly int FarCoverId = Shader.PropertyToID("_BWFarCover");
    static readonly int VeilId = Shader.PropertyToID("_BWVeil");
    static readonly int RuinNoiseId = Shader.PropertyToID("_BWRuinNoise");
    static readonly int SandColorId = Shader.PropertyToID("_BWSandColor");
    static readonly int SandCoverId = Shader.PropertyToID("_BWSandCover");
    static readonly int SandHeightId = Shader.PropertyToID("_BWSandHeight");
    static readonly int SandNoiseId = Shader.PropertyToID("_BWSandNoise");
    static readonly int SkyZenithId = Shader.PropertyToID("_BWSkyZenith");
    static readonly int SheenColorId = Shader.PropertyToID("_BWSheenColor");
    static readonly int SheenLineId = Shader.PropertyToID("_BWSheenLine");
    static readonly int SkyHorizonId = Shader.PropertyToID("_BWSkyHorizon");
    static readonly int SkyGroundId = Shader.PropertyToID("_BWSkyGround");
    static readonly int CityColorId = Shader.PropertyToID("_BWCityColor");
    static readonly int CityHeightId = Shader.PropertyToID("_BWCityHeight");
    static readonly int CloudColorId = Shader.PropertyToID("_BWCloudColor");
    static readonly int CloudAmountId = Shader.PropertyToID("_BWCloudAmount");
    static readonly int MacroSizeId = Shader.PropertyToID("_BWMacroSize");
    static readonly int MacroStrengthId = Shader.PropertyToID("_BWMacroStrength");
    static readonly int MacroHueId = Shader.PropertyToID("_BWMacroHue");
    static readonly int GrimeColorId = Shader.PropertyToID("_BWGrimeColor");
    static readonly int GrimeHeightId = Shader.PropertyToID("_BWGrimeHeight");
    static readonly int GrimeStrengthId = Shader.PropertyToID("_BWGrimeStrength");
    static readonly int StreakStrengthId = Shader.PropertyToID("_BWStreakStrength");
    static readonly int StreakSizeId = Shader.PropertyToID("_BWStreakSize");
    static readonly int CavityDirtId = Shader.PropertyToID("_BWCavityDirt");
    static readonly int ShelterDirtId = Shader.PropertyToID("_BWShelterDirt");
    static readonly int AOStrengthId = Shader.PropertyToID("_BWAOStrength");

    // 끄면 조명 세트(해 · 환경광 · 안개 · 후처리)는 건드리지 않고 셰이더 전역 값(_BW*)만 준다.
    //  월드 씬(World_Gehenna 등)은 지역 조명(RegionLook)이 따로 있으니 끈다.
    [SerializeField] bool _applyLighting = true;
    [SerializeField] Light _sun;
    [SerializeField] Volume _volume;
    [SerializeField] ScenePreset _scene = new ScenePreset();
    [SerializeField] Weathering _weathering = new Weathering();
    [SerializeField] GlassSky _glassSky = new GlassSky();
    [SerializeField] Sand _sand = new Sand();
    [SerializeField] Ruin _ruin = new Ruin();

    void OnEnable() => Apply();

    void OnValidate() => Apply();

    // 폭심 오브젝트를 끌어 옮기면 바로 따라오게(값 하나라 매 프레임 넣어도 싸다)
    void Update()
    {
        if (_ruin.blastCenter != null && _ruin.blastCenter.hasChanged)
        {
            _ruin.blastCenter.hasChanged = false;
            ApplyRuin(_ruin);
        }
    }

    // 에디터 도구(RemodelImporter)가 폭심 오브젝트를 만든 뒤 연결할 때
    // 에디터 도구(RemodelImporter)가 월드 씬에 넣을 때: 조명은 지역 것 그대로, 셰이더 값만
    public void SetApplyLighting(bool on)
    {
        _applyLighting = on;
        Apply();
    }

    public void SetBlastCenter(Transform center, float radius)
    {
        _ruin.blastCenter = center;
        _ruin.radius = radius;
        Apply();
    }

    public void Apply()
    {
        if (isActiveAndEnabled == false) return;
        if (_applyLighting) ApplyScene(_scene);
        ApplyWeathering(_weathering);
        ApplyGlassSky(_glassSky);
        ApplySand(_sand);
        ApplyRuin(_ruin);
    }

    void ApplyScene(ScenePreset preset)
    {
        if (_sun != null)
        {
            _sun.color = preset.sunColor;
            _sun.intensity = preset.sunIntensity;
            _sun.transform.rotation = Quaternion.Euler(preset.sunAngles.x, preset.sunAngles.y, 0f);
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = preset.ambientSky;
        RenderSettings.ambientEquatorColor = preset.ambientEquator;
        RenderSettings.ambientGroundColor = preset.ambientGround;
        RenderSettings.fog = preset.fogDensity > 0f;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = preset.fogColor;
        RenderSettings.fogDensity = preset.fogDensity;
        if (_volume != null && preset.profile != null) _volume.sharedProfile = preset.profile;
    }

    static void ApplySand(Sand d)
    {
        Shader.SetGlobalColor(SandColorId, d.color);
        Shader.SetGlobalFloat(SandCoverId, d.cover);
        Shader.SetGlobalFloat(SandHeightId, d.height);
        Shader.SetGlobalFloat(SandNoiseId, d.noiseSize);
    }

    static void ApplyRuin(Ruin r)
    {
        // 폭심이 없으면 아주 먼 곳 = 전부 '먼 쪽'(먼지만)으로
        var pos = r.blastCenter != null ? r.blastCenter.position : new Vector3(0f, 0f, 1e6f);
        Shader.SetGlobalVector(BlastPosId, new Vector4(pos.x, pos.y, pos.z, r.radius));
        Shader.SetGlobalColor(AshColorId, r.ashColor);
        Shader.SetGlobalColor(DustColorId, r.dustColor);
        Shader.SetGlobalColor(SootColorId, r.sootColor);
        Shader.SetGlobalFloat(BleachId, r.bleach);
        Shader.SetGlobalFloat(SootStrengthId, r.soot);
        Shader.SetGlobalFloat(TopCoverId, r.topCover);
        Shader.SetGlobalFloat(BurnId, r.burn);
        Shader.SetGlobalFloat(BurnHeightId, r.burnHeight);
        Shader.SetGlobalFloat(FarCoverId, r.farCover);
        Shader.SetGlobalFloat(VeilId, r.veil);
        Shader.SetGlobalFloat(RuinNoiseId, r.noiseSize);
    }

    static void ApplyGlassSky(GlassSky g)
    {
        Shader.SetGlobalColor(SkyZenithId, g.zenith);
        Shader.SetGlobalColor(SkyHorizonId, g.horizon);
        Shader.SetGlobalColor(SkyGroundId, g.ground);
        Shader.SetGlobalColor(CityColorId, g.city);
        Shader.SetGlobalFloat(CityHeightId, g.cityHeight);
        Shader.SetGlobalColor(CloudColorId, g.cloud);
        Shader.SetGlobalFloat(CloudAmountId, g.cloudAmount);
        // 빛줄기: 줄 방향 (cos, sin)의 수직 = 줄을 가로지르는 좌표축 → 셰이더는 그 축을 간격으로 잘라 칸마다 줄 하나
        var c = g.sheenColor * g.sheenBright;
        Shader.SetGlobalColor(SheenColorId, new Color(c.r, c.g, c.b, g.sheenStrength));
        float a = g.sheenAngle * Mathf.Deg2Rad;
        Shader.SetGlobalVector(SheenLineId, new Vector4(-Mathf.Sin(a), Mathf.Cos(a), g.sheenSpacing, g.sheenCoverage));
    }

    static void ApplyWeathering(Weathering w)
    {
        Shader.SetGlobalFloat(MacroSizeId, w.macroSize);
        Shader.SetGlobalFloat(MacroStrengthId, w.macroStrength);
        Shader.SetGlobalFloat(MacroHueId, w.macroHue);
        Shader.SetGlobalColor(GrimeColorId, w.grimeColor);
        Shader.SetGlobalFloat(GrimeHeightId, w.grimeHeight);
        Shader.SetGlobalFloat(GrimeStrengthId, w.grimeStrength);
        Shader.SetGlobalFloat(StreakStrengthId, w.streakStrength);
        Shader.SetGlobalFloat(StreakSizeId, w.streakSize);
        Shader.SetGlobalFloat(CavityDirtId, w.cavityDirt);
        Shader.SetGlobalFloat(ShelterDirtId, w.shelterDirt);
        Shader.SetGlobalFloat(AOStrengthId, w.aoStrength);
    }
}
