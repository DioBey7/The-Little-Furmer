using UnityEngine;

/// <summary>
/// Makes Grandpa Whiskers move like an old mouse on top of his idle / walk clips: a gentle
/// stoop, a slow head bob and nods while he talks, a waving arm, a little chuckle bounce and
/// a cane tap. Everything is layered on the animated bones in LateUpdate and blended by weights,
/// so it never fights the Animator.
/// </summary>
[DisallowMultipleComponent]
public class GrandpaActor : MonoBehaviour
{
    [Range(0f, 25f)] public float stoop = 11f;      // degrees the back bends forward
    public bool talking;
    public bool waving;
    public bool walking;

    private Animator anim;
    private Transform spine, chest, neck, head, lArm, lFore, lHand, rArm;
    private float talkW, waveW, chuckleT = -1f, nodT = -1f, walkW;
    private float seed;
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

    private void LateUpdate()
    {
        if (anim == null || head == null) return;
        if (!facePlaced && Time.frameCount > spawnFrame + 1) PlaceFace();
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime + seed;
        talkW = Mathf.MoveTowards(talkW, talking ? 1f : 0f, dt * 4f);
        waveW = Mathf.MoveTowards(waveW, waving ? 1f : 0f, dt * 3f);
        walkW = Mathf.MoveTowards(walkW, walking ? 1f : 0f, dt * 3f);

        Vector3 right = transform.right;
        Vector3 fwd = transform.forward;

        // Old-man stoop: lower back and chest lean forward, the head lifts back up to look ahead.
        float bend = stoop * (1f + walkW * 0.4f);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(bend * 0.45f, right) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis(bend * 0.55f, right) * chest.rotation;
        if (neck != null) neck.rotation = Quaternion.AngleAxis(-bend * 0.5f, right) * neck.rotation;

        // Head: slow idle sway, lively bobbing while talking.
        float sway = Mathf.Sin(t * 0.9f) * 3f;
        float talkBob = (Mathf.Sin(t * 8.5f) * 3.5f + Mathf.Sin(t * 5.3f) * 2f) * talkW;
        float talkTilt = Mathf.Sin(t * 2.1f) * 5f * talkW;
        float nod = 0f;
        if (nodT >= 0f)
        {
            nodT += dt;
            nod = Mathf.Sin(Mathf.Clamp01(nodT / 0.7f) * Mathf.PI) * 14f;
            if (nodT > 0.7f) nodT = -1f;
        }
        head.rotation = Quaternion.AngleAxis(talkBob + nod - bend * 0.25f, right) *
                        Quaternion.AngleAxis(sway + talkTilt, fwd) * head.rotation;

        // Chuckle: quick shoulder shakes that fade out.
        if (chuckleT >= 0f)
        {
            chuckleT += dt;
            float k = Mathf.Clamp01(1f - chuckleT / 0.9f);
            float shake = Mathf.Sin(chuckleT * 28f) * 4f * k;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(shake, right) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(-shake * 1.5f - 6f * k, right) * head.rotation;
            if (chuckleT > 0.9f) chuckleT = -1f;
        }

        // Wave with the free (left) paw: aim the upper arm out and up, the forearm up, and swing it.
        if (waveW > 0.001f && lArm != null && lFore != null && lHand != null)
        {
            float w = Mathf.SmoothStep(0f, 1f, waveW);
            Vector3 up = transform.up;
            Vector3 side = -right;   // the character's left
            Vector3 armDir = (lFore.position - lArm.position).normalized;
            Vector3 armWant = (side * 0.55f + up * 0.75f + fwd * 0.25f).normalized;
            lArm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(armDir, armWant), w) * lArm.rotation;
            float swing = Mathf.Sin(t * 8f) * 30f;
            Vector3 foreDir = (lHand.position - lFore.position).normalized;
            Vector3 foreWant = Quaternion.AngleAxis(swing, fwd) * (up * 0.9f + side * 0.1f).normalized;
            lFore.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(foreDir, foreWant), w) * lFore.rotation;
        }

        // Keep the cane arm close to the body so the stick stays near the ground.
        if (rArm != null) rArm.rotation = Quaternion.AngleAxis(-8f, fwd) * rArm.rotation;
    }
}
