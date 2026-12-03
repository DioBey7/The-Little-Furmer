using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Solid scenery (trees, buildings, sheds, wagons, wells, barrels, sacks, crates, benches, logs,
/// rocks, fences, signs...) blocks the player, the helpers and the customers.
/// Everyone moves on the baked NavMesh, which ignores the dressing that was placed later, so each
/// solid prop gets a carving NavMeshObstacle when a level loads. Flat or soft dressing (flowers,
/// grass, plants, roads, ground) stays walk-through, and nothing is blocked where the game needs
/// the player or a helper to stand: crop beds, pads, stock and sell points, customer queues.
/// No prefab or scene is changed.
/// </summary>
public class PropBlockers : MonoBehaviour
{
    // Mesh / object names that are always walk-through.
    private static readonly string[] SoftWords =
    {
        "flower", "grass", "plant", "mushroom", "ground", "road", "lawn", "path", "hill", "water",
        "pond", "quad", "plane", "leaf", "leaves", "clover", "carpet", "rug", "dirt", "soil",
        "crop", "carrot", "tomato", "garlic", "onion", "potato", "fx", "shadow", "decal", "label",
        "ribbon", "fill", "text", "arrow", "circle", "pad"
    };

    // Groups that are skipped as a whole: the forest ring sits outside the fenced play area,
    // and the border fence already has its own wall colliders.
    private static readonly string[] SkipGroups = { "Forest", "Borders" };

    private const float MinFootprint = 0.45f; // smaller props (buckets, small baskets) stay walk-through
    private const float MinHeight = 0.3f;     // flat props stay walk-through
    private const float TrunkRadius = 0.38f;  // trees block at the trunk, the canopy is walk-under
    private const float FenceThickness = 0.32f;
    private const float KeepClear = 0.35f;    // margin kept free around anything the game needs to reach

    private static PropBlockers instance;
    private Object processedLevel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("PropBlockers");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PropBlockers>();
    }

    private void Update()
    {
        LevelManager lm = LevelManager.Instance;
        Level level = lm != null ? lm.currentLevelInstance : null;
        if (level == null || level == processedLevel) return;
        processedLevel = level;
        Apply(level.transform);
    }

    /// <summary>Adds the blockers under root (safe to call again: blocked props are skipped).</summary>
    public static int Apply(Transform root) => Apply(root, root);

    /// <summary>Blocks the props under part, keeping the level's pads and beds (under level) clear.</summary>
    public static int Apply(Transform part, Transform level)
    {
        if (part == null) return 0;
        if (level == null) level = part;
        Transform root = part;
        List<Bounds> keepClear = CollectKeepClear(level);
        int added = 0;
        var seen = new HashSet<Transform>();

        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
            Transform t = r.transform;
            if (!seen.Add(t) || InSkippedGroup(t, level) || IsSoft(t, mf.sharedMesh.name)) continue;
            if (IsGameplayObject(t)) continue;
            if (t.GetComponentInParent<NavMeshObstacle>(true) != null || t.GetComponentInChildren<NavMeshObstacle>(true) != null) continue;
            // Already merged by static batching: the real shape is gone (StaticDecor blocks first).
            if (mf.sharedMesh.name.StartsWith("Combined Mesh")) continue;

            Bounds wb = r.bounds;
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                wb = WorldBounds(t, mf.sharedMesh.bounds);
            float foot = Mathf.Max(wb.size.x, wb.size.z);
            if (foot < MinFootprint || wb.size.y < MinHeight) continue;

            string n = (t.name + " " + mf.sharedMesh.name).ToLowerInvariant();
            if (n.Contains("tree") || n.Contains("pine"))
                added += AddTrunk(t, wb, keepClear);
            else if (n.Contains("fence"))
                added += AddFence(t, mf.sharedMesh, keepClear);
            else
                added += AddBox(t, mf.sharedMesh.bounds, 0.85f, keepClear);
        }
        return added;
    }

    // ---------------- what to block ----------------

    private static bool InSkippedGroup(Transform t, Transform root)
    {
        for (Transform p = t; p != null && p != root; p = p.parent)
            foreach (string g in SkipGroups)
                if (p.name == g) return true;
        return false;
    }

    private static bool IsSoft(Transform t, string mesh)
    {
        string n = (t.name + " " + mesh).ToLowerInvariant();
        foreach (string w in SoftWords)
            if (n.Contains(w)) return true;
        return false;
    }

    // Items, workers and customers move around: never turn them into obstacles.
    private static bool IsGameplayObject(Transform t)
    {
        return t.GetComponentInParent<Item>(true) != null
            || t.GetComponentInParent<NavMeshAgent>(true) != null
            || t.GetComponentInParent<Canvas>(true) != null;
    }

    // Places the player or a helper must reach: every trigger (pads, crop beds, stock and sell
    // points, shops), crop dirt points and the customer queue points.
    private static List<Bounds> CollectKeepClear(Transform root)
    {
        var list = new List<Bounds>();
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (!c.isTrigger) continue;
            Bounds b = c.bounds;
            if (!c.enabled || !c.gameObject.activeInHierarchy) b = ColliderBoundsInactive(c);
            if (b.size.x > 40f || b.size.z > 40f) continue; // level-wide volumes
            // The inner part of a pad or bed must stay walkable; its rim may touch a fence.
            list.Add(new Bounds(b.center, new Vector3(b.size.x * 0.6f, b.size.y, b.size.z * 0.6f)));
        }
        foreach (Field f in root.GetComponentsInChildren<Field>(true))
            foreach (Field.CropArea a in f.cropAreas)
                foreach (Transform d in a.dirtPoints)
                    if (d != null) list.Add(new Bounds(d.position, new Vector3(1.2f + KeepClear * 2f, 2f, 1.2f + KeepClear * 2f)));
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("QueuePoint") || t.name.StartsWith("DeliveryPoint") || t.name.StartsWith("CustomerExit") || t.name.StartsWith("CustomerSpawn"))
                list.Add(new Bounds(t.position, new Vector3(1.2f + KeepClear * 2f, 2f, 1.2f + KeepClear * 2f)));
        return list;
    }

    private static Bounds ColliderBoundsInactive(Collider c)
    {
        Transform t = c.transform;
        switch (c)
        {
            case BoxCollider bx: return WorldBounds(t, new Bounds(bx.center, bx.size));
            case SphereCollider s: return WorldBounds(t, new Bounds(s.center, Vector3.one * s.radius * 2f));
            case CapsuleCollider cp: return WorldBounds(t, new Bounds(cp.center, new Vector3(cp.radius * 2f, cp.height, cp.radius * 2f)));
            case MeshCollider m when m.sharedMesh != null: return WorldBounds(t, m.sharedMesh.bounds);
        }
        return new Bounds(t.position, Vector3.zero);
    }

    private static Bounds WorldBounds(Transform t, Bounds local)
    {
        Vector3 c = local.center, e = local.extents;
        var b = new Bounds(t.TransformPoint(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            b.Encapsulate(t.TransformPoint(c + corner));
        }
        return b;
    }

    private static bool Blocks(Bounds obstacle, List<Bounds> keepClear)
    {
        obstacle.Expand(new Vector3(0f, 100f, 0f));
        foreach (Bounds k in keepClear)
        {
            Bounds kk = k;
            kk.Expand(new Vector3(0f, 100f, 0f));
            if (obstacle.Intersects(kk)) return true;
        }
        return false;
    }

    // ---------------- obstacle shapes ----------------

    private static NavMeshObstacle NewObstacle(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var o = go.AddComponent<NavMeshObstacle>();
        o.carving = true;
        o.carveOnlyStationary = true;
        o.carvingMoveThreshold = 0.1f;
        return o;
    }

    private static int AddTrunk(Transform t, Bounds wb, List<Bounds> keepClear)
    {
        // The trunk is at the pivot for these models; fall back to the footprint centre.
        Vector3 c = Mathf.Abs(t.position.x - wb.center.x) < wb.extents.x && Mathf.Abs(t.position.z - wb.center.z) < wb.extents.z
            ? t.position : wb.center;
        var trunk = new Bounds(new Vector3(c.x, wb.min.y + 1f, c.z), new Vector3(TrunkRadius * 2f, 2f, TrunkRadius * 2f));
        if (Blocks(trunk, keepClear)) return 0;
        NavMeshObstacle o = NewObstacle(t, "Blocker");
        o.transform.position = trunk.center;
        o.transform.rotation = Quaternion.identity;
        SetWorldScaleOne(o.transform);
        o.shape = NavMeshObstacleShape.Capsule;
        o.center = Vector3.zero;
        o.radius = TrunkRadius;
        o.height = 2f;
        return 1;
    }

    private static int AddBox(Transform t, Bounds local, float shrink, List<Bounds> keepClear)
    {
        Bounds w = WorldBounds(t, local);
        Vector3 s = w.size;
        var box = new Bounds(w.center, new Vector3(s.x * shrink, s.y, s.z * shrink));
        if (Blocks(box, keepClear)) return 0;
        NavMeshObstacle o = NewObstacle(t, "Blocker");
        o.shape = NavMeshObstacleShape.Box;
        o.center = local.center;
        o.size = new Vector3(local.size.x * shrink, Mathf.Max(local.size.y, 0.5f), local.size.z * shrink);
        return 1;
    }

    // Fence models can be one straight run or an L-shaped corner: block each run on its own so
    // the open sides of a crop bed stay open.
    private static int AddFence(Transform t, Mesh mesh, List<Bounds> keepClear)
    {
        Bounds lb = mesh.bounds;
        Vector3[] v = mesh.vertices;
        if (v.Length == 0) return 0;
        Vector3 ls = t.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x)), sz = Mathf.Max(0.0001f, Mathf.Abs(ls.z));

        // Which axis is "up" in mesh space (some models are rotated -90 on X).
        Vector3 up = t.InverseTransformDirection(Vector3.up);
        int upAxis = Mathf.Abs(up.y) >= Mathf.Abs(up.z) ? (Mathf.Abs(up.y) >= Mathf.Abs(up.x) ? 1 : 0) : (Mathf.Abs(up.z) >= Mathf.Abs(up.x) ? 2 : 0);
        int a0 = upAxis == 0 ? 1 : 0, a1 = upAxis == 2 ? 1 : 2;

        float min0 = lb.min[a0], max0 = lb.max[a0], min1 = lb.min[a1], max1 = lb.max[a1];
        float len0 = max0 - min0, len1 = max1 - min1;
        float thick0 = FenceThickness / (a0 == 0 ? sx : a0 == 2 ? sz : 1f);
        float thick1 = FenceThickness / (a1 == 2 ? sz : a1 == 0 ? sx : 1f);

        // A straight run: thin in one direction.
        if (len0 < thick0 * 2.5f || len1 < thick1 * 2.5f)
            return AddBox(t, lb, 1f, keepClear);

        // Count vertices close to each edge.
        int n = v.Length, eMin0 = 0, eMax0 = 0, eMin1 = 0, eMax1 = 0;
        float band0 = len0 * 0.15f, band1 = len1 * 0.15f;
        foreach (Vector3 p in v)
        {
            if (p[a0] - min0 < band0) eMin0++;
            if (max0 - p[a0] < band0) eMax0++;
            if (p[a1] - min1 < band1) eMin1++;
            if (max1 - p[a1] < band1) eMax1++;
        }
        int added = 0;
        float share = 0.2f * n;
        if (eMin0 > share) added += FenceRun(t, lb, a0, min0 + band0 * 0.5f, band0, keepClear);
        if (eMax0 > share) added += FenceRun(t, lb, a0, max0 - band0 * 0.5f, band0, keepClear);
        if (eMin1 > share) added += FenceRun(t, lb, a1, min1 + band1 * 0.5f, band1, keepClear);
        if (eMax1 > share) added += FenceRun(t, lb, a1, max1 - band1 * 0.5f, band1, keepClear);
        return added;
    }

    private static int FenceRun(Transform t, Bounds lb, int axis, float at, float band, List<Bounds> keepClear)
    {
        Vector3 c = lb.center, s = lb.size;
        c[axis] = at;
        s[axis] = band;
        var local = new Bounds(c, s);
        return AddBox(t, local, 1f, keepClear);
    }

    private static void SetWorldScaleOne(Transform t)
    {
        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(p.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(p.y)), 1f / Mathf.Max(0.0001f, Mathf.Abs(p.z)));
    }
}
