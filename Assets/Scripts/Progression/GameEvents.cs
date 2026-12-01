using System;

/// <summary>
/// Small global hooks for things the challenge system counts. Stations raise these;
/// ChallengeManager listens. Keeps the gameplay scripts free of progression logic.
/// </summary>
public static class GameEvents
{
    public static event Action AreaUnlocked;
    public static event Action UpgradeBought;
    public static event Action WorkerHired;
    /// <summary>The player chose NEW GAME: every save was wiped and Level 1 reloaded.</summary>
    public static event Action NewGameStarted;
    public static void RaiseNewGameStarted() => NewGameStarted?.Invoke();

    public static void RaiseAreaUnlocked() => AreaUnlocked?.Invoke();
    public static void RaiseUpgradeBought() => UpgradeBought?.Invoke();
    public static void RaiseWorkerHired() => WorkerHired?.Invoke();
}
