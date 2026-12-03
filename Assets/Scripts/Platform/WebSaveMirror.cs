using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Keeps the player's progress when the game is closed in the browser and when a new build is
/// uploaded to itch.io.
/// On WebGL, PlayerPrefs (the story save, tutorials, challenges, Free Farm, settings) live in
/// IndexedDB under a folder named after the page URL, and itch.io gives every upload a new URL.
/// This copies the game's keys to localStorage (shared by every upload on the same site) a few
/// times a minute and when the tab is hidden or closed, and puts them back on a first start
/// that has no progress. Does nothing outside the WebGL player.
/// </summary>
public class WebSaveMirror : MonoBehaviour
{
    private const string StorageKey = "TheLittleFurmer/prefs_v1";
    private const float Interval = 4f;

    // Every PlayerPrefs key the game writes.
    private static readonly string[] StringKeys =
    {
        "LF_GameSave", "LF_Challenges_v1", "LF_FarmMood_v1", "LF_FreeFarm_v1", "LF_FarmName",
    };
    private static readonly string[] IntKeys =
    {
        "LF_HasSave", "LF_IntroSeen", "LF_FarmIntroSeen", "LF_InFreeFarm",
        "TutorialCompleted_Lvl0", "TutorialCompleted_Lvl1", "TutorialCompleted_Lvl2", "TutorialCompleted_Lvl3",
        "TutorialCompleted_Lvl4", "TutorialCompleted_Lvl5", "TutorialCompleted_Lvl6", "TutorialCompleted_Lvl7",
        "TutorialCompleted_Lvl8", "TutorialCompleted_Lvl9",
    };
    private static readonly string[] FloatKeys = { "MusicVol", "SFXVol" };

    [Serializable]
    private class Snapshot
    {
        public List<string> keys = new List<string>();
        public List<string> kinds = new List<string>(); // s, i, f
        public List<string> values = new List<string>();
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int LFStorage_Save(string key, string value);
    [DllImport("__Internal")] private static extern string LFStorage_Load(string key);
    [DllImport("__Internal")] private static extern void LFStorage_OnPageHide(Action callback);

    private static WebSaveMirror instance;
    private string lastWritten;
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        try { RestoreIfNeeded(); }
        catch (Exception e) { Debug.LogWarning("[WebSaveMirror] restore failed: " + e.Message); }

        var go = new GameObject("WebSaveMirror");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WebSaveMirror>();
        LFStorage_OnPageHide(OnPageHide);
    }

    [AOT.MonoPInvokeCallback(typeof(Action))]
    private static void OnPageHide()
    {
        // GameManager saves on a short delay: write now so closing the tab loses nothing.
        if (GameManager.Instance != null) GameManager.Instance.ForceImmediateSave();
        PlayerPrefs.Save();
        if (instance != null) instance.Backup(true);
    }

    private void Update()
    {
        timer += Time.unscaledDeltaTime;
        if (timer < Interval) return;
        timer = 0f;
        Backup(false);
    }

    private void Backup(bool force)
    {
        string json = JsonUtility.ToJson(Take());
        if (!force && json == lastWritten) return;
        if (LFStorage_Save(StorageKey, json) == 1) lastWritten = json;
    }

    private static void RestoreIfNeeded()
    {
        // Progress already here (same upload, same browser): nothing to do.
        if (PlayerPrefs.HasKey("LF_GameSave") || PlayerPrefs.HasKey("LF_HasSave")) return;
        string json = LFStorage_Load(StorageKey);
        if (string.IsNullOrEmpty(json)) return;
        Snapshot s = JsonUtility.FromJson<Snapshot>(json);
        if (s == null || s.keys == null) return;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        for (int i = 0; i < s.keys.Count && i < s.kinds.Count && i < s.values.Count; i++)
        {
            switch (s.kinds[i])
            {
                case "s": PlayerPrefs.SetString(s.keys[i], s.values[i]); break;
                case "i": if (int.TryParse(s.values[i], System.Globalization.NumberStyles.Integer, ci, out int iv)) PlayerPrefs.SetInt(s.keys[i], iv); break;
                case "f": if (float.TryParse(s.values[i], System.Globalization.NumberStyles.Float, ci, out float fv)) PlayerPrefs.SetFloat(s.keys[i], fv); break;
            }
        }
        PlayerPrefs.Save();
        Debug.Log("[WebSaveMirror] progress restored from this site's backup (" + s.keys.Count + " keys)");
    }
#endif

    private static Snapshot Take()
    {
        var s = new Snapshot();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (string k in StringKeys)
            if (PlayerPrefs.HasKey(k)) { s.keys.Add(k); s.kinds.Add("s"); s.values.Add(PlayerPrefs.GetString(k)); }
        foreach (string k in IntKeys)
            if (PlayerPrefs.HasKey(k)) { s.keys.Add(k); s.kinds.Add("i"); s.values.Add(PlayerPrefs.GetInt(k).ToString(ci)); }
        foreach (string k in FloatKeys)
            if (PlayerPrefs.HasKey(k)) { s.keys.Add(k); s.kinds.Add("f"); s.values.Add(PlayerPrefs.GetFloat(k).ToString("R", ci)); }
        return s;
    }
}
