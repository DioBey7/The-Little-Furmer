using System.Collections.Generic;
using UnityEngine;

public enum BuildCategory { Crops, Stocks, Shops, Helpers, Nature, Props, Upgrades, Perks }

[System.Serializable]
public class BuildItem
{
    public string id;
    public string title;
    public BuildCategory category;
    public int price;
    public GameObject prefab;
    public Sprite icon;
    [Tooltip("Only one of these may stand on the farm (hire pads spawn their own workers).")]
    public bool unique;
    [Tooltip("Footprint in metres (x by z) before rotation.")]
    public Vector2 size = new Vector2(2f, 2f);
}

/// <summary>
/// Everything the player can place in Level 4 (Free Farm), plus the shared pieces the
/// sandbox needs (land pad, fence, lawn). Lives in Resources so it loads without scene wiring.
/// </summary>
[CreateAssetMenu(fileName = "LF_BuildCatalog", menuName = "LittleFurmer/Build Catalog")]
public class BuildCatalog : ScriptableObject
{
    public List<BuildItem> items = new List<BuildItem>();
    public GameObject landPadPrefab;
    public Mesh fenceMesh;
    public Material fenceMaterial;
    public Vector3 fenceScale = new Vector3(0.48f, 0.48f, 0.48f);
    public float fenceSpacing = 1.03f;
    public Material lawnMaterial;
    public Material pathMaterial;
    public Material pathEdgeMaterial;
    [Header("Build effects (pooled)")]
    public GameObject fxPlace;      // dust puff when something lands
    public GameObject fxSparkle;    // little shine on a new build
    public GameObject fxRemove;     // poof when something is removed
    public Material ghostValidMaterial;
    public Material ghostInvalidMaterial;

    private Dictionary<string, BuildItem> lookup;

    public BuildItem Get(string id)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, BuildItem>();
            foreach (var it in items) if (it != null && !string.IsNullOrEmpty(it.id)) lookup[it.id] = it;
        }
        return id != null && lookup.TryGetValue(id, out var item) ? item : null;
    }

    private static BuildCatalog cached;
    public static BuildCatalog Load()
    {
        if (cached == null) cached = Resources.Load<BuildCatalog>("LF_BuildCatalog");
        return cached;
    }
}
