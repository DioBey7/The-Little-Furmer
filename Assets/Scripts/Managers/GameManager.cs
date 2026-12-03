using UnityEngine;
using System.IO;
using System.Collections.Generic;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

#if UNITY_EDITOR
    public bool useInspectorData = false;
    public bool resetDataOnStart = false;
#endif

    public GameData Data = new GameData();

    public bool isGameActive = false;

    private string savePath;
    private const string WebSaveKey = "LF_GameSave";
    private bool isSavePending = false;

    private void Awake()
    {
        Application.targetFrameRate = 60;
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        savePath = Path.Combine(Application.persistentDataPath, "ArcadeIdleSave.json");
        LoadData();
        LevelSpawn();
    }

    public void SetGameState(bool state)
    {
        isGameActive = state;
    }

    private void LevelSpawn()
    {
        ProgressionBootstrap.Ensure();

        // Resume Level 4 (Free Farm) if the player left the game while building there.
        if (FreeFarmManager.ShouldResume() && FreeFarmManager.Instance != null)
        {
            FreeFarmManager.Instance.Enter();
            return;
        }

        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.LoadLevel(Data.currentLevelIndex, Data.currentObjectiveProgress);
        }
    }

    public void SaveData()
    {
        if (!isSavePending)
        {
            isSavePending = true;
            Invoke(nameof(PerformSave), 2f);
        }
    }

    private void PerformSave()
    {
        // While the Free Farm is open its run data lives in Data; the file keeps the story's values.
        GameData toWrite = FreeFarmManager.IsActive ? FreeFarmManager.Instance.ComposeStorySave(Data) : Data;
        string json = JsonUtility.ToJson(toWrite, true);
#if UNITY_WEBGL && !UNITY_EDITOR
        // In the browser, files under persistentDataPath only reach IndexedDB when the page syncs
        // them, so a closed tab could lose the save. PlayerPrefs.Save() always writes through.
        PlayerPrefs.SetString(WebSaveKey, json);
        PlayerPrefs.Save();
#else
        File.WriteAllText(savePath, json);
#endif
        isSavePending = false;
    }

    public void ForceImmediateSave()
    {
        CancelInvoke(nameof(PerformSave));
        PerformSave();
    }

    public void LoadData()
    {
#if UNITY_EDITOR
        if (resetDataOnStart)
        {
            Data = new GameData();
            ForceImmediateSave();
            return;
        }

        if (useInspectorData)
        {
            ForceImmediateSave();
            return;
        }
#endif

        string saved = null;
#if UNITY_WEBGL && !UNITY_EDITOR
        saved = PlayerPrefs.GetString(WebSaveKey, null);
#endif
        if (string.IsNullOrEmpty(saved) && File.Exists(savePath)) saved = File.ReadAllText(savePath);

        GameData loaded = null;
        if (!string.IsNullOrEmpty(saved))
        {
            try { loaded = JsonUtility.FromJson<GameData>(saved); }
            catch (System.Exception e) { Debug.LogWarning("Save could not be read, starting fresh: " + e.Message); }
        }

        if (loaded != null)
        {
            Data = loaded;
        }
        else
        {
            Data = new GameData();
            ForceImmediateSave();
        }
    }

    public void ResetData()
    {
        Data = new GameData();
        ForceImmediateSave();

        if (UiManager.Instance != null)
        {
            UiManager.Instance.UpdateCashUI();
        }
    }

    public void UpdateObjectiveProgress(List<int> progress)
    {
        Data.currentObjectiveProgress.Clear();
        Data.currentObjectiveProgress.AddRange(progress);
    }

    public void CompleteLevel()
    {
        if (LevelManager.Instance != null) LevelManager.Instance.ResetCashOnNextLoad();
        Data.currentLevelIndex++;
        Data.currentObjectiveProgress.Clear();
        ForceImmediateSave();

        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.LoadLevel(Data.currentLevelIndex, Data.currentObjectiveProgress);
        }
    }

    private void OnApplicationQuit()
    {
        ForceImmediateSave();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            ForceImmediateSave();
        }
    }
}
