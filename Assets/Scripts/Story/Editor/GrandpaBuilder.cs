using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds Grandpa Whiskers (the retiring farm owner) from the player mouse model:
/// silver fur, a brown farmer's vest, a straw hat with a flower, a white walrus
/// moustache and a walking cane. Also renders his portrait sprite for the dialogue box and
/// the tutorial banner. Menu: Tools/Little Furmer/Build Grandpa.
/// </summary>
public static class GrandpaBuilder
{
    const string Dir = "Assets/Scripts/Story";
    const string ArtDir = "Assets/Art/Characters/Grandpa";
    const string PrefabPath = Dir + "/Resources/LF_Grandpa.prefab";
    const string PortraitPath = Dir + "/Resources/LF_GrandpaPortrait.png";
    const string Fbx = "Assets/Animations/Player Animations/Ch14_nonPBR@Happy Idle (1).fbx";

    [MenuItem("Tools/Little Furmer/Build Grandpa")]
    private static void BuildMenu()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null &&
            !EditorUtility.DisplayDialog("Rebuild Grandpa?",
                "This rebuilds LF_Grandpa from scratch and overwrites hand-made prefab changes (hat, cane...). To refresh only the portrait icon, use Render Grandpa Portrait.",
                "Rebuild", "Cancel")) return;
        Debug.Log(Build());
    }

    public static string Build()
    {
        Directory.CreateDirectory(Dir + "/Resources");
        Directory.CreateDirectory(ArtDir);
        AssetDatabase.Refresh();

        // ---------- materials ----------
        string texPath = ArtDir + "/GrandpaMouse.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        if (ti != null && ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/CharacterAsset/Ch14_Body.mat");
        Material body = MakeMat("GrandpaMouse", baseMat, Color.white);
        body.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        Material straw = MakeMat("Grandpa_Straw", null, new Color(0.93f, 0.77f, 0.47f));
        Material band = MakeMat("Grandpa_HatBand", null, new Color(0.72f, 0.24f, 0.16f));
        Material white = MakeMat("Grandpa_Whiskers", null, new Color(0.80f, 0.80f, 0.84f));
        Material wood = MakeMat("Grandpa_Cane", null, new Color(0.47f, 0.29f, 0.15f));
        Material strawDark = MakeMat("Grandpa_StrawEdge", null, new Color(0.80f, 0.62f, 0.33f));
        Material leaf = MakeMat("Grandpa_Leaf", null, new Color(0.42f, 0.68f, 0.22f));
        Material petal = MakeMat("Grandpa_Petal", null, new Color(1f, 0.97f, 0.88f));

        // ---------- animator ----------
        string ctrlPath = ArtDir + "/GrandpaWhiskers.controller";
        AssetDatabase.DeleteAsset(ArtDir + "/GrandpaMouse.controller");
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var layers = ctrl.layers;
        layers[0].iKPass = true;   // GrandpaActor looks at the player and waves through IK
        ctrl.layers = layers;
        var sm = ctrl.layers[0].stateMachine;
        foreach (var cs in sm.states.ToArray()) sm.RemoveState(cs.state);
        AddState(sm, "Idle", "Assets/Animations/CustomerAI Animations/The Boss@Idle.fbx", 0.85f, true);
        AddState(sm, "Walk", "Assets/Animations/CustomerAI Animations/The Boss@Walking.fbx", 1.15f, false);
        AddState(sm, "Happy", Fbx, 1f, false);

        // ---------- model ----------
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().First();
        var root = new GameObject("LF_Grandpa");
        var anim = root.AddComponent<Animator>();
        anim.avatar = avatar;
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(ctrlPath, ImportAssetOptions.ForceUpdate);
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "MouseModel";
        var childAnim = inst.GetComponent<Animator>(); if (childAnim) Object.DestroyImmediate(childAnim);
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.sharedMaterial = body;

        Transform head = inst.GetComponentsInChildren<Transform>().First(t => t.name == "mixamorig:Head");
        Transform hand = inst.GetComponentsInChildren<Transform>().First(t => t.name == "mixamorig:RightHand");
        Bounds b = new Bounds(root.transform.position, Vector3.zero);
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) b.Encapsulate(smr.bounds);
        float top = b.max.y;
        float h = b.size.y;
        Vector3 hp = head.position;
        float headSpan = top - hp.y;              // head bone (base of skull) to the top of the ears

        // Landmarks found through the texture (eyes, nose) and the head-weighted vertices, so the
        // accessories sit on the real face and skull whatever the bone layout is. Faces +Z.
        var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Vector3 nose0 = Landmark(smrs, new Vector2(0.184f, 1f - 0.870f), 0.03f, hp);
        BakeAll(smrs);
        Vector3 eyeA = nose0, eyeB = nose0;
        Vector3 nose = Landmark(smrs, new Vector2(0.184f, 1f - 0.870f), 0.03f, hp);
        if (eyeA.x > eyeB.x) { var tmp = eyeA; eyeA = eyeB; eyeB = tmp; }
        float cx = nose.x;
        HeadStats(smrs, head, cx, h, out float skullTop, out float skullHalfWidth, out float skullBackZ);
        landmarkLog = "eyes " + eyeA.ToString("F3") + " " + eyeB.ToString("F3") + " nose " + nose.ToString("F3")
                    + " head " + hp.ToString("F3") + " skullTop " + skullTop.ToString("F3") + " halfW " + skullHalfWidth.ToString("F3") + " backZ " + skullBackZ.ToString("F3");

        // Straw farmer's hat: a rounded crown that sits snugly on the skull between the ears,
        // a wide brim with a rolled edge, a red band and a little flower.
        float crownW = Mathf.Clamp(skullHalfWidth * 2f * 0.62f, h * 0.15f, h * 0.22f);
        float brimW = crownW * brimK;
        var hat = new GameObject("StrawHat").transform;
        hat.SetParent(head, false);
        float hatZ = Mathf.Lerp(skullBackZ, nose.z, hatZK);
        hat.position = new Vector3(cx, skullTop - h * 0.05f + h * hatLift, hatZ);
        hat.rotation = Quaternion.Euler(hatPitch, 0f, 3f);
        Prim(PrimitiveType.Cylinder, "Brim", hat, straw, Vector3.zero, new Vector3(brimW, h * 0.006f, brimW));
        Transform rimT = Prim(PrimitiveType.Cylinder, "BrimEdge", hat, strawDark, new Vector3(0, h * 0.004f, 0), new Vector3(brimW * 1.02f, brimW * 1.02f, brimW * 1.02f));
        rimT.GetComponent<MeshFilter>().sharedMesh = RingMesh();
        rimT.localScale = new Vector3(rimT.localScale.x, rimT.localScale.y * 0.45f, rimT.localScale.z);
        Prim(PrimitiveType.Cylinder, "Crown", hat, straw, new Vector3(0, h * 0.03f, 0), new Vector3(crownW, h * 0.03f, crownW));
        Prim(PrimitiveType.Sphere, "Dome", hat, straw, new Vector3(0, h * 0.06f, 0), new Vector3(crownW * 0.99f, h * 0.075f, crownW * 0.99f));
        Prim(PrimitiveType.Cylinder, "Band", hat, band, new Vector3(0, h * 0.017f, 0), new Vector3(crownW * 1.03f, h * 0.011f, crownW * 1.03f));
        Vector3 flowerAt = new Vector3(crownW * 0.47f, h * 0.02f, crownW * 0.16f);
        Prim(PrimitiveType.Sphere, "Leaf", hat, leaf, flowerAt + new Vector3(0.004f, -h * 0.004f, -h * 0.018f), new Vector3(h * 0.012f, h * 0.012f, h * 0.03f), new Vector3(0, 20, 0));
        foreach (int i in new[] { 0, 1, 2, 3, 4 })
        {
            float a = i * Mathf.PI * 2f / 5f;
            Vector3 off = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * h * 0.011f;
            Prim(PrimitiveType.Sphere, "Petal" + i, hat, petal, flowerAt + off + new Vector3(h * 0.004f, 0, 0), new Vector3(h * 0.006f, h * 0.013f, h * 0.013f));
        }
        Prim(PrimitiveType.Sphere, "FlowerHeart", hat, band, flowerAt + new Vector3(h * 0.008f, 0, 0), new Vector3(h * 0.008f, h * 0.01f, h * 0.01f));

        // The face may be skinned to a different bone than "Head": follow whichever bone moves it.
        Transform faceBone = DominantBone(smrs, new Vector2(0.184f, 1f - 0.870f), 0.03f, head);
        landmarkLog += " faceBone=" + faceBone.name;
        var face = new GameObject("Face").transform;
        face.SetParent(faceBone, false);
        face.position = Vector3.zero;
        face.rotation = Quaternion.identity;
        // Walrus moustache: three soft puffs a side sweeping out and down from under the nose.
        Vector3 st = nose + new Vector3(0f, -h * 0.01f, h * 0.002f);
        foreach (float sd in new[] { -1f, 1f })
        {
            string n = sd < 0 ? "L" : "R";
            Prim(PrimitiveType.Sphere, "Stache" + n + "1", face, white, Puff(st, sd * h * 0.022f, 0f, h), new Vector3(h * 0.056f, h * 0.03f, h * 0.034f), new Vector3(0, -sd * 18f, -sd * 6f));
            Prim(PrimitiveType.Sphere, "Stache" + n + "2", face, white, Puff(st, sd * h * 0.05f, -h * 0.007f, h), new Vector3(h * 0.05f, h * 0.026f, h * 0.03f), new Vector3(0, -sd * 35f, -sd * 18f));
            Prim(PrimitiveType.Sphere, "Stache" + n + "3", face, white, Puff(st, sd * h * 0.075f, -h * 0.02f, h), new Vector3(h * 0.036f, h * 0.02f, h * 0.024f), new Vector3(0, -sd * 50f, -sd * 38f));
        }

        // Walking cane in the right hand.
        var cane = new GameObject("Cane").transform;
        cane.SetParent(hand, false);
        cane.position = hand.position;
        cane.rotation = Quaternion.identity;
        Prim(PrimitiveType.Cylinder, "Stick", cane, wood, new Vector3(0, -h * 0.22f, h * 0.02f), new Vector3(h * 0.022f, h * 0.24f, h * 0.022f));
        Prim(PrimitiveType.Sphere, "Knob", cane, wood, new Vector3(0, h * 0.01f, h * 0.02f), new Vector3(h * 0.045f, h * 0.035f, h * 0.045f));

        root.AddComponent<GrandpaActor>();
        root.transform.localScale = Vector3.one * 1.08f;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        string portrait = RenderPortrait();
        BuildStoryAssets();
        return landmarkLog + " | grandpa built h=" + h.ToString("0.00") + " headSpan=" + headSpan.ToString("0.00") + " " + portrait;
    }

    [MenuItem("Tools/Little Furmer/Build Story Assets")]
    public static string BuildStoryAssets()
    {
        string p = Dir + "/Resources/LF_StoryAssets.asset";
        var a = AssetDatabase.LoadAssetAtPath<StoryAssets>(p);
        if (a == null) { a = ScriptableObject.CreateInstance<StoryAssets>(); AssetDatabase.CreateAsset(a, p); }
        a.grandpa = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        a.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath);
        a.disc = ImportSprite(Dir + "/Resources/LF_Disc.png");
        a.ring = ImportSprite(Dir + "/Resources/LF_Ring.png");
        AudioClip C(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        a.voiceBlip = C("Assets/Audios/Cozy/pluck_002.ogg");
        a.whoosh = C("Assets/SlimUI/Modern Menu 1/Audio/Clicks/SFX_Click_Whoosh.mp3");
        a.pop = C("Assets/Audios/Cozy/drop_003.ogg");
        a.footstep = C("Assets/Audios/Cozy/impactSoft_medium_002.ogg");
        a.introJingle = C("Assets/Audios/Cozy/jingles_PIZZI00.ogg");
        a.proudJingle = C("Assets/Audios/Cozy/jingles_PIZZI07.ogg");
        a.nameJingle = C("Assets/Audios/Cozy/jingles_PIZZI16.ogg");
        a.dice = C("Assets/Audios/Cozy/impactWood_light_001.ogg");
        a.irisClose = C("Assets/SlimUI/Modern Menu 1/Audio/Clicks/SFX_Click_Whoosh.mp3");
        a.irisOpen = null;
        a.titleSting = C("Assets/Audios/Cozy/impactWood_light_001.ogg");
        a.sparkle = C("Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-33.wav");
        a.hello = C("Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-18.wav");
        a.music = C("Assets/Audios/Music/etirwer_loop.ogg");
        string matPath = Dir + "/Resources/LF_IrisMat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var sh = AssetDatabase.LoadAssetAtPath<Shader>(Dir + "/Resources/LF_Iris.shader");
        if (mat == null && sh != null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
        a.irisMaterial = mat;
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
        return "story assets ok portrait=" + (a.portrait != null) + " grandpa=" + (a.grandpa != null);
    }

    /// <summary>A flat torus (glasses rim) of radius 0.5 in the XZ plane, saved as an asset.</summary>
    static Mesh RingMesh()
    {
        string p = ArtDir + "/GlassesRing.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(p);
        if (existing != null) return existing;
        const int seg = 28, tube = 8;
        const float R = 0.43f, r = 0.07f;
        var verts = new Vector3[(seg + 1) * (tube + 1)];
        var norms = new Vector3[verts.Length];
        var tris = new int[seg * tube * 6];
        int k = 0;
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (int j = 0; j <= tube; j++)
            {
                float b = j * Mathf.PI * 2f / tube;
                Vector3 n = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                verts[i * (tube + 1) + j] = c * R + n * r;
                norms[i * (tube + 1) + j] = n;
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < tube; j++)
            {
                int a0 = i * (tube + 1) + j, a1 = a0 + 1, b0 = a0 + tube + 1, b1 = b0 + 1;
                tris[k++] = a0; tris[k++] = a1; tris[k++] = b0;
                tris[k++] = b0; tris[k++] = a1; tris[k++] = b1;
            }
        var m = new Mesh { name = "GlassesRing", vertices = verts, normals = norms, triangles = tris };
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    public static float portraitHatDrop = 0f;   // the prefab (hand-tuned hat and cane) is used as it is
    public static float hatLift = 0.075f, hatPitch = 6f, brimK = 1.75f, hatZK = 0.3f;
    static string landmarkLog = "";

    /// <summary>World position (bind pose) of the vertices whose UV lies near uv; the most forward cluster.</summary>
    static Vector3 Landmark(SkinnedMeshRenderer[] smrs, Vector2 uv, float radius, Vector3 fallback)
    {
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var smr in smrs)
        {
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var uvs = baked.uv; var vs = baked.vertices;
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < vs.Length && i < uvs.Length; i++)
                if ((uvs[i] - uv).sqrMagnitude < radius * radius) { sum += m.MultiplyPoint3x4(vs[i]); n++; }
            Object.DestroyImmediate(baked);
        }
        return n > 0 ? sum / n : fallback;
    }

    /// <summary>Top, half width and back of the skull (ears excluded) from the head-weighted vertices.</summary>
    static void HeadStats(SkinnedMeshRenderer[] smrs, Transform head, float cx, float h, out float top, out float halfW, out float backZ)
    {
        top = float.MinValue; halfW = 0f; backZ = float.MaxValue;
        var pts = new System.Collections.Generic.List<Vector3>();
        foreach (var smr in smrs)
        {
            int hi = System.Array.IndexOf(smr.bones, head);
            if (hi < 0) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var vs = baked.vertices;
            var bw = smr.sharedMesh.boneWeights;
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < vs.Length && i < bw.Length; i++)
            {
                var w = bw[i];
                float wh = (w.boneIndex0 == hi ? w.weight0 : 0) + (w.boneIndex1 == hi ? w.weight1 : 0) + (w.boneIndex2 == hi ? w.weight2 : 0) + (w.boneIndex3 == hi ? w.weight3 : 0);
                if (wh > 0.6f) pts.Add(m.MultiplyPoint3x4(vs[i]));
            }
            Object.DestroyImmediate(baked);
        }
        if (pts.Count == 0) { top = head.position.y + h * 0.2f; halfW = h * 0.1f; backZ = head.position.z - h * 0.08f; return; }
        // Skull top: highest point near the middle column (the ears stick out to the sides).
        foreach (var p in pts) if (Mathf.Abs(p.x - cx) < h * 0.035f) { top = Mathf.Max(top, p.y); backZ = Mathf.Min(backZ, p.z); }
        // Half width: widest point in a band just under the top, still between the ears.
        float bandLo = top - h * 0.09f, bandHi = top - h * 0.03f;
        var xs = pts.Where(p => p.y > bandLo && p.y < bandHi).Select(p => Mathf.Abs(p.x - cx)).OrderBy(x => x).ToList();
        halfW = xs.Count > 0 ? xs[Mathf.Clamp((int)(xs.Count * 0.6f), 0, xs.Count - 1)] : h * 0.1f;
    }

    static Sprite ImportSprite(string path)
    {
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return null;
        if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || ti.maxTextureSize != 256)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 256;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Transform DominantBone(SkinnedMeshRenderer[] smrs, Vector2 uv, float radius, Transform fallback)
    {
        var score = new System.Collections.Generic.Dictionary<Transform, float>();
        foreach (var smr in smrs)
        {
            var uvs = smr.sharedMesh.uv; var bw = smr.sharedMesh.boneWeights; var bones = smr.bones;
            for (int i = 0; i < uvs.Length && i < bw.Length; i++)
            {
                if ((uvs[i] - uv).sqrMagnitude >= radius * radius) continue;
                var w = bw[i];
                void Add(int bi, float wt) { if (wt <= 0f || bi < 0 || bi >= bones.Length || bones[bi] == null) return; score[bones[bi]] = (score.TryGetValue(bones[bi], out float v) ? v : 0f) + wt; }
                Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            }
        }
        if (score.Count == 0) return fallback;
        landmarkLog += " weights[" + string.Join(",", score.OrderByDescending(k => k.Value).Take(3).Select(k => k.Key.name + ":" + k.Value.ToString("0.0"))) + "]";
        return score.OrderByDescending(k => k.Value).First().Key;
    }

    static System.Collections.Generic.List<Vector3> bakedPts = new System.Collections.Generic.List<Vector3>();
    static System.Collections.Generic.List<Vector2> bakedUv = new System.Collections.Generic.List<Vector2>();

    static void BakeAll(SkinnedMeshRenderer[] smrs)
    {
        bakedPts.Clear(); bakedUv.Clear();
        foreach (var smr in smrs)
        {
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var vs = baked.vertices; var uvs = baked.uv;
            for (int i = 0; i < vs.Length; i++) { bakedPts.Add(m.MultiplyPoint3x4(vs[i])); bakedUv.Add(i < uvs.Length ? uvs[i] : Vector2.zero); }
            Object.DestroyImmediate(baked);
        }
    }

    /// <summary>Front-most surface z near (x, y).</summary>
    static float FrontZ(float x, float y, float r)
    {
        float z = float.MinValue;
        for (int i = 0; i < bakedPts.Count; i++)
        {
            var p = bakedPts[i];
            if (Mathf.Abs(p.x - x) < r && Mathf.Abs(p.y - y) < r && p.z > z) z = p.z;
        }
        return z == float.MinValue ? 0f : z;
    }

    static Vector3 Puff(Vector3 st, float dx, float dy, float h)
    {
        float x = st.x + dx, y = st.y + dy;
        return new Vector3(x, y, FrontZ(x, y, h * 0.012f) + h * 0.004f);
    }

    /// <summary>Centres of the two eyes: the eye texture island (mirrored UVs) split by side.</summary>
    static void EyeCenters(float cx, float noseY, out Vector3 left, out Vector3 right)
    {
        Vector3 sl = Vector3.zero, sr = Vector3.zero; int nl = 0, nr = 0;
        for (int i = 0; i < bakedPts.Count; i++)
        {
            Vector2 uv = bakedUv[i];
            if (uv.x < 0.0f || uv.x > 0.19f || uv.y < 0.51f || uv.y > 0.68f) continue;
            var p = bakedPts[i];
            if (p.y < noseY - 0.05f) continue;
            if (p.x < cx) { sl += p; nl++; } else { sr += p; nr++; }
        }
        left = nl > 0 ? sl / nl : new Vector3(cx - 0.08f, noseY + 0.05f, 0f);
        right = nr > 0 ? sr / nr : new Vector3(cx + 0.08f, noseY + 0.05f, 0f);
        landmarkLog += " eyeVerts=" + nl + "/" + nr;
    }

    static void AddState(AnimatorStateMachine sm, string name, string fbx, float speed, bool isDefault)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var st = sm.AddState(name);
        st.motion = clip;
        st.speed = speed;
        if (isDefault) sm.defaultState = st;
        EditorUtility.SetDirty(sm);
    }

    static Material MakeMat(string name, Material from, Color c, bool transparent = false)
    {
        string p = ArtDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null)
        {
            m = from != null ? new Material(from) : new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.color = c;
        if (from == null)
        {
            m.SetFloat("_Glossiness", transparent ? 0.6f : 0.08f);
            m.SetFloat("_Metallic", 0f);
            if (transparent)
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            }
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Prim(PrimitiveType type, string name, Transform parent, Material mat, Vector3 localPos, Vector3 worldSize, Vector3? euler = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        // Positions are given in the parent's unrotated frame (model space), sizes in world units.
        go.transform.position = parent.position + parent.rotation * localPos;
        go.transform.rotation = parent.rotation * Quaternion.Euler(euler ?? Vector3.zero);
        Vector3 ls = parent.lossyScale;
        go.transform.localScale = new Vector3(worldSize.x / ls.x, worldSize.y / ls.y, worldSize.z / ls.z);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// <summary>Renders the head portrait (transparent background) used by the dialogue box and tutorial.</summary>
    [MenuItem("Tools/Little Furmer/Render Grandpa Portrait")]
    public static string RenderPortrait()
    {
        var tex = RenderShot(180f - 10f, true, 0.92f, 512, "Assets/Animations/CustomerAI Animations/The Boss@Idle.fbx", 0.6f, true);
        File.WriteAllBytes(PortraitPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(PortraitPath);
        var pti = (TextureImporter)AssetImporter.GetAtPath(PortraitPath);
        pti.textureType = TextureImporterType.Sprite;
        pti.alphaIsTransparency = true;
        pti.mipmapEnabled = false;
        pti.maxTextureSize = 512;
        pti.SaveAndReimport();
        return "portrait ok";
    }

    /// <summary>Debug views: front, three-quarter and side, full body and head, in one strip.</summary>
    public static string RenderPreview(string outPath)
    {
        string idle = "Assets/Animations/AI Animations/Ch19_nonPBR@Breathing Idle.fbx";
        var shots = new[]
        {
            RenderShot(180f, false, 1f, 400, idle, 0.6f, false),
            RenderShot(180f - 35f, false, 1f, 400, idle, 0.6f, false),
            RenderShot(90f, false, 1f, 400, idle, 0.6f, false),
            RenderShot(180f - 20f, true, 1f, 400, idle, 0.6f, false),
            RenderShot(90f, true, 1f, 400, idle, 0.6f, false),
        };
        var strip = new Texture2D(400 * shots.Length, 400, TextureFormat.RGBA32, false);
        for (int i = 0; i < shots.Length; i++) { strip.SetPixels(i * 400, 0, 400, 400, shots[i].GetPixels()); Object.DestroyImmediate(shots[i]); }
        strip.Apply();
        File.WriteAllBytes(outPath, strip.EncodeToPNG());
        Object.DestroyImmediate(strip);
        return "preview " + outPath;
    }

    static Texture2D RenderShot(float yaw, bool headOnly, float zoom, int size, string clipFbx, float time, bool transparent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var go = (GameObject)Object.Instantiate(prefab, new Vector3(0, -400, 0), Quaternion.Euler(0, yaw, 0));
        const int layer = 31;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        var clip = AssetDatabase.LoadAllAssetsAtPath(clipFbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var an = go.GetComponent<Animator>();
        an.Rebind();
        clip.SampleAnimation(go, time);
        var actor = go.GetComponent<GrandpaActor>();
        if (actor != null) actor.PlaceFaceNow();
        // The editor-sampled pose holds the head a little lower than the live animation does:
        // settle the hat onto it for the still portrait.
        foreach (var t in go.GetComponentsInChildren<Transform>()) if (t.name == "StrawHat") t.position -= t.up * portraitHatDrop * 1.56f * go.transform.lossyScale.y;

        Transform head = go.GetComponentsInChildren<Transform>().First(t => t.name == "mixamorig:Head");
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        float h = b.size.y;
        Vector3 focus = headOnly ? head.position + Vector3.up * h * 0.12f : b.center;
        float dist = (headOnly ? h * 1.3f : h * 2.9f) / zoom;

        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = transparent ? new Color(0, 0, 0, 0) : new Color(0.55f, 0.75f, 0.45f, 1f);
        cam.cullingMask = 1 << layer;
        cam.fieldOfView = 22f;
        cam.nearClipPlane = 0.05f;
        cam.transform.position = focus + new Vector3(0, h * 0.03f, -dist);
        cam.transform.LookAt(focus);

        var lightGo = new GameObject("ShotKey");
        var key = lightGo.AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.0f; key.color = new Color(1f, 0.96f, 0.88f);
        key.cullingMask = 1 << layer;
        lightGo.transform.rotation = Quaternion.Euler(32f, 28f, 0f);

        var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 8;
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(lightGo);
        Object.DestroyImmediate(go);
        return tex;
    }
}
