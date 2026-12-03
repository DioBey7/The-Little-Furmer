using UnityEngine;

/// <summary>
/// Level dressing (trees, flowers, rocks) is spawned with the level prefab, so build-time static
/// batching never sees it. Combining it once at start keeps the draw-call count low on WebGL.
/// </summary>
public class StaticDecor : MonoBehaviour
{
    private void Start()
    {
        // Solid dressing gets its NavMesh blockers while the meshes are still separate.
        Level level = GetComponentInParent<Level>();
        PropBlockers.Apply(transform, level != null ? level.transform : transform.root);
        StaticBatchingUtility.Combine(gameObject);
    }
}
