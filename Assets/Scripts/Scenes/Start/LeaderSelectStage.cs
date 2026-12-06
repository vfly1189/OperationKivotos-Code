using System.Collections.Generic;
using UnityEngine;

// 리더 선택 화면의 3D 무대 — 열마다 카메라 하나가 그 리더의 배경 + 리더를 RenderTexture에 그린다.
//  UI(StartLeaderScreen)는 그 텍스처를 사선 칸 모양으로 잘라 보여 주기만 한다.
//
//  왜 RenderTexture인가: 카메라 화면 나누기(Viewport Rect)는 직사각형만 된다 → 11° 사선 칸은 텍스처를 UI에서 잘라야 함
//  왜 맵이 안 겹치나: 래퍼끼리 X로 3000m, 같은 배경 사본끼리 Z로 3000m 떨어져 있다 (카메라 far 1000m)
//
//  - 열 카메라 = 씬에 꺼 둔 템플릿(Main Camera 복사본, Lens Shift 0 → 리더가 칸 가운데)을 열 수만큼 Resource.Instantiate
//  - 후보가 많아도 그리는 건 화면에 보이는 열뿐 — 화면이 SetVisible로 알려 준다 (스크롤로 밖에 나간 열은 카메라 끔)
//  - 카메라 자리 = 그 배경의 CameraPoint(Leader 구도) (슬롯 화면과 같은 구도)
//  - 이 화면 동안 Main Camera는 아무것도 안 그린다(cullingMask 0) — 화면 전체를 UI가 덮으므로
//  - 텍스처는 열마다 처음 Show 때 칸 크기 × 화면 배율로 만들고 계속 쓴다. 씬이 내려갈 때(OnDestroy) 놓는다
//    (GameObject가 아니라 GPU 메모리 → 풀 · 리소스 매니저 대상 아님)
public class LeaderSelectStage : MonoBehaviour
{
    [SerializeField] SlotBackdrop _backdrop;
    [SerializeField] SlotLeaderStage _leaders;
    [SerializeField] Camera _main;
    [SerializeField] Camera _cameraTemplate;                          // 씬에 꺼 둔 열 카메라 하나
    [SerializeField] Vector2 _panelSize = new Vector2(650f, 600f);   // UI 칸 크기 (기준 해상도 1920×1080)

    readonly List<Camera> _cameras = new List<Camera>();               // 열 순서 그대로
    readonly List<RenderTexture> _textures = new List<RenderTexture>();
    readonly List<GameObject> _backgrounds = new List<GameObject>();   // i번 열의 배경 (없으면 null)
    readonly List<bool> _ready = new List<bool>();                     // 카메라 자리를 잡았나 (배경 · 표식이 있나)
    IReadOnlyList<string> _keys;
    int _mainMask;
    bool _shown;

    public IReadOnlyList<Texture> Textures => _textures;

    // 리더 후보들을 열마다 세운다. 카메라는 아직 안 켬 — 보이는 열만 SetVisible(true)로
    public void Show(IReadOnlyList<string> leaderKeys)
    {
        _keys = leaderKeys;
        int count = leaderKeys.Count;
        EnsureColumns(count);

        _backdrop.ShowMany(leaderKeys, _backgrounds);   // 열마다 배경 (같은 배경이면 사본). 기본 배경은 꺼짐
        _leaders.HideAll();                             // 슬롯 화면의 한 명 → 끄고 다시 세움 (모두 등장 애니메이션부터)

        for (int i = 0; i < _cameras.Count; i++)
        {
            Camera cam = _cameras[i];
            cam.gameObject.SetActive(false);

            CameraPoint point = i < count ? _backdrop.CameraPointIn(_backgrounds[i], CameraShot.Leader) : null;
            _ready[i] = point != null;
            if (point == null) continue;

            cam.transform.SetPositionAndRotation(point.transform.position, point.transform.rotation);
            _leaders.Place(leaderKeys[i], _backdrop.LeaderPointIn(_backgrounds[i]), cam.transform.position);
        }

        if (!_shown && _main != null)
        {
            _mainMask = _main.cullingMask;
            _main.cullingMask = 0;
        }
        _shown = true;
    }

    // 화면이 알려 준다 — 그 열이 화면 안에 들어왔다 / 나갔다
    public void SetVisible(int column, bool visible)
    {
        if (!_shown || column < 0 || column >= _cameras.Count) return;
        _cameras[column].gameObject.SetActive(visible && _ready[column]);
    }

    // 열 카메라 끄기 · Main Camera 되돌리기. 배경 · 모델은 다음 화면이 Show로 바꾼다
    public void Hide()
    {
        if (!_shown) return;
        _shown = false;

        foreach (Camera cam in _cameras)
            if (cam != null) cam.gameObject.SetActive(false);
        if (_main != null) _main.cullingMask = _mainMask;
    }

    // 고른 열의 리더 등장 애니메이션을 다시
    public void Replay(int index)
    {
        if (_keys != null && index >= 0 && index < _keys.Count) _leaders.Replay(_keys[index]);
    }

    // 열 수만큼 카메라 · 텍스처를 맞춘다 (모자란 것만 새로. 남는 건 그대로 두고 꺼 둠)
    void EnsureColumns(int count)
    {
        // 칸이 화면에서 차지하는 실제 픽셀만큼 (Start 캔버스 CanvasScaler = 가로 1920 기준)
        float scale = Screen.width / 1920f;
        int w = Mathf.Max(64, Mathf.RoundToInt(_panelSize.x * scale));
        int h = Mathf.Max(64, Mathf.RoundToInt(_panelSize.y * scale));

        while (_cameras.Count < count)
        {
            int i = _cameras.Count;

            // 템플릿은 꺼진 채 저장돼 있어 복사본도 꺼진 채로 나온다. Poolable 없음 → 1회성, Scene 스코프 장부에 기록
            GameObject go = Managers.Resource.Instantiate(_cameraTemplate.gameObject, ResourceScopeType.Scene, transform);
            if (go == null) return;
            go.name = $"ColumnCamera{i + 1}";

            RenderTexture rt = new RenderTexture(w, h, 24) { name = $"LeaderColumn_{i + 1}" };
            rt.Create();

            Camera cam = go.GetComponent<Camera>();
            cam.targetTexture = rt;

            _cameras.Add(cam);
            _textures.Add(rt);
            _ready.Add(false);
        }
    }

    // 씬이 내려갈 때 텍스처(GPU 메모리) 놓기. 카메라 오브젝트는 Scene 스코프가 정리
    void OnDestroy()
    {
        foreach (Camera cam in _cameras)
            if (cam != null) cam.targetTexture = null;
        foreach (RenderTexture rt in _textures)
        {
            if (rt == null) continue;
            rt.Release();
            Destroy(rt);   // 에셋(텍스처) 해제 — GameObject 파괴가 아님
        }
        _textures.Clear();
    }
}
