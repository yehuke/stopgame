using UnityEngine;

// 씬에 아무것도 없어도 Play를 누르면 게임이 자동으로 만들어진다.
public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        if (Object.FindAnyObjectByType<GameController>() != null) return;
        new GameObject("StopGame").AddComponent<GameController>();
    }
}
