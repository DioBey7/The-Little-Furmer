using UnityEngine;

/// <summary>
/// Creates the challenge system, the Free Farm and their UI at startup, so nothing in the
/// scene file has to change. GameManager calls Ensure() before the first level loads
/// (the Free Farm may need to resume); the hook below covers every other start.
/// </summary>
public static class ProgressionBootstrap
{
    private static GameObject host;

    public static void Ensure()
    {
        if (host != null) return;
        host = new GameObject("Progression");
        host.AddComponent<ChallengeManager>();
        host.AddComponent<FreeFarmManager>();
        host.AddComponent<CustomerMood>();
        host.AddComponent<BuildController>();
        host.AddComponent<ProgressionUI>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Object.FindObjectOfType<GameManager>() != null) Ensure();
    }
}
