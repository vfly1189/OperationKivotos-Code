using UnityEngine;

// 두 뼈 IK — 위팔 · 아래팔 · 손 3개 뼈로 손을 목표 위치 · 회전에 붙인다 (12-10, 조준 IK 시범)
//  - 팔 길이(위팔 a→b, 아래팔 b→c)는 고정. 어깨~목표 거리만 알면 코사인 법칙으로 팔꿈치 각도가 정해진다
//  - 순서: ① 팔꿈치를 굽혀 "어깨~손 거리"를 맞춘다 → ② 위팔을 돌려 손을 목표 쪽으로 → ③ 어깨~목표 축으로 돌려 팔꿈치를 힌트 쪽으로
//  - 패키지(Animation Rigging) 대신 직접 작성: 뼈 회전만 바꾸는 30줄이라 리그 오브젝트 없이 LateUpdate에서 바로 쓴다
//  쉽게 말하면: 팔을 접었다 폈다 해서 길이를 맞추고, 어깨를 돌려 방향을 맞추고, 팔꿈치가 바깥을 보게 비튼다
public static class TwoBoneIK
{
    // weight = 0이면 애니 그대로, 1이면 완전히 목표에
    public static void Solve(Transform upper, Transform lower, Transform end, Vector3 target, Quaternion targetRotation, Vector3 hint, float weight)
    {
        if (weight <= 0f) return;
        target = Vector3.Lerp(end.position, target, weight);
        targetRotation = Quaternion.Slerp(end.rotation, targetRotation, weight);

        Vector3 a = upper.position;
        Vector3 b = lower.position;
        Vector3 c = end.position;
        float upperLength = (b - a).magnitude;
        float lowerLength = (c - b).magnitude;
        // 팔이 완전히 펴지거나 접히면 축이 없어진다 → 아주 조금 안쪽으로
        float reach = Mathf.Clamp((target - a).magnitude, 0.001f, upperLength + lowerLength - 0.001f);

        // ① 팔꿈치 각도: 지금 각도 → 원하는 각도(코사인 법칙)
        float current = Vector3.Angle(a - b, c - b);
        float cos = (upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength);
        float desired = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 bendAxis = Vector3.Cross(b - a, c - b);
        if (bendAxis.sqrMagnitude < 1e-8f) bendAxis = Vector3.Cross(b - a, hint - a);   // 팔이 일자면 힌트 쪽으로 굽힌다
        if (bendAxis.sqrMagnitude > 1e-8f)
            lower.rotation = Quaternion.AngleAxis(current - desired, bendAxis.normalized) * lower.rotation;

        // ② 위팔을 돌려 손 → 목표
        upper.rotation = Quaternion.FromToRotation(end.position - a, target - a) * upper.rotation;

        // ③ 어깨~목표 축으로 돌려 팔꿈치 → 힌트 (손 위치는 축 위라 안 바뀐다)
        Vector3 axis = (target - a).normalized;
        Vector3 elbow = Vector3.ProjectOnPlane(lower.position - a, axis);
        Vector3 toHint = Vector3.ProjectOnPlane(hint - a, axis);
        if (elbow.sqrMagnitude > 1e-8f && toHint.sqrMagnitude > 1e-8f)
            upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, toHint, axis), axis) * upper.rotation;

        end.rotation = targetRotation;
    }
}
