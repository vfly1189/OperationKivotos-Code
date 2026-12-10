using UnityEngine;

// 탄 궤적 하나 = "총구에서 맞은 곳까지 무언가를 보여 준다"는 약속 (12-11)
//  판정은 쏘는 순간 레이로 이미 끝났다(히트스캔). 궤적은 눈에만 보이는 것
//  CharacterWeapon은 이 약속만 안다 → 무기 종류마다 다른 모양(날아가는 탄 · 즉시 빔 …)을 코드 수정 없이 끼운다
//   BulletTracer = 머리가 날아가고 꼬리가 따라오는 빛 막대 (AR · MG · HG · SG · SR)
//   BeamTracer   = 한 번에 그어지는 빔 (레일건)
//  speed · length는 날아가는 탄만 쓴다 — 빔은 무시
public interface ITracer
{
    void Launch(Vector3 from, Vector3 to, float speed, float length, float width, Color color);
}
