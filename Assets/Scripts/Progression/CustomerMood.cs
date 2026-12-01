using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Free Farm customer happiness. Served customers lift it (more when served quickly), customers
/// who give up lower it. Happiness sets how often customers come, how many queue at once and how
/// much they pay, so a well-run farm grows faster. Perks (permanent) and boosters (timed) bought
/// in the build menu push it up. Saved in PlayerPrefs with the rest of the Free Farm.
/// Only active inside the Free Farm; the story levels are untouched.
/// </summary>
public class CustomerMood : MonoBehaviour
{
    public static CustomerMood Instance { get; private set; }
    public const string SaveKey = "LF_FarmMood_v1";

    public class Perk
    {
        public string id, title, description;
        public int price;
        public bool booster;        // timed (or instant) and can be bought again
        public float duration;      // seconds, 0 = instant
        public Func<UiSkin, Sprite> icon;
    }

    [Serializable]
    private class SaveData
    {
        public float happiness = 60f;
        public List<string> perks = new List<string>();
        public List<string> boostIds = new List<string>();
        public List<float> boostLeft = new List<float>();
        public List<string> buyIds = new List<string>();
        public List<int> buyCounts = new List<int>();
    }

    public readonly List<Perk> Perks = new List<Perk>
    {
        new Perk { id = "comfy",   title = "Shady Benches",  description = "Customers wait 40% longer",             price = 12000, icon = s => s.iconBench },
        new Perk { id = "greeter", title = "Friendly Greeter", description = "Unhappy customers hurt half as much", price = 15000, icon = s => s.iconSmile },
        new Perk { id = "badge",   title = "Fresh Badge",    description = "Happy customers count 50% more",        price = 18000, icon = s => s.iconBadge },
        new Perk { id = "music",   title = "Music Box",      description = "Happiness never drops below 30%",       price = 25000, icon = s => s.iconMusic },
        new Perk { id = "samples", title = "Free Samples",   description = "Customers pay 50% more for 3 min",      price = 6000, booster = true, duration = 180f, icon = s => s.iconSamples },
        new Perk { id = "flyers",  title = "Flyers",         description = "Twice as many customers for 3 min",     price = 5000, booster = true, duration = 180f, icon = s => s.iconFlyer },
        new Perk { id = "treats",  title = "Happy Treats",   description = "+20% happiness right away",             price = 8000, booster = true, duration = 0f, icon = s => s.iconTreat },
    };

    public event Action Changed;
    public event Action<bool> CustomerReacted; // true = happy

    private SaveData data;
    private bool applied;
    private float saveTimer, tickTimer;

    public float Happiness => data.happiness;
    public float Happiness01 => data.happiness / 100f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Load();
    }

    private void OnEnable() { CustomerAI.CustomerLeft += OnCustomerLeft; }
    private void OnDisable() { CustomerAI.CustomerLeft -= OnCustomerLeft; ResetEffects(); Save(); }
    private void OnApplicationPause(bool p) { if (p) Save(); }
    private void OnApplicationQuit() { Save(); }

    // ---------------- reactions ----------------

    private void OnCustomerLeft(bool served, float patienceLeft)
    {
        if (!FreeFarmManager.IsActive) return;
        if (served)
        {
            float gain = 3f + (patienceLeft > 0.5f ? 2f : 0f);
            if (Has("badge")) gain *= 1.5f;
            AddHappiness(gain);
        }
        else
        {
            AddHappiness(Has("greeter") ? -4f : -8f);
        }
        CustomerReacted?.Invoke(served);
    }

    private void AddHappiness(float delta)
    {
        float floor = Has("music") ? 30f : 0f;
        data.happiness = Mathf.Clamp(data.happiness + delta, floor, 100f);
        saveTimer = 2f;
        Changed?.Invoke();
    }

    // ---------------- perks ----------------

    public Perk Get(string id) => Perks.Find(p => p.id == id);
    public bool Has(string id) => data.perks.Contains(id);

    public float BoostLeft(string id)
    {
        int i = data.boostIds.IndexOf(id);
        return i >= 0 ? data.boostLeft[i] : 0f;
    }

    private int Buys(string id)
    {
        int i = data.buyIds.IndexOf(id);
        return i >= 0 ? data.buyCounts[i] : 0;
    }

    /// <summary>Boosters get dearer each time (up to 3x) so they stay a choice, not a habit.</summary>
    public int PriceOf(Perk p)
    {
        if (!p.booster) return p.price;
        float m = Mathf.Min(3f, 1f + 0.25f * Buys(p.id));
        return Mathf.RoundToInt(p.price * m / 100f) * 100;
    }

    public bool CanBuy(Perk p)
    {
        if (p == null || !FreeFarmManager.IsActive || UiManager.Instance == null) return false;
        if (!p.booster && Has(p.id)) return false;
        if (p.booster && p.duration > 0f && BoostLeft(p.id) > 0f) return false;
        if (p.id == "treats" && data.happiness >= 99.5f) return false;
        return UiManager.Instance.CurrentCash >= PriceOf(p);
    }

    public bool Buy(Perk p)
    {
        if (!CanBuy(p)) return false;
        UiManager.Instance.SpendCash(PriceOf(p));
        if (p.booster)
        {
            int bi = data.buyIds.IndexOf(p.id);
            if (bi < 0) { data.buyIds.Add(p.id); data.buyCounts.Add(1); } else data.buyCounts[bi]++;
            if (p.duration > 0f)
            {
                int i = data.boostIds.IndexOf(p.id);
                if (i < 0) { data.boostIds.Add(p.id); data.boostLeft.Add(p.duration); } else data.boostLeft[i] = p.duration;
            }
            if (p.id == "treats") AddHappiness(20f);
        }
        else
        {
            data.perks.Add(p.id);
            if (p.id == "music") AddHappiness(0f); // applies the floor at once
        }
        Save();
        Changed?.Invoke();
        return true;
    }

    // ---------------- effects ----------------

    private void Update()
    {
        if (!FreeFarmManager.IsActive)
        {
            if (applied) ResetEffects();
            return;
        }

        // Boosters count down while the game runs (paused menus stop them).
        bool expired = false;
        for (int i = data.boostLeft.Count - 1; i >= 0; i--)
        {
            data.boostLeft[i] -= Time.deltaTime;
            if (data.boostLeft[i] <= 0f) { data.boostLeft.RemoveAt(i); data.boostIds.RemoveAt(i); expired = true; }
        }
        if (expired) Changed?.Invoke();

        tickTimer -= Time.unscaledDeltaTime;
        if (tickTimer <= 0f) { tickTimer = 0.5f; Apply(); }

        if (saveTimer > 0f) { saveTimer -= Time.unscaledDeltaTime; if (saveTimer <= 0f) Save(); }
    }

    public float PayMultiplier => Mathf.Lerp(0.75f, 1.35f, Happiness01) * (BoostLeft("samples") > 0f ? 1.5f : 1f);
    public float TrafficMultiplier => Mathf.Lerp(0.6f, 1.45f, Happiness01) * (BoostLeft("flyers") > 0f ? 2f : 1f);

    private void Apply()
    {
        applied = true;
        CustomerAI.RewardMultiplier = PayMultiplier;
        CustomerAI.PatienceMultiplier = Has("comfy") ? 1.4f : 1f;

        CustomerManager cm = CustomerManager.Instance;
        LevelConfig cfg = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelConfig : null;
        if (cm != null && cfg != null)
        {
            float baseInterval = cfg.stockAndMarketSettings.delayBetweenCustomerSpawns;
            cm.spawnInterval = Mathf.Max(2f, baseInterval / TrafficMultiplier);
            cm.maxActiveCustomers = Mathf.RoundToInt(Mathf.Lerp(3f, 7f, Happiness01)) + (BoostLeft("flyers") > 0f ? 2 : 0);
        }
    }

    private void ResetEffects()
    {
        applied = false;
        CustomerAI.RewardMultiplier = 1f;
        CustomerAI.PatienceMultiplier = 1f;
    }

    // ---------------- persistence ----------------

    private void Load()
    {
        string json = PlayerPrefs.GetString(SaveKey, "");
        data = null;
        if (!string.IsNullOrEmpty(json)) { try { data = JsonUtility.FromJson<SaveData>(json); } catch { data = null; } }
        if (data == null) data = new SaveData();
        if (data.perks == null) data.perks = new List<string>();
        if (data.boostIds == null || data.boostLeft == null || data.boostIds.Count != data.boostLeft.Count) { data.boostIds = new List<string>(); data.boostLeft = new List<float>(); }
        if (data.buyIds == null || data.buyCounts == null || data.buyIds.Count != data.buyCounts.Count) { data.buyIds = new List<string>(); data.buyCounts = new List<int>(); }
    }

    public void Save()
    {
        if (data == null) return;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        saveTimer = 0f;
    }

    /// <summary>New game: forget everything.</summary>
    public void ResetAll()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        data = new SaveData();
        ResetEffects();
        Changed?.Invoke();
    }
}
