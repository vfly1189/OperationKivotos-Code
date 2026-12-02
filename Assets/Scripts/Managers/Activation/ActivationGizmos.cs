#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// 활성화 기즈모. 판정이 바닥(x·z)이라 플레이어 높이의 수평면에 그린다.
public static class ActivationGizmos
{
    public static readonly Color On = new Color(0.2f, 1f, 0.3f);        // 켜기 반경 · 켜진 스포너
    public static readonly Color Off = new Color(1f, 0.55f, 0.1f);      // 끄기 반경
    public static readonly Color Idle = new Color(0.5f, 0.5f, 0.5f);    // 꺼진 스포너

    // 켜기 원 안에 들어오면 켜고, 끄기 원 밖으로 나가면 끈다. 두 원 사이는 이전 상태 유지.
    public static void DrawRange(Vector3 playerPos, float onRadius, float offRadius)
    {
        DrawCircle(playerPos, onRadius, On, $"켜기 {onRadius}m");
        DrawCircle(playerPos, offRadius, Off, $"끄기 {offRadius}m");
    }

    public static void DrawCircle(Vector3 center, float radius, Color color, string label)
    {
        Handles.color = color;
        Handles.DrawWireDisc(center, Vector3.up, radius);
        Handles.Label(center + Vector3.right * radius, label);
    }

    public static void DrawSpawner(Vector3 center, bool active)
    {
        Vector3 p = center + Vector3.up;
        Gizmos.color = active ? On : Idle;
        if (active) Gizmos.DrawSphere(p, 1f);
        else Gizmos.DrawWireSphere(p, 1f);
    }
}
#endif
