using UnityEngine;

// 이펙트에 캐릭터 색을 입힌다 (12-11). 모양은 무기 종류가 공유하고, 색만 고유 무기(WeaponData.FxColor)마다 다르게
//  - 빌더가 "어느 파티클을 얼마나 물들일지"를 적어 둔다: _systems[i]를 _whiten[i]만큼 흰색 쪽으로 남기고 나머지를 캐릭터 색으로
//    whiten 0 = 캐릭터 색 그대로, 1 = 흰색 그대로 (뜨거운 심 · 섬광 가운데)
//  - 연기 · 파편처럼 색이 없는 것은 목록에 안 넣는다 → 프리팹 색 그대로
//  - 계산: 시작 색 = 원래 시작 색 × Lerp(캐릭터 색, 흰색, whiten). 원래 색은 Awake에서 한 번 기억 (풀 재사용 때 색이 누적되지 않게)
//  - 꺼낸 직후 CharacterWeapon이 Apply를 부른다 — 입자는 그 프레임 파티클 갱신 때 나오므로 첫 입자부터 색이 맞다
//  쉽게 말하면: 하얀 불꽃 틀에 캐릭터마다 다른 색 물감을 붓는 것
public sealed class FxTint : MonoBehaviour
{
    [SerializeField] ParticleSystem[] _systems;
    [SerializeField] float[] _whiten;

    Color[] _original;

    void Awake()
    {
        _original = new Color[_systems.Length];
        for (int i = 0; i < _systems.Length; i++) _original[i] = _systems[i].main.startColor.color;
    }

    public void Apply(Color hue)
    {
        for (int i = 0; i < _systems.Length; i++)
        {
            ParticleSystem.MainModule main = _systems[i].main;
            Color tint = Color.Lerp(hue, Color.white, _whiten[i]);
            Color o = _original[i];
            main.startColor = new Color(o.r * tint.r, o.g * tint.g, o.b * tint.b, o.a);
        }
    }
}
