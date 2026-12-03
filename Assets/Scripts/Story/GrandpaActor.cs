using UnityEngine;

/// <summary>
/// Brings Grandpa Whiskers to life on top of his idle / walk clips, using the Animator's own IK:
/// he looks at whoever he talks to (head and a little body), bobs and nods while talking, waves
/// with his free paw, chuckles, and keeps a gentle old-man stoop. The cane stays in his right paw where it is
/// placed in the prefab, at the prefab's angle.
/// </summary>
[DisallowMultipleComponent]
public class GrandpaActor : MonoBehaviour
{
    [Range(0f, 25f)] public float stoop = 7f;       // degrees the back bends forward
    public bool talking;
    public bool waving;
    public bool walking;
    public Vector3? lookAt;                          // world point he looks at (null: straight ahead)

    private Animator anim;
    private Transform spine, chest, neck, head, lArm, lFore, lHand, rArm;
    private float talkW, waveW, chuckleT = -1f, nodT = -1f, walkW, lookW;
    private Vector3 lookSmoothed;
    private float seed;
    private Vector3 waveForeDir = Vector3.up;
    private Transform cane;
    private Quaternion caneRest;   // the cane's angle relative to Grandpa, as set up in the prefab
    private int spawnFrame;

    private void Awake() { Init(); }

    private void Init()
    {
        anim = GetComponent<Animator>();
        if (anim != null && anim.isHuman)
        {
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            lArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lFore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            rArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }
        seed = Random.value * 10f;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Cane") { cane = t; caneRest = Quaternion.Inverse(transform.rotation) * t.rotation; }
        spawnFrame = Time.frameCount;
    }

    /// <summary>A short "ho ho" bounce of the shoulders and head.</summary>
    public void Chuckle() { chuckleT = 0f; }

    /// <summary>One slow, deliberate nod.</summary>
    public void Nod() { nodT = 0f; }

    public void Play(string state, float fade = 0.25f)
    {
        if (anim != null && anim.isActiveAndEnabled) anim.CrossFadeInFixedTime(state, fade);
        walking = state == "Walk";
    }

    private bool facePlaced;

    /// <summary>
    /// Seats the moustache on the nose of the animated mesh (found through its texture), so it
    /// sits right whatever pose the humanoid retargeting gives the head.
    /// </summary>
    /// <summary>Editor use (portrait renders): seat the moustache on the current pose.</summary>
    public void PlaceFaceNow()
    {
        if (head == null) Init();
        if (head != null) PlaceFace();
    }

    private void PlaceFace()
    {
        facePlaced = true;
        var smrs = GetComponentsInChildren<SkinnedMeshRenderer>();
        var pts = new System.Collections.Generic.List<Vector3>();
        Vector3 nose = Vector3.zero; float noseFront = float.MinValue;
        Vector3 fwd0 = transform.forward;
        float hs = transform.lossyScale.y;
        Vector3 hb = head.position;
        foreach (var smr in smrs)
        {
            var m = new Mesh();
            smr.BakeMesh(m, true);
            Matrix4x4 M = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var vs = m.vertices;
            for (int i = 0; i < vs.Length; i++)
            {
                Vector3 w = M.MultiplyPoint3x4(vs[i]);
                pts.Add(w);
                // The nose tip: the front-most point of the head (the snout sticks out furthest).
                Vector3 d = w - hb;
                float upAmt = Vector3.Dot(d, transform.up);
                if (upAmt > 0.02f * hs && upAmt < 0.45f * hs && d.magnitude < 0.55f * hs && Vector3.Dot(w, fwd0) > noseFront) { noseFront = Vector3.Dot(w, fwd0); nose = w; }
            }
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
        }
        if (noseFront == float.MinValue) return;
        float h = 1.56f * transform.lossyScale.y;
        Vector3 r = transform.right, u = transform.up, f = transform.forward;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Stache") || t.name.Length < 8) continue;
            float side = t.name[6] == 'L' ? -1f : 1f;
            int idx = t.name[7] - '0';
            float dx = idx == 1 ? 0.017f : idx == 2 ? 0.036f : 0.054f;
            float dy = (idx == 1 ? -0.014f : idx == 2 ? -0.02f : -0.032f) + 0.036f;
            Vector3 at = nose + r * (side * dx * h) + u * (dy * h);
            // Front-most surface around that spot, so the puff rests on the muzzle.
            float best = float.MinValue; float rad = 0.014f * h;
            foreach (var p in pts)
            {
                Vector3 d = p - at;
                float along = Vector3.Dot(d, f);
                Vector3 flat = d - f * along;
                if (flat.sqrMagnitude < rad * rad && along > best) best = along;
            }
            if (best > float.MinValue) at += f * (best + 0.009f * h);
            t.position = at;
            float yaw = idx == 1 ? 18f : idx == 2 ? 35f : 50f;
            float roll = idx == 1 ? 6f : idx == 2 ? 18f : 38f;
            t.rotation = transform.rotation * Quaternion.Euler(0f, -side * yaw, -side * roll);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        talkW = Mathf.MoveTowards(talkW, talking ? 1f : 0f, dt * 4f);
        waveW = Mathf.MoveTowards(waveW, waving ? 1f : 0f, dt * 2.5f);
        walkW = Mathf.MoveTowards(walkW, walking ? 1f : 0f, dt * 3f);
        lookW = Mathf.MoveTowards(lookW, lookAt.HasValue && !walking ? 1f : 0f, dt * 2f);
        if (lookAt.HasValue) lookSmoothed = lookSmoothed == Vector3.zero ? lookAt.Value : Vector3.Lerp(lookSmoothed, lookAt.Value, dt * 6f);
        if (nodT >= 0f) { nodT += dt; if (nodT > 0.8f) nodT = -1f; }
        if (chuckleT >= 0f) { chuckleT += dt; if (chuckleT > 0.9f) chuckleT = -1f; }
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (anim == null || head == null) return;
        float t = Time.unscaledTime + seed;
        Vector3 up = transform.up, fwd = transform.forward, side = -transform.right;
        float s = transform.lossyScale.y;

        // Look at the listener; talking bobs the gaze, a nod dips it.
        Vector3 basis = lookW > 0f ? lookSmoothed : head.position + fwd * 3f;
        float bob = (Mathf.Sin(t * 7.5f) * 0.06f + Mathf.Sin(t * 4.3f) * 0.04f) * talkW;
        float nod = nodT >= 0f ? -Mathf.Sin(Mathf.Clamp01(nodT / 0.8f) * Mathf.PI) * 0.45f : 0f;
        float chuckle = chuckleT >= 0f ? Mathf.Sin(chuckleT * 24f) * 0.08f * (1f - chuckleT / 0.9f) : 0f;
        Vector3 target = basis + up * (bob + nod + chuckle) * s + transform.right * Mathf.Sin(t * 0.7f) * 0.12f * s;
        anim.SetLookAtWeight(Mathf.Max(lookW, 0.35f), 0.12f, 0.75f, 0f, 0.6f);
        anim.SetLookAtPosition(target);

        // Wave hello / goodbye with the free paw, hand up beside the head, swinging side to side.
        if (waveW > 0.001f && lArm != null)
        {
            float w = Mathf.SmoothStep(0f, 1f, waveW);
            Vector3 shoulder = lArm.position;
            // The mouse has short arms: aim within reach, so the elbow never folds the paw onto his face.
            float reach = lFore != null && lHand != null
                ? Vector3.Distance(lArm.position, lFore.position) + Vector3.Distance(lFore.position, lHand.position)
                : 0.35f * s;
            // Upper arm out to the side and up, forearm swinging left-right like a metronome.
            float swing = Mathf.Sin(t * 6.5f) * 22f;
            Vector3 elbow = shoulder + (side * 0.9f + up * 0.25f + fwd * 0.15f).normalized * reach * 0.48f;
            Vector3 foreDir = Quaternion.AngleAxis(-swing, fwd) * (up * 0.92f + side * 0.2f + fwd * 0.12f).normalized;
            Vector3 hand = elbow + foreDir * reach * 0.5f;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, hand);
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w);
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, elbow - up * 0.05f * s);
            waveForeDir = foreDir;
        }
        else
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
        }
    }

    private void LateUpdate()
    {
        if (anim == null || head == null) return;
        // The cane rides in the paw (its position follows the hand as placed in the prefab), but
        // keeps the prefab's angle to the body so the walk/idle clips never swing it into him.
        if (cane != null) cane.rotation = transform.rotation * caneRest;

        // While waving, open the paw: fingers carry on along the raised forearm, palm to the front.
        if (waveW > 0.001f && lHand != null && lFore != null)
        {
            Transform finger = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            if (finger != null)
            {
                Vector3 now = (finger.position - lHand.position).normalized;
                Quaternion straighten = Quaternion.FromToRotation(now, waveForeDir);
                lHand.rotation = Quaternion.Slerp(Quaternion.identity, straighten, Mathf.SmoothStep(0f, 1f, waveW)) * lHand.rotation;
            }
        }
        if (!facePlaced && Time.frameCount > spawnFrame + 1) PlaceFace();
        Vector3 right = transform.right;

        // Gentle old-man stoop, a little more while walking.
        float bend = stoop * (1f + walkW * 0.5f);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(bend * 0.5f, right) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis(bend * 0.5f, right) * chest.rotation;
        if (neck != null) neck.rotation = Quaternion.AngleAxis(-bend * 0.6f, right) * neck.rotation;

    }
}
