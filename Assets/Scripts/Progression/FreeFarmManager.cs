using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Level 4 "Free Farm": a sandbox that opens once every challenge is done. It starts from
/// Level 1's map; the player buys the land around it piece by piece and places crop plots,
/// stocks, shops, helper pads, props and nature wherever they like.
///
/// Persistence: the farm (land, placed items, cash, upgrades, helpers) is saved in PlayerPrefs
/// under its own key, so it survives reloads and is never touched by the story save.
/// While the Free Farm is open, the story's run data (cash, upgrades, helpers) is parked and
/// the save file keeps the story values; it is swapped back on the way out.
/// </summary>
public class FreeFarmManager : MonoBehaviour
{
    public static FreeFarmManager Instance { get; private set; }
    public static bool IsActive => Instance != null && Instance.active;

    public const int LevelIndex = 3;            // shown to the player as "Level 4"
    public const string SaveKey = "LF_FreeFarm_v1";
    private const string ModeKey = "LF_InFreeFarm";
    private const int StartCash = 2500;

    // ---------------- land grid ----------------
    // Level 1's fenced farm is the middle 2x3 cells; every other cell is land to buy.
    public static readonly float[] XEdges = { -47.3f, -31.3f, -15.3f, 0.7f, 16.7f, 32.7f, 48.7f };
    public static readonly float[] ZEdges = { -10.7f, 4.1f, 18.9f, 33.7f, 48.5f, 63.3f };
    public static int Cols => XEdges.Length - 1;
    public static int Rows => ZEdges.Length - 1;

    public static bool IsBaseCell(int col, int row) => (col == 2 || col == 3) && row <= 2;
    public static int CellId(int col, int row) => row * Cols + col;
    public static Rect CellRect(int col, int row) => Rect.MinMaxRect(XEdges[col], ZEdges[row], XEdges[col + 1], ZEdges[row + 1]);

    [Serializable]
    public class Placed
    {
        public int uid;
        public string id;
        public float x;
        public float z;
        public int rot;
        public bool free;
    }

    [Serializable]
    private class SaveData
    {
        public int version = 1;
        public bool started;
        public int nextUid = 1;
        public List<int> parcels = new List<int>();
        public List<Placed> placed = new List<Placed>();
        public GameData run = new GameData();
    }

    public event Action Changed;          // land or placed items changed (UI refresh)
    public event Action<int> LandBought;  // cell id

    private SaveData save;
    private GameData storyStash;
    private bool active;
    private LevelConfig config;

    private Level level;
    private Transform root;
    private Transform placedRoot;
    private Transform padsRoot;
    private Transform lawnRoot;
    private GameObject fenceObject;
    private readonly List<GameObject> walls = new List<GameObject>();
    private GameObject wallTemplate;
    private Transform forestRoot;
    private Transform propsRoot;
    private Material lawnMaterial;

    private readonly List<Rect> blockers = new List<Rect>();
    private readonly Dictionary<int, PlacedObject> placedObjects = new Dictionary<int, PlacedObject>();
    private readonly List<Renderer> decorCandidates = new List<Renderer>();

    public BuildCatalog Catalog { get; private set; }
    public Level CurrentLevel => level;
    public IEnumerable<PlacedObject> PlacedObjects => placedObjects.Values;
    public int OwnedParcelCount => save != null ? save.parcels.Count : 0;
    public static bool IsUnlocked => ChallengeManager.Instance != null && ChallengeManager.Instance.AllCompleted;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Catalog = BuildCatalog.Load();
        LoadSave();
    }

    /// <summary>True when the player left the game while in the Free Farm.</summary>
    public static bool ShouldResume() => PlayerPrefs.GetInt(ModeKey, 0) == 1 && IsUnlocked;

    // ---------------- farm name + first visit (used by the Level 4 cutscene) ----------------

    public const string FarmNameKey = "LF_FarmName";
    public static event Action FarmNameChanged;

    /// <summary>The name the player gave their farm ("" until named). Shown instead of "FREE FARM".</summary>
    public static string FarmName
    {
        get => PlayerPrefs.GetString(FarmNameKey, "");
        set
        {
            string v = (value ?? "").Trim();
            if (v.Length > 24) v = v.Substring(0, 24);
            PlayerPrefs.SetString(FarmNameKey, v);
            PlayerPrefs.Save();
            FarmNameChanged?.Invoke();
        }
    }

    public static string DisplayName => string.IsNullOrEmpty(FarmName) ? "FREE FARM" : FarmName.ToUpperInvariant();

    /// <summary>
    /// Set by the Level 4 cutscene. On the player's first visit the UI calls it with the action
    /// that opens the farm; the cutscene plays, asks for a name (FarmName) and then invokes it.
    /// </summary>
    public static Action<Action> FirstVisitHook;

    public bool HasVisited => save != null && save.started;

    /// <summary>New game: forget the farm (story data is reset by the caller).</summary>
    public void ResetAll()
    {
        if (BuildController.Instance != null) BuildController.Instance.Close();
        active = false;
        storyStash = null;
        level = null;
        placedObjects.Clear();
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.DeleteKey(ModeKey);
        PlayerPrefs.DeleteKey(FarmNameKey);
        PlayerPrefs.Save();
        LoadSave();
        FarmNameChanged?.Invoke();
    }

    // ---------------- mode switching ----------------

    public void Enter()
    {
        if (!IsUnlocked) return;
        if (LevelManager.Instance == null || GameManager.Instance == null)
        {
            // Called from GameManager.Awake before the level manager woke up: try next frame.
            StartCoroutine(EnterNextFrame());
            return;
        }

        if (!active)
        {
            GameData data = GameManager.Instance.Data;
            storyStash = Clone(data);
            if (!save.started)
            {
                save.started = true;
                save.run = new GameData { currentCash = StartCash };
            }
            CopyRun(save.run, data);
            active = true;
        }

        PlayerPrefs.SetInt(ModeKey, 1);
        PlayerPrefs.Save();
        config = BuildConfig();
        LevelManager.Instance.LoadFreeFarm(config);
    }

    private System.Collections.IEnumerator EnterNextFrame()
    {
        yield return null;
        if (LevelManager.Instance != null && GameManager.Instance != null) Enter();
    }

    public void ExitToStory()
    {
        if (!active || GameManager.Instance == null) return;
        GameData data = GameManager.Instance.Data;
        CopyRun(data, save.run);
        WriteSave();
        if (storyStash != null) CopyRun(storyStash, data);
        storyStash = null;
        active = false;
        level = null;
        placedObjects.Clear();
        PlayerPrefs.SetInt(ModeKey, 0);
        PlayerPrefs.Save();
        GameManager.Instance.ForceImmediateSave();
        LevelManager.Instance.LoadLevel(data.currentLevelIndex, data.currentObjectiveProgress);
    }

    /// <summary>GameManager writes the story values to its file while the Free Farm is open.</summary>
    public GameData ComposeStorySave(GameData live)
    {
        CopyRun(live, save.run);
        WriteSave();
        if (storyStash == null) return live;
        GameData story = Clone(live);
        CopyRun(storyStash, story);
        return story;
    }

    private static void CopyRun(GameData from, GameData to)
    {
        to.currentCash = from.currentCash;
        to.backpackUpgradeLevel = from.backpackUpgradeLevel;
        to.aiCapacityUpgradeLevel = from.aiCapacityUpgradeLevel;
        to.unlockedAreas = new List<int>(from.unlockedAreas ?? new List<int>());
        to.areaProgress = Clone(from.areaProgress);
        to.stockUpgrades = Clone(from.stockUpgrades);
        to.fieldUpgrades = Clone(from.fieldUpgrades);
        to.purchasedAiWorkers = Clone(from.purchasedAiWorkers);
    }

    private static GameData Clone(GameData d) => JsonUtility.FromJson<GameData>(JsonUtility.ToJson(d));

    private static List<T> Clone<T>(List<T> list) where T : class
    {
        var result = new List<T>();
        if (list == null) return result;
        foreach (var item in list) result.Add(JsonUtility.FromJson<T>(JsonUtility.ToJson(item)));
        return result;
    }

    private LevelConfig BuildConfig()
    {
        List<LevelConfig> levels = LevelManager.Instance.masterLevelData.levels;
        LevelConfig first = levels[0];
        LevelConfig last = levels[levels.Count - 1];

        // Settings from the last level (fuller upgrade ladders), map from Level 1.
        LevelConfig cfg = JsonUtility.FromJson<LevelConfig>(JsonUtility.ToJson(last));
        cfg.levelPrefab = first.levelPrefab;
        cfg.inspectorObjectives = new List<Level.LevelObjective>();
        cfg.fieldAreasToUnlock = new List<UnlockableAreaConfig>();
        cfg.factoryAreasToUnlock = new List<UnlockableAreaConfig>();
        cfg.stockAreasToUnlock = new List<UnlockableAreaConfig>();
        cfg.generalAreasToUnlock = new List<UnlockableAreaConfig>();

        // Every shop recipe from every level, so any shop the player places knows what it makes.
        var recipes = new List<FactorySettings.FactoryRecipeConfig>();
        var seen = new HashSet<ItemType>();
        foreach (LevelConfig lc in levels)
        {
            foreach (var r in lc.factorySettings.factoryRecipes)
            {
                if (seen.Add(r.factoryOutputType)) recipes.Add(r);
            }
        }
        cfg.factorySettings.factoryRecipes = recipes;
        cfg.stockAndMarketSettings.delayBetweenCustomerSpawns = Mathf.Min(first.stockAndMarketSettings.delayBetweenCustomerSpawns, 8f);
        cfg.availableItemTypes = new List<ItemType> { ItemType.Tomato, ItemType.Carrot };
        return cfg;
    }

    // ---------------- level setup (called by LevelManager) ----------------

    public void SetupLevel(Level lvl)
    {
        level = lvl;
        placedObjects.Clear();
        decorCandidates.Clear();
        blockers.Clear();
        walls.Clear();

        Transform t = lvl.transform;
        root = new GameObject("FreeFarm").transform;
        root.SetParent(t, false);
        placedRoot = new GameObject("Placed").transform; placedRoot.SetParent(root, false);
        padsRoot = new GameObject("LandPads").transform; padsRoot.SetParent(root, false);
        lawnRoot = new GameObject("Lawn").transform; lawnRoot.SetParent(root, false);

        Transform decor = t.Find("Decor_Idle");
        forestRoot = decor != null ? decor.Find("Forest") : null;
        propsRoot = decor != null ? decor.Find("Props") : null;
        Transform lawn = decor != null ? decor.Find("Ground/Lawn") : null;
        lawnMaterial = Catalog != null && Catalog.lawnMaterial != null ? Catalog.lawnMaterial
            : (lawn != null && lawn.TryGetComponent(out Renderer lr) ? lr.sharedMaterial : null);

        // Every piece of Level 1 dressing except the ground itself (trees, bushes, rocks, props).
        foreach (Transform top in t)
        {
            if (!top.name.StartsWith("Decor")) continue;           // Decor_Idle, Decor_Nature...
            foreach (Transform group in top)
            {
                if (top == decor && group.name == "Ground") continue;
                decorCandidates.AddRange(group.GetComponentsInChildren<Renderer>(true));
            }
            foreach (Renderer r in top.GetComponents<Renderer>()) decorCandidates.Add(r);
        }

        Transform borders = t.Find("Borders");
        if (borders != null)
        {
            Transform wallN = borders.Find("WallN");
            if (wallN != null)
            {
                wallTemplate = Instantiate(wallN.gameObject, root);
                wallTemplate.name = "WallTemplate";
                wallTemplate.SetActive(false);
            }
            borders.gameObject.SetActive(false);
        }

        CollectBlockers(t, decor);
        RefreshLand();

        // Re-create what the player built.
        foreach (Placed p in save.placed)
        {
            BuildItem item = Catalog != null ? Catalog.Get(p.id) : null;
            if (item == null || item.prefab == null) continue;
            SpawnPlaced(item, p, false);
        }
        RefreshDecor();

        config.availableItemTypes = ComputeCustomerItems();
    }

    /// <summary>Stations and paths of the base map: nothing may be built on them.</summary>
    private void CollectBlockers(Transform levelRoot, Transform decor)
    {
        void AddBounds(Transform tr, float pad)
        {
            bool any = false; Bounds b = default;
            foreach (Renderer r in tr.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (any) blockers.Add(Rect.MinMaxRect(b.min.x - pad, b.min.z - pad, b.max.x + pad, b.max.z + pad));
        }

        if (level.fields != null)
            foreach (Field f in level.fields)
                if (f != null) foreach (var area in f.cropAreas) if (area.areaRoot != null) AddBounds(area.areaRoot, 0.4f);
        if (level.stockAreas != null) foreach (StockArea s in level.stockAreas) if (s != null) AddBounds(s.transform, 0.4f);
        if (level.factoryAreas != null) foreach (FactoryArea f in level.factoryAreas) if (f != null) AddBounds(f.transform, 0.4f);
        if (level.marketArea != null) AddBounds(level.marketArea.transform.parent != null ? level.marketArea.transform.parent : level.marketArea.transform, 0.4f);

        foreach (Transform child in levelRoot)
        {
            if (child.name.EndsWith("Props") && child != decor) AddBounds(child, 0.3f);
        }

        if (decor != null)
        {
            Transform ground = decor.Find("Ground");
            if (ground != null)
            {
                foreach (Transform g in ground)
                {
                    if (!g.name.StartsWith("Road")) continue;
                    if (g.TryGetComponent(out Renderer r)) blockers.Add(Rect.MinMaxRect(r.bounds.min.x, r.bounds.min.z, r.bounds.max.x, r.bounds.max.z));
                }
            }
        }

        // The customer lane from the gate to the market stays clear.
        if (level.customerSpawnPoint != null && level.marketArea != null)
        {
            Vector3 a = level.customerSpawnPoint.position, b = level.marketArea.transform.position;
            blockers.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x) - 2.5f, Mathf.Min(a.z, b.z) - 2f, Mathf.Max(a.x, b.x) + 2.5f, Mathf.Max(a.z, b.z) + 1f));
        }
    }

    // ---------------- land ----------------

    public bool IsOwned(int col, int row)
    {
        if (col < 0 || row < 0 || col >= Cols || row >= Rows) return false;
        return IsBaseCell(col, row) || save.parcels.Contains(CellId(col, row));
    }

    public bool IsOwnedPoint(float x, float z)
    {
        int col = Array.FindLastIndex(XEdges, e => e <= x);
        int row = Array.FindLastIndex(ZEdges, e => e <= z);
        if (col < 0 || row < 0 || col >= Cols || row >= Rows) return false;
        return IsOwned(col, row);
    }

    public int NextLandPrice()
    {
        // $1K, $2.8K, $5.2K, $8K, $11.2K ... $117K for the last plot: early land is cheap enough
        // to buy from the starting farm, later land needs the shops and helpers running.
        int n = save.parcels.Count;
        float price = 1000f * Mathf.Pow(n + 1, 1.5f);
        return Mathf.RoundToInt(price / 100f) * 100;
    }

    public bool CanBuy(int col, int row)
    {
        if (IsOwned(col, row) || col < 0 || row < 0 || col >= Cols || row >= Rows) return false;
        return IsOwned(col - 1, row) || IsOwned(col + 1, row) || IsOwned(col, row - 1) || IsOwned(col, row + 1);
    }

    public void BuyLand(int col, int row)
    {
        if (!CanBuy(col, row)) return;
        save.parcels.Add(CellId(col, row));
        RefreshLand();
        DressNewLand(col, row);
        WriteSave();
        Rect r = CellRect(col, row);
        if (FxManager.Instance != null) FxManager.Instance.PlayFx("UnlockArea", new Vector3(r.center.x, 0.2f, r.center.y));
        PlayBuildFx(Catalog != null ? Catalog.fxSparkle : null, new Vector3(r.center.x, 0.5f, r.center.y), 1.2f);
        LandBought?.Invoke(CellId(col, row));
        Changed?.Invoke();
    }

    /// <summary>Owned-land bounds, for the build camera.</summary>
    public Rect OwnedBounds()
    {
        bool any = false; Rect b = default;
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                if (!IsOwned(c, r)) continue;
                Rect cr = CellRect(c, r);
                if (!any) { b = cr; any = true; }
                else b = Rect.MinMaxRect(Mathf.Min(b.xMin, cr.xMin), Mathf.Min(b.yMin, cr.yMin), Mathf.Max(b.xMax, cr.xMax), Mathf.Max(b.yMax, cr.yMax));
            }
        return b;
    }

    private void RefreshLand()
    {
        if (root == null) return;

        // Lawn on bought land, trees cleared from it.
        for (int i = lawnRoot.childCount - 1; i >= 0; i--) Destroy(lawnRoot.GetChild(i).gameObject);
        pathRects.Clear();
        var owned = new List<Rect>();
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                if (!IsOwned(c, r)) continue;
                Rect cell = CellRect(c, r);
                owned.Add(cell);
                if (IsBaseCell(c, r) || lawnMaterial == null) continue;
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(quad.GetComponent<Collider>());
                quad.name = "Lawn_" + c + "_" + r;
                quad.transform.SetParent(lawnRoot, false);
                quad.transform.position = new Vector3(cell.center.x, 0.012f, cell.center.y);
                quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(cell.width + 0.05f, cell.height + 0.05f, 1f);
                var mr = quad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = lawnMaterial;
                AddPath(c, r);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

        BuildFence();
        BuildPads();
        RefreshDecor();
        BuildWilds();
    }

    private readonly List<Rect> pathRects = new List<Rect>();

    /// <summary>
    /// Bought land comes with a dirt lane through it (side plots continue Level 1's avenue),
    /// so the farm stays walkable and tidy however the player fills it.
    /// </summary>
    private void AddPath(int c, int r)
    {
        if (Catalog == null || Catalog.pathMaterial == null) return;
        Rect cell = CellRect(c, r);
        Rect path;
        bool side = c <= 1 || c >= Cols - 2;
        if (side)
        {
            float z = r == 1 ? 11.2f : cell.center.y;
            float x0 = cell.xMin, x1 = cell.xMax;
            if (r == 1 && c == 1) x1 = -12.6f;          // join the avenue inside the old fence
            if (r == 1 && c == Cols - 2) x0 = 14.2f;
            path = Rect.MinMaxRect(x0, z - 1.2f, x1, z + 1.2f);
        }
        else
        {
            float x = cell.center.x;
            path = Rect.MinMaxRect(x - 1.2f, cell.yMin, x + 1.2f, cell.yMax);
        }
        pathRects.Add(path);
        PathQuad(path, 0.2f, 0.016f, Catalog.pathEdgeMaterial);
        PathQuad(path, 0f, 0.02f, Catalog.pathMaterial);
    }

    private void PathQuad(Rect r, float grow, float y, Material m)
    {
        if (m == null) return;
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = "Path";
        q.transform.SetParent(lawnRoot, false);
        q.transform.position = new Vector3(r.center.x, y, r.center.y);
        q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = new Vector3(r.width + grow * 2f, r.height + grow * 2f, 1f);
        var mr = q.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static readonly string[] EdgeTrees = { "tree_round", "tree_tall", "tree_round", "tree_pine" };
    private static readonly string[] Scatter = { "flowers_pink", "flowers_yellow", "flowers_white", "bush", "bush_round", "rock", "grass" };

    /// <summary>
    /// New land arrives dressed like the rest of the farm: a row of trees along its outer fence
    /// and a few flowers, bushes and a rock. They are the player's to keep, move or clear
    /// (clearing them is free but pays nothing back).
    /// </summary>
    private void DressNewLand(int c, int r)
    {
        if (Catalog == null) return;
        Rect cell = CellRect(c, r);
        var rng = new System.Random(c * 131 + r * 977 + 5);

        void Try(string id, float x, float z)
        {
            BuildItem it = Catalog.Get(id);
            if (it == null || it.prefab == null) return;
            var pos = new Vector3(Mathf.Round(x * 2f) / 2f, 0f, Mathf.Round(z * 2f) / 2f);
            int rot = rng.Next(4);
            if (!IsPlacementValid(it, pos, rot, null)) return;
            var p = new Placed { uid = save.nextUid++, id = id, x = pos.x, z = pos.z, rot = rot, free = true };
            save.placed.Add(p);
            SpawnPlaced(it, p, false);
        }

        const float inset = 2.2f;
        if (!IsOwned(c, r + 1)) for (float x = cell.xMin + 3f; x < cell.xMax - 2f; x += 4.6f) Try(EdgeTrees[rng.Next(EdgeTrees.Length)], x, cell.yMax - inset);
        if (!IsOwned(c, r - 1)) for (float x = cell.xMin + 3f; x < cell.xMax - 2f; x += 4.6f) Try(EdgeTrees[rng.Next(EdgeTrees.Length)], x, cell.yMin + inset);
        if (!IsOwned(c - 1, r)) for (float z = cell.yMin + 3f; z < cell.yMax - 2f; z += 4.6f) Try(EdgeTrees[rng.Next(EdgeTrees.Length)], cell.xMin + inset, z);
        if (!IsOwned(c + 1, r)) for (float z = cell.yMin + 3f; z < cell.yMax - 2f; z += 4.6f) Try(EdgeTrees[rng.Next(EdgeTrees.Length)], cell.xMax - inset, z);
        for (int i = 0; i < 6; i++)
            Try(Scatter[rng.Next(Scatter.Length)], cell.xMin + 3f + (float)rng.NextDouble() * (cell.width - 6f), cell.yMin + 3f + (float)rng.NextDouble() * (cell.height - 6f));

        RefreshDecor();
        if (CustomerManager.Instance != null) AfterChange();
    }

    private readonly List<GameObject> wildChunks = new List<GameObject>();
    private static readonly string[] WildTrees = { "tree_round", "tree_tall", "tree_pine", "tree_round", "bush", "bush_round" };

    /// <summary>
    /// Level 1's forest ring only wraps the original farm. Farther out (and past the edge of the
    /// grid) the farm is framed with more forest so bought land never opens onto bare grass.
    /// Built as a few combined meshes (no shadows) so it costs a handful of draw calls.
    /// </summary>
    private void BuildWilds()
    {
        foreach (var c in wildChunks) if (c != null) { Destroy(c.GetComponent<MeshFilter>().sharedMesh); Destroy(c); }
        wildChunks.Clear();
        if (Catalog == null) return;

        var parts = new List<(Mesh mesh, Matrix4x4 local)>[WildTrees.Length];
        Material mat = null;
        for (int i = 0; i < WildTrees.Length; i++)
        {
            parts[i] = new List<(Mesh, Matrix4x4)>();
            BuildItem it = Catalog.Get(WildTrees[i]);
            if (it == null || it.prefab == null) continue;
            foreach (MeshFilter mf in it.prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                parts[i].Add((mf.sharedMesh, it.prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix));
                if (mat == null && mf.TryGetComponent(out MeshRenderer mr)) mat = mr.sharedMaterial;
            }
        }

        var batch = new List<CombineInstance>();
        int verts = 0;
        void Flush()
        {
            if (batch.Count == 0) return;
            var mesh = new Mesh { name = "FreeFarmWilds" };
            mesh.CombineMeshes(batch.ToArray(), true, true);
            var go = new GameObject("Wilds");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wildChunks.Add(go);
            batch.Clear();
            verts = 0;
        }

        float cw = XEdges[1] - XEdges[0], ch = ZEdges[1] - ZEdges[0];
        for (int col = -1; col <= Cols; col++)
            for (int row = -1; row <= Rows; row++)
            {
                bool inGrid = col >= 0 && row >= 0 && col < Cols && row < Rows;
                if (inGrid && IsOwned(col, row)) continue;
                // Cells next to the original farm already have Level 1's forest.
                bool nearBase = col >= 1 && col <= Cols - 2 && row <= Rows - 2;
                if (nearBase) continue;
                if (row == -1 && col >= 1 && col <= Cols - 2) continue; // south ring is Level 1's
                float x0 = XEdges[0] + (col) * cw, z0 = ZEdges[0] + (row) * ch;
                var rng = new System.Random(col * 7919 + row * 104729 + 17);
                for (float gx = 2.2f; gx < cw; gx += 4.4f)
                    for (float gz = 2.2f; gz < ch; gz += 4.4f)
                    {
                        if (rng.NextDouble() < 0.18) continue;
                        int kind = rng.Next(WildTrees.Length);
                        if (parts[kind].Count == 0) continue;
                        float x = x0 + gx + (float)(rng.NextDouble() - 0.5) * 2.6f;
                        float z = z0 + gz + (float)(rng.NextDouble() - 0.5) * 2.6f;
                        float s = 0.85f + (float)rng.NextDouble() * 0.35f;
                        Matrix4x4 m = Matrix4x4.TRS(new Vector3(x, 0f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * s);
                        foreach (var (mesh, local) in parts[kind])
                        {
                            if (verts + mesh.vertexCount > 60000) Flush();
                            batch.Add(new CombineInstance { mesh = mesh, transform = m * local });
                            verts += mesh.vertexCount;
                        }
                    }
                Flush(); // one mesh per cell, so the camera culls what it cannot see
            }
    }

    private void BuildFence()
    {
        if (fenceObject != null) Destroy(fenceObject);
        foreach (var w in walls) if (w != null) Destroy(w);
        walls.Clear();

        var combine = new List<CombineInstance>();
        Mesh fenceMesh = Catalog != null ? Catalog.fenceMesh : null;
        float spacing = Catalog != null ? Catalog.fenceSpacing : 1.03f;
        Vector3 fScale = Catalog != null ? Catalog.fenceScale : Vector3.one * 0.48f;

        void Edge(Vector3 a, Vector3 b, bool gate)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            Vector3 n = dir / len;
            // The fence model runs along its local X axis with its pivot at one end.
            Quaternion rot = Quaternion.LookRotation(n) * Quaternion.Euler(0f, -90f, 0f);
            Vector3 mc = fenceMesh != null ? fenceMesh.bounds.center : Vector3.zero;
            if (fenceMesh != null)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(len / spacing));
                float step = len / count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = a + n * (step * (i + 0.5f));
                    if (gate && p.x > -2.1f && p.x < 3.5f) continue; // keep Level 1's road gate open
                    var ci = new CombineInstance
                    {
                        mesh = fenceMesh,
                        transform = Matrix4x4.TRS(p, rot, new Vector3(fScale.x * step / spacing, fScale.y, fScale.z)) * Matrix4x4.Translate(new Vector3(-mc.x, 0f, -mc.z))
                    };
                    combine.Add(ci);
                }
            }
            if (wallTemplate != null)
            {
                GameObject w = Instantiate(wallTemplate, root);
                w.name = "Wall";
                w.SetActive(true);
                w.transform.position = (a + b) * 0.5f + Vector3.up * 1f;
                w.transform.rotation = Quaternion.LookRotation(n);
                w.transform.localScale = Vector3.one;
                if (w.TryGetComponent(out BoxCollider bc))
                {
                    bc.center = Vector3.zero;
                    bc.size = new Vector3(0.3f, 2f, len + 0.3f);
                }
                walls.Add(w);
            }
        }

        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                if (!IsOwned(c, r)) continue;
                Rect cell = CellRect(c, r);
                if (!IsOwned(c, r - 1)) Edge(new Vector3(cell.xMin, 0, cell.yMin), new Vector3(cell.xMax, 0, cell.yMin), r == 0);
                if (!IsOwned(c, r + 1)) Edge(new Vector3(cell.xMin, 0, cell.yMax), new Vector3(cell.xMax, 0, cell.yMax), false);
                if (!IsOwned(c - 1, r)) Edge(new Vector3(cell.xMin, 0, cell.yMin), new Vector3(cell.xMin, 0, cell.yMax), false);
                if (!IsOwned(c + 1, r)) Edge(new Vector3(cell.xMax, 0, cell.yMin), new Vector3(cell.xMax, 0, cell.yMax), false);
            }

        if (combine.Count == 0) return;
        // One combined mesh for the whole fence: a single draw call on WebGL.
        var mesh = new Mesh { name = "FreeFarmFence", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.CombineMeshes(combine.ToArray(), true, true);
        fenceObject = new GameObject("Fence");
        fenceObject.transform.SetParent(root, false);
        fenceObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = fenceObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Catalog != null ? Catalog.fenceMaterial : null;
    }

    private void BuildPads()
    {
        for (int i = padsRoot.childCount - 1; i >= 0; i--) Destroy(padsRoot.GetChild(i).gameObject);
        if (Catalog == null || Catalog.landPadPrefab == null) return;

        int price = NextLandPrice();
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                if (!CanBuy(c, r)) continue;
                // Pad sits on owned land, just inside the edge shared with the plot for sale.
                Rect target = CellRect(c, r);
                Vector3 pos; Quaternion facing = Quaternion.identity; bool alongX;
                if (IsOwned(c, r - 1)) { pos = new Vector3(target.center.x, 0.1f, target.yMin - 1.9f); alongX = true; }
                else if (IsOwned(c, r + 1)) { pos = new Vector3(target.center.x, 0.1f, target.yMax + 1.9f); alongX = true; }
                else if (IsOwned(c - 1, r)) { pos = new Vector3(target.xMin - 1.9f, 0.1f, target.center.y); alongX = false; }
                else { pos = new Vector3(target.xMax + 1.9f, 0.1f, target.center.y); alongX = false; }

                pos = NudgePad(pos, alongX);
                GameObject pad = Instantiate(Catalog.landPadPrefab, pos, facing, padsRoot);
                pad.name = "LandPad_" + c + "_" + r;
                if (pad.TryGetComponent(out LandPad lp)) lp.Setup(c, r, price);
            }
    }

    // Slide a pad along its edge if a station already stands there.
    private Vector3 NudgePad(Vector3 pos, bool alongX)
    {
        for (int step = 0; step < 16; step++)
        {
            float off = (step % 2 == 0 ? 1 : -1) * ((step + 1) / 2) * 1.5f;
            Vector3 cand = alongX ? new Vector3(pos.x + off, pos.y, pos.z) : new Vector3(pos.x, pos.y, pos.z + off);
            if (PadFree(cand)) return cand;
        }
        return pos;
    }

    private bool PadFree(Vector3 p)
    {
        Rect r = Rect.MinMaxRect(p.x - 1.4f, p.z - 1.4f, p.x + 1.4f, p.z + 1.4f);
        foreach (Rect b in blockers) if (b.Overlaps(r)) return false;
        foreach (var po in placedObjects.Values) if (po != null && po.Footprint.Overlaps(r)) return false;
        return IsOwnedPoint(p.x, p.z);
    }

    public IEnumerable<Rect> PadRects()
    {
        if (padsRoot == null) yield break;
        foreach (Transform pad in padsRoot)
        {
            Vector3 p = pad.position;
            yield return Rect.MinMaxRect(p.x - 2.2f, p.z - 2.2f, p.x + 2.2f, p.z + 2.2f);
        }
    }

    // ---------------- building ----------------

    public int Cash => UiManager.Instance != null ? UiManager.Instance.CurrentCash : 0;

    public int CountPlaced(string id)
    {
        int n = 0;
        foreach (var p in save.placed) if (p.id == id) n++;
        return n;
    }

    public bool IsAtLimit(BuildItem item) => item.unique && CountPlaced(item.id) > 0;

    public static Rect FootprintAt(BuildItem item, Vector3 pos, int rot)
    {
        Vector2 s = item.size;
        if (rot % 2 == 1) s = new Vector2(s.y, s.x);
        return new Rect(pos.x - s.x * 0.5f, pos.z - s.y * 0.5f, s.x, s.y);
    }

    /// <summary>Checks a footprint: on owned land, off the base stations/paths, clear of other builds.</summary>
    public bool IsPlacementValid(BuildItem item, Vector3 pos, int rot, PlacedObject ignore)
    {
        if (IsUpgradePad(item) && FindPadTarget(item, pos, ignore) == null) return false;
        Rect fp = FootprintAt(item, pos, rot);
        for (int i = 0; i <= 2; i++)
            for (int j = 0; j <= 2; j++)
            {
                float x = Mathf.Lerp(fp.xMin + 0.05f, fp.xMax - 0.05f, i * 0.5f);
                float z = Mathf.Lerp(fp.yMin + 0.05f, fp.yMax - 0.05f, j * 0.5f);
                if (!IsOwnedPoint(x, z)) return false;
                // Keep a walkway along the fence.
                if (!IsOwnedPoint(x + 0.6f, z) || !IsOwnedPoint(x - 0.6f, z) || !IsOwnedPoint(x, z + 0.6f) || !IsOwnedPoint(x, z - 0.6f)) return false;
            }

        Rect shrunk = Rect.MinMaxRect(fp.xMin + 0.05f, fp.yMin + 0.05f, fp.xMax - 0.05f, fp.yMax - 0.05f);
        foreach (Rect b in blockers) if (b.Overlaps(shrunk)) return false;
        foreach (Rect b in PadRects()) if (b.Overlaps(shrunk)) return false;
        foreach (Rect b in pathRects) if (b.Overlaps(shrunk)) return false;
        foreach (var po in placedObjects.Values)
        {
            if (po == null || po == ignore) continue;
            if (po.Footprint.Overlaps(shrunk)) return false;
        }
        return true;
    }

    public PlacedObject Build(BuildItem item, Vector3 pos, int rot)
    {
        if (item == null || item.prefab == null) return null;
        if (IsAtLimit(item) || Cash < item.price) return null;
        if (!IsPlacementValid(item, pos, rot, null)) return null;

        UiManager.Instance.SpendCash(item.price);
        var p = new Placed { uid = save.nextUid++, id = item.id, x = pos.x, z = pos.z, rot = rot };
        save.placed.Add(p);
        PlacedObject po = SpawnPlaced(item, p, true);
        AfterChange();
        return po;
    }

    public void Move(PlacedObject po, Vector3 pos, int rot)
    {
        if (po == null) return;
        Placed p = save.placed.Find(x => x.uid == po.Uid);
        if (p == null) return;
        p.x = pos.x; p.z = pos.z; p.rot = rot;
        po.transform.SetPositionAndRotation(new Vector3(pos.x, 0f, pos.z), Quaternion.Euler(0f, rot * 90f, 0f));
        po.Rotation = rot;
        po.RefreshFootprint();
        LinkPad(po);
        RefreshDecor();
        AfterChange();
    }

    // ---------------- upgrade pads (stock / crop plot) ----------------

    private readonly Dictionary<BuildItem, int> padKind = new Dictionary<BuildItem, int>();
    public const float PadReach = 6.5f;

    /// <summary>0 = not a pad, 1 = stock upgrade, 2 = crop plot upgrade.</summary>
    public int PadKind(BuildItem item)
    {
        if (item == null || item.prefab == null) return 0;
        if (!padKind.TryGetValue(item, out int k))
        {
            k = item.prefab.GetComponentInChildren<StockUpgradeArea>(true) != null ? 1
              : item.prefab.GetComponentInChildren<FieldUpgradeArea>(true) != null ? 2 : 0;
            padKind[item] = k;
        }
        return k;
    }

    public bool IsUpgradePad(BuildItem item) => PadKind(item) != 0;

    private bool IsLinked(Component target, PlacedObject ignore)
    {
        foreach (var po in placedObjects.Values)
            if (po != null && po != ignore && po.LinkTarget == target) return true;
        return false;
    }

    /// <summary>The closest stock or upgradable crop plot within reach that has no upgrade pad yet.</summary>
    public Component FindPadTarget(BuildItem item, Vector3 pos, PlacedObject ignore)
    {
        if (level == null) return null;
        int kind = PadKind(item);
        Component best = null; float bestD = PadReach;
        Vector2 p = new Vector2(pos.x, pos.z);
        if (kind == 1)
        {
            foreach (StockArea s in level.stockAreas)
            {
                if (s == null || IsLinked(s, ignore)) continue;
                Vector3 c = s.fillPoint != null ? s.fillPoint.position : s.transform.position;
                float d = Vector2.Distance(p, new Vector2(c.x, c.z));
                if (d < bestD) { bestD = d; best = s; }
            }
        }
        else if (kind == 2)
        {
            foreach (Field f in level.fields)
            {
                if (f == null || f.cropAreas.Count == 0 || f.cropAreas[0].dirtPoints.Count <= 4 || IsLinked(f, ignore)) continue;
                Transform root = f.cropAreas[0].areaRoot != null ? f.cropAreas[0].areaRoot : f.transform;
                Vector3 c = root.position;
                PlacedObject owner = f.GetComponentInParent<PlacedObject>();
                if (owner != null) c = new Vector3(owner.Footprint.center.x, 0f, owner.Footprint.center.y);
                float d = Vector2.Distance(p, new Vector2(c.x, c.z));
                if (d < bestD) { bestD = d; best = f; }
            }
        }
        return best;
    }

    private void LinkPad(PlacedObject po)
    {
        if (!IsUpgradePad(po.Item)) return;
        Component target = FindPadTarget(po.Item, po.transform.position, po);
        po.LinkTarget = target;
        if (target is StockArea stock)
        {
            foreach (StockUpgradeArea su in po.GetComponentsInChildren<StockUpgradeArea>(true)) su.SetTarget(stock);
        }
        else if (target is Field field)
        {
            foreach (FieldUpgradeArea fu in po.GetComponentsInChildren<FieldUpgradeArea>(true)) fu.SetTarget(field, field.cropAreas[0]);
        }
    }

    public const float RefundShare = 0.75f;
    public int SellValue(PlacedObject po) => po != null && po.Item != null && !po.Free ? Mathf.RoundToInt(po.Item.price * RefundShare) : 0;

    public void Sell(PlacedObject po)
    {
        if (po == null) return;
        int refund = SellValue(po);
        // An upgrade pad goes with the stock / plot it upgrades.
        Component[] targets = { po.GetComponentInChildren<StockArea>(true), po.GetComponentInChildren<Field>(true) };
        var pads = new List<PlacedObject>();
        foreach (var other in placedObjects.Values)
            if (other != null && other != po && other.LinkTarget != null && Array.IndexOf(targets, other.LinkTarget) >= 0) pads.Add(other);
        foreach (var pad in pads)
        {
            refund += SellValue(pad);
            save.placed.RemoveAll(x => x.uid == pad.Uid);
            placedObjects.Remove(pad.Uid);
            Destroy(pad.gameObject);
        }
        save.placed.RemoveAll(x => x.uid == po.Uid);
        placedObjects.Remove(po.Uid);
        Unregister(po.gameObject);
        PlayBuildFx(Catalog != null ? Catalog.fxRemove : null, po.transform.position, Mathf.Clamp(Mathf.Max(po.Footprint.width, po.Footprint.height) * 0.45f, 0.8f, 2.6f));
        Destroy(po.gameObject);
        if (refund > 0 && UiManager.Instance != null) UiManager.Instance.AddCash(refund);
        RefreshDecor();
        AfterChange();
    }

    private void AfterChange()
    {
        if (CustomerManager.Instance != null)
        {
            List<ItemType> items = ComputeCustomerItems();
            CustomerManager.Instance.availableItemTypes = items;
            if (config != null) config.availableItemTypes = items;
        }
        if (GameManager.Instance != null) GameManager.Instance.SaveData();
        WriteSave();
        Changed?.Invoke();
    }

    private PlacedObject SpawnPlaced(BuildItem item, Placed p, bool animate)
    {
        GameObject go = Instantiate(item.prefab, new Vector3(p.x, 0f, p.z), Quaternion.Euler(0f, p.rot * 90f, 0f), placedRoot);
        go.name = item.id + "_" + p.uid;
        PlacedObject po = go.AddComponent<PlacedObject>();
        po.Init(item, p.uid, p.rot);
        po.Free = p.free;
        placedObjects[p.uid] = po;
        Register(go, p.uid);
        LinkPad(po);
        if (animate) RefreshDecor();

        if (animate)
        {
            // Drop in from a little above, squash on landing, then settle: a toy-like "plop".
            Vector3 s = go.transform.localScale;
            Vector3 home = go.transform.position;
            go.transform.localScale = new Vector3(s.x * 0.6f, s.y * 1.35f, s.z * 0.6f);
            go.transform.position = home + Vector3.up * 2.2f;
            DOTween.Sequence().SetTarget(go.transform)
                .Append(go.transform.DOMove(home, 0.22f).SetEase(Ease.InQuad))
                .Append(go.transform.DOScale(new Vector3(s.x * 1.18f, s.y * 0.78f, s.z * 1.18f), 0.08f))
                .Append(go.transform.DOScale(s, 0.32f).SetEase(Ease.OutElastic, 1.1f, 0.35f));
            float size = Mathf.Clamp(Mathf.Max(item.size.x, item.size.y) * 0.45f, 0.8f, 2.6f);
            DOVirtual.DelayedCall(0.22f, () =>
            {
                if (go == null) return;
                PlayBuildFx(Catalog != null ? Catalog.fxPlace : null, home, size);
                PlayBuildFx(Catalog != null ? Catalog.fxSparkle : null, home + Vector3.up * 0.6f, size * 0.35f);
                UiSkin.Play(UiSkin.Get() != null ? UiSkin.Get().sfxSparkle : null, 0.7f);
            });
        }
        return po;
    }

    // ---------------- build effects (small pool, WebGL friendly) ----------------

    private readonly Dictionary<GameObject, List<ParticleSystem>> fxPool = new Dictionary<GameObject, List<ParticleSystem>>();

    public void PlayBuildFx(GameObject prefab, Vector3 pos, float scale)
    {
        if (prefab == null) return;
        if (!fxPool.TryGetValue(prefab, out var list)) { list = new List<ParticleSystem>(); fxPool[prefab] = list; }
        ParticleSystem ps = null;
        foreach (var p in list) if (p != null && !p.IsAlive(true)) { ps = p; break; }
        if (ps == null)
        {
            if (list.Count >= 6) ps = list[0];
            else
            {
                GameObject go = Instantiate(prefab, transform);
                ps = go.GetComponent<ParticleSystem>() ?? go.GetComponentInChildren<ParticleSystem>();
                if (ps == null) { Destroy(go); return; }
                foreach (var sub in go.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = sub.main;
                    main.loop = false;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    main.stopAction = ParticleSystemStopAction.None;
                }
                list.Add(ps);
            }
        }
        ps.transform.SetPositionAndRotation(pos + Vector3.up * 0.15f, Quaternion.identity);
        ps.transform.localScale = Vector3.one * scale;
        ps.gameObject.SetActive(true);
        ps.Clear(true);
        ps.Play(true);
    }

    // Placed stations join the managers so customers, helpers and saves treat them like built-in ones.
    private void Register(GameObject go, int uid)
    {
        foreach (Field f in go.GetComponentsInChildren<Field>(true))
        {
            f.fieldIdBase = 10000 + uid * 10;
            if (level != null && !level.fields.Contains(f)) level.fields.Add(f);
            if (FieldManager.Instance != null && !FieldManager.Instance.activeFields.Contains(f)) FieldManager.Instance.activeFields.Add(f);
        }
        foreach (StockArea s in go.GetComponentsInChildren<StockArea>(true))
        {
            s.stockID = 10000 + uid;
            if (level != null && !level.stockAreas.Contains(s)) level.stockAreas.Add(s);
            if (StockManager.Instance != null && !StockManager.Instance.activeStockAreas.Contains(s)) StockManager.Instance.activeStockAreas.Add(s);
        }
        foreach (FactoryArea fa in go.GetComponentsInChildren<FactoryArea>(true))
        {
            if (level != null && !level.factoryAreas.Contains(fa)) level.factoryAreas.Add(fa);
            if (config != null) fa.SetSpeedMultiplier(config.factorySettings.overallProductionSpeedMultiplier);
        }
    }

    private void Unregister(GameObject go)
    {
        foreach (Field f in go.GetComponentsInChildren<Field>(true))
        {
            if (level != null) level.fields.Remove(f);
            if (FieldManager.Instance != null) FieldManager.Instance.activeFields.Remove(f);
        }
        foreach (StockArea s in go.GetComponentsInChildren<StockArea>(true))
        {
            if (level != null) level.stockAreas.Remove(s);
            if (StockManager.Instance != null) StockManager.Instance.activeStockAreas.Remove(s);
        }
        foreach (FactoryArea fa in go.GetComponentsInChildren<FactoryArea>(true))
        {
            if (level != null) level.factoryAreas.Remove(fa);
        }
    }

    // Trees and loose dressing (rocks, logs, flowers): cleared from bought land and hidden
    // under anything built or under a land pad. Recomputed from scratch so nothing reappears by mistake.
    private void RefreshDecor()
    {
        var bought = new List<Rect>();
        foreach (int id in save.parcels)
        {
            Rect c = CellRect(id % Cols, id / Cols);
            bought.Add(Rect.MinMaxRect(c.xMin - 1.2f, c.yMin - 1.2f, c.xMax + 1.2f, c.yMax + 1.2f));
        }
        var covers = new List<Rect>();
        foreach (var po in placedObjects.Values) if (po != null) covers.Add(Grow(po.Footprint, 0.3f));
        foreach (Rect pr in PadRects()) covers.Add(Grow(pr, 1.3f));

        foreach (Renderer r in decorCandidates)
        {
            if (r == null) continue;
            Vector3 p = r.transform.position;
            Vector2 xz = new Vector2(p.x, p.z);
            bool hide = false;
            for (int i = 0; i < bought.Count && !hide; i++) hide = bought[i].Contains(xz);
            // Big pieces (hills) whose pivot is outside but which spread over bought land.
            Bounds rb = r.bounds;
            if (!hide && (rb.size.x > 6f || rb.size.z > 6f))
            {
                Rect rr = Rect.MinMaxRect(rb.min.x + 2f, rb.min.z + 2f, rb.max.x - 2f, rb.max.z - 2f);
                for (int i = 0; i < bought.Count && !hide; i++) hide = bought[i].Overlaps(rr);
            }
            for (int i = 0; i < covers.Count && !hide; i++) hide = covers[i].Contains(xz);
            if (r.enabled == hide) r.enabled = !hide;
        }
    }

    private static Rect Grow(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);

    /// <summary>What customers may ask for: crops growing on the farm and goods its shops make.</summary>
    private List<ItemType> ComputeCustomerItems()
    {
        var set = new HashSet<ItemType>();
        if (level != null)
        {
            foreach (Field f in level.fields)
            {
                if (f == null) continue;
                foreach (var area in f.cropAreas)
                    if (area.fieldItemPrefab != null && area.fieldItemPrefab.TryGetComponent(out Item it)) set.Add(it.ItemType);
            }
            foreach (FactoryArea fa in level.factoryAreas) if (fa != null) set.Add(fa.outputItemType);
        }
        if (set.Count == 0) { set.Add(ItemType.Tomato); set.Add(ItemType.Carrot); }
        return new List<ItemType>(set);
    }

    // ---------------- persistence ----------------

    private void LoadSave()
    {
        string json = PlayerPrefs.GetString(SaveKey, "");
        save = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { save = JsonUtility.FromJson<SaveData>(json); } catch { save = null; }
        }
        if (save == null) save = new SaveData();
        if (save.parcels == null) save.parcels = new List<int>();
        if (save.placed == null) save.placed = new List<Placed>();
        if (save.run == null) save.run = new GameData { currentCash = StartCash };
    }

    private void WriteSave()
    {
        if (save == null) return;
        if (active && GameManager.Instance != null) CopyRun(GameManager.Instance.Data, save.run);
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
        PlayerPrefs.Save();
    }

    private void OnApplicationPause(bool pause) { if (pause && active) WriteSave(); }
    private void OnApplicationQuit() { if (active) WriteSave(); }
}
