using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lifetime challenges (achievements). Counts what the player does across every level,
/// pays a cash reward when a finished challenge is claimed, and unlocks Level 4 (Free Farm)
/// once every challenge is done.
///
/// Saved in PlayerPrefs under its own key (IndexedDB on WebGL), separate from the level save,
/// so resetting a level run never wipes it.
/// </summary>
public class ChallengeManager : MonoBehaviour
{
    public enum Stat { Harvested, Sold, Served, Produced, Earned, AreasUnlocked, Upgrades, Hired, StoryLevel, Count }

    [Serializable]
    public class Challenge
    {
        public string id;
        public string title;
        public string description;
        public Stat stat;
        public long target;
        public int reward;
    }

    [Serializable]
    private class SaveData
    {
        public int version = 1;
        public long[] stats = new long[(int)Stat.Count];
        public List<string> claimed = new List<string>();
        public List<string> announced = new List<string>();
    }

    public static ChallengeManager Instance { get; private set; }

    public const string SaveKey = "LF_Challenges_v1";

    /// <summary>Fired whenever a counter moves (the panel refreshes from this).</summary>
    public event Action Changed;
    /// <summary>Fired once, the first time a challenge reaches its target.</summary>
    public event Action<Challenge> Completed;
    /// <summary>Fired once when the last challenge completes and Level 4 opens.</summary>
    public event Action FreeFarmUnlocked;

    public readonly List<Challenge> Challenges = new List<Challenge>
    {
        new Challenge { id = "harvest_50",   title = "First Harvest",  description = "Harvest 50 crops",              stat = Stat.Harvested,     target = 50,     reward = 300 },
        new Challenge { id = "harvest_500",  title = "Green Thumb",    description = "Harvest 500 crops",             stat = Stat.Harvested,     target = 500,    reward = 3000 },
        new Challenge { id = "serve_10",     title = "Market Day",     description = "Serve 10 customers",            stat = Stat.Served,        target = 10,     reward = 500 },
        new Challenge { id = "serve_60",     title = "Crowd Pleaser",  description = "Serve 60 customers",            stat = Stat.Served,        target = 60,     reward = 3000 },
        new Challenge { id = "sell_150",     title = "Busy Seller",    description = "Sell 150 items",                stat = Stat.Sold,          target = 150,    reward = 1500 },
        new Challenge { id = "produce_25",   title = "Little Chef",    description = "Make 25 goods in shops",        stat = Stat.Produced,      target = 25,     reward = 2000 },
        new Challenge { id = "earn_10k",     title = "Piggy Bank",     description = "Earn $10K in total",            stat = Stat.Earned,        target = 10000,  reward = 1000 },
        new Challenge { id = "earn_150k",    title = "Farm Tycoon",    description = "Earn $150K in total",           stat = Stat.Earned,        target = 150000, reward = 8000 },
        new Challenge { id = "unlock_5",     title = "Land Owner",     description = "Unlock 5 farm areas",           stat = Stat.AreasUnlocked, target = 5,      reward = 2000 },
        new Challenge { id = "upgrade_5",    title = "Handy Farmer",   description = "Buy 5 upgrades",                stat = Stat.Upgrades,      target = 5,      reward = 2000 },
        new Challenge { id = "hire_3",       title = "Team Spirit",    description = "Hire 3 helpers",                stat = Stat.Hired,         target = 3,      reward = 3000 },
        new Challenge { id = "level_3",      title = "Farm Graduate",  description = "Finish Level 3",                stat = Stat.StoryLevel,    target = 3,      reward = 10000 },
    };

    private SaveData data = new SaveData();
    private bool dirty;
    private float saveTimer;
    private bool subscribedToLevel;

    public int CompletedCount { get; private set; }
    public int TotalCount => Challenges.Count;
    public bool AllCompleted => CompletedCount >= Challenges.Count;
    public int ClaimableCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Challenges.Count; i++) if (IsComplete(Challenges[i]) && !IsClaimed(Challenges[i])) n++;
            return n;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Load();
    }

    private void OnEnable()
    {
        ObjectiveManager.AnyProgress += OnObjectiveProgress;
        GameEvents.AreaUnlocked += OnAreaUnlocked;
        GameEvents.UpgradeBought += OnUpgradeBought;
        GameEvents.WorkerHired += OnWorkerHired;
    }

    private void OnDisable()
    {
        ObjectiveManager.AnyProgress -= OnObjectiveProgress;
        GameEvents.AreaUnlocked -= OnAreaUnlocked;
        GameEvents.UpgradeBought -= OnUpgradeBought;
        GameEvents.WorkerHired -= OnWorkerHired;
        if (subscribedToLevel && LevelManager.Instance != null) LevelManager.Instance.OnLevelCompleted -= OnLevelCompleted;
        Save();
    }

    private void Start()
    {
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.OnLevelCompleted += OnLevelCompleted;
            subscribedToLevel = true;
        }

        // Players who already progressed before challenges existed get credit for the levels they finished.
        if (GameManager.Instance != null) SetAtLeast(Stat.StoryLevel, GameManager.Instance.Data.currentLevelIndex);
    }

    private void Update()
    {
        if (!dirty) return;
        saveTimer -= Time.unscaledDeltaTime;
        if (saveTimer <= 0f) Save();
    }

    private void OnApplicationPause(bool pause) { if (pause) Save(); }
    private void OnApplicationQuit() { Save(); }

    // ---------------- counting ----------------

    private void OnObjectiveProgress(Level.ObjectiveType type, int amount, ItemType? item)
    {
        switch (type)
        {
            case Level.ObjectiveType.HarvestItem: Add(Stat.Harvested, amount); break;
            case Level.ObjectiveType.SellItem: Add(Stat.Sold, amount); break;
            case Level.ObjectiveType.ServeCustomer: Add(Stat.Served, amount); break;
            case Level.ObjectiveType.ProduceItem: Add(Stat.Produced, amount); break;
            case Level.ObjectiveType.EarnMoney: Add(Stat.Earned, amount); break;
        }
    }

    private void OnAreaUnlocked() => Add(Stat.AreasUnlocked, 1);
    private void OnUpgradeBought() => Add(Stat.Upgrades, 1);
    private void OnWorkerHired() => Add(Stat.Hired, 1);

    private void OnLevelCompleted()
    {
        if (FreeFarmManager.IsActive || LevelManager.Instance == null) return;
        // Levels loop after the last one; the challenge counts story levels finished.
        SetAtLeast(Stat.StoryLevel, LevelManager.Instance.CurrentLevelIndex + 1);
    }

    public long GetStat(Stat s) => data.stats[(int)s];

    public void Add(Stat s, long amount)
    {
        if (amount <= 0) return;
        data.stats[(int)s] += amount;
        MarkDirty();
    }

    public void SetAtLeast(Stat s, long value)
    {
        if (data.stats[(int)s] >= value) return;
        data.stats[(int)s] = value;
        MarkDirty();
    }

    private void MarkDirty()
    {
        if (!dirty) saveTimer = 3f;
        dirty = true;
        Evaluate(true);
        Changed?.Invoke();
    }

    // ---------------- state ----------------

    public long Progress(Challenge c) => Math.Min(GetStat(c.stat), c.target);
    public bool IsComplete(Challenge c) => GetStat(c.stat) >= c.target;
    public bool IsClaimed(Challenge c) => data.claimed.Contains(c.id);

    private void Evaluate(bool announce)
    {
        bool wasAll = AllCompleted;
        int done = 0;
        for (int i = 0; i < Challenges.Count; i++)
        {
            Challenge c = Challenges[i];
            if (!IsComplete(c)) continue;
            done++;
            if (!data.announced.Contains(c.id))
            {
                data.announced.Add(c.id);
                dirty = true;
                if (announce) Completed?.Invoke(c);
            }
        }
        CompletedCount = done;
        if (announce && !wasAll && AllCompleted) FreeFarmUnlocked?.Invoke();
    }

    /// <summary>Pays the reward for a finished challenge. Returns the amount paid (0 if not claimable).</summary>
    public int Claim(Challenge c)
    {
        if (c == null || !IsComplete(c) || IsClaimed(c)) return 0;
        data.claimed.Add(c.id);
        if (UiManager.Instance != null) UiManager.Instance.AddCash(c.reward);
        dirty = true;
        Save();
        Changed?.Invoke();
        return c.reward;
    }

    // ---------------- persistence ----------------

    private void Load()
    {
        string json = PlayerPrefs.GetString(SaveKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { data = JsonUtility.FromJson<SaveData>(json) ?? new SaveData(); }
            catch { data = new SaveData(); }
        }
        if (data.stats == null || data.stats.Length < (int)Stat.Count)
        {
            long[] grown = new long[(int)Stat.Count];
            if (data.stats != null) Array.Copy(data.stats, grown, data.stats.Length);
            data.stats = grown;
        }
        if (data.claimed == null) data.claimed = new List<string>();
        if (data.announced == null) data.announced = new List<string>();
        Evaluate(false);
    }

    public void Save()
    {
        if (data == null) return;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        dirty = false;
    }

    /// <summary>New game: forget all progress.</summary>
    public void ResetAll()
    {
        data = new SaveData();
        Evaluate(false);
        Save();
        Changed?.Invoke();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Test helper: fills every counter so Level 4 opens.</summary>
    public void DebugCompleteAll()
    {
        foreach (var c in Challenges) SetAtLeast(c.stat, c.target);
        Save();
    }

    public void DebugReset()
    {
        data = new SaveData();
        Evaluate(false);
        Save();
        Changed?.Invoke();
    }
#endif
}
