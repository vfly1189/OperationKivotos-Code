// 게임 끄기 한 곳. 에디터에선 Application.Quit이 아무 일도 안 해서 재생을 멈춘다
//  힌트
//   #if UNITY_EDITOR
//       UnityEditor.EditorApplication.isPlaying = false;
//   #else
//       UnityEngine.Application.Quit();
//   #endif
//  끄기 전에 할 일(설정 저장 등)이 생기면 여기에 — 부르는 곳이 여러 개라도 한 곳만 고치면 됨
public static class GameExit
{
    public static void Quit()
    {
    }
}
