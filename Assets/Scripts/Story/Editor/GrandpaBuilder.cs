using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds Grandpa Whiskers (the retiring farm owner) from the player mouse model:
/// silver fur, a brown farmer's vest, a straw hat, white eyebrows and moustache, round
/// glasses and a walking cane. Also renders his portrait sprite for the dialogue box and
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
        Material white = MakeMat("Grandpa_Whiskers", null, new Color(0.98f, 0.97f, 0.94f));
        Material wood = MakeMat("Grandpa_Cane", null, new Color(0.47f, 0.29f, 0.15f));
        Material frame = MakeMat("Grandpa_Glasses", null, new Color(0.24f, 0.15f, 0.09f));
        Material lens = MakeMat("Grandpa_Lens", null, new Color(0.85f, 0.95f, 1f, 0.12f), true);

        // ---------- animator ----------
        string ctrlPath = ArtDir + "/GrandpaMouse.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var sm = ctrl.layers[0].stateMachine;
        AddState(sm, "Idle", "Assets/Animations/AI Animations/Ch19_nonPBR@Breathing Idle.fbx", 1f, true);
        AddState(sm, "Walk", "Assets/Animations/AI Animations/Ch19_nonPBR@Walking.fbx", 0.9f, false);
        AddState(sm, "Happy", Fbx, 1f, false);

        // ---------- model ----------
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().First();
        var root = new GameObject("LF_Grandpa");
        var anim = root.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = ctrl;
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

        // Straw hat: sits between the ears, tilted back a little.
        var hat = new GameObject("StrawHat").transform;
        hat.SetParent(head, false);
        hat.position = new Vector3(hp.x + h * 0.03f, hp.y + headSpan * 0.48f, hp.z - headSpan * 0.06f);
        hat.rotation = Quaternion.Euler(-14f, 0f, 6f);
        Prim(PrimitiveType.Cylinder, "Brim", hat, straw, Vector3.zero, new Vector3(h * 0.38f, h * 0.009f, h * 0.38f));
        Prim(PrimitiveType.Cylinder, "Crown", hat, straw, new Vector3(0, h * 0.045f, 0), new Vector3(h * 0.2f, h * 0.045f, h * 0.2f));
        Prim(PrimitiveType.Cylinder, "Band", hat, band, new Vector3(0, h * 0.02f, 0), new Vector3(h * 0.205f, h * 0.016f, h * 0.205f));
        Prim(PrimitiveType.Sphere, "Top", hat, straw, new Vector3(0, h * 0.09f, 0), new Vector3(h * 0.2f, h * 0.035f, h * 0.2f));

        // Face details, placed on landmarks found through the texture (eyes, nose) so they
        // sit on the real face whatever the bone layout is. The model faces +Z.
        var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Vector3 eyeA = Landmark(smrs, new Vector2(0.116f, 1f - 0.388f), 0.035f, hp);
        Vector3 eyeB = Landmark(smrs, new Vector2(0.112f, 1f - 0.458f), 0.035f, hp);
        Vector3 nose = Landmark(smrs, new Vector2(0.184f, 1f - 0.870f), 0.03f, hp);
        if (eyeA.x > eyeB.x) { var tmp = eyeA; eyeA = eyeB; eyeB = tmp; }
        hat.position = new Vector3(nose.x, hat.position.y, hat.position.z);
        landmarkLog = "eyes " + eyeA.ToString("F3") + " " + eyeB.ToString("F3") + " nose " + nose.ToString("F3") + " head " + hp.ToString("F3");
        var face = new GameObject("Face").transform;
        face.SetParent(head, false);
        face.position = Vector3.zero;
        face.rotation = Quaternion.identity;
        float eyeGap = Mathf.Abs(eyeB.x - eyeA.x);
        float rim = Mathf.Clamp(eyeGap * 0.85f, h * 0.03f, h * 0.06f);
        foreach (Vector3 e in new[] { eyeA, eyeB })
        {
            Vector3 c = e + new Vector3(0f, 0f, h * 0.012f);
            Transform ring = Prim(PrimitiveType.Cylinder, e == eyeA ? "GlassL" : "GlassR", face, frame, c, new Vector3(rim, rim, rim), new Vector3(90, 0, 0));
            ring.GetComponent<MeshFilter>().sharedMesh = RingMesh();
            Prim(PrimitiveType.Cylinder, e == eyeA ? "LensL" : "LensR", face, lens, c, new Vector3(rim * 0.8f, h * 0.002f, rim * 0.8f), new Vector3(90, 0, 0));
        }
        Vector3 mid = (eyeA + eyeB) * 0.5f + new Vector3(0f, 0f, h * 0.014f);
        Prim(PrimitiveType.Cube, "Bridge", face, frame, mid, new Vector3(Mathf.Max(0.001f, eyeGap - rim * 0.9f), h * 0.005f, h * 0.005f));
        Vector3 st = nose + new Vector3(0f, -h * 0.018f, h * 0.008f);
        Prim(PrimitiveType.Sphere, "StacheL", face, white, st + new Vector3(-h * 0.036f, 0f, 0f), new Vector3(h * 0.085f, h * 0.03f, h * 0.036f), new Vector3(0, 15, 18));
        Prim(PrimitiveType.Sphere, "StacheR", face, white, st + new Vector3(h * 0.036f, 0f, 0f), new Vector3(h * 0.085f, h * 0.03f, h * 0.036f), new Vector3(0, -15, -18));

        // Walking cane in the right hand.
        var cane = new GameObject("Cane").transform;
        cane.SetParent(hand, false);
        cane.position = hand.position;
        cane.rotation = Quaternion.identity;
        Prim(PrimitiveType.Cylinder, "Stick", cane, wood, new Vector3(0, -h * 0.22f, h * 0.02f), new Vector3(h * 0.022f, h * 0.24f, h * 0.022f));
        Prim(PrimitiveType.Sphere, "Knob", cane, wood, new Vector3(0, h * 0.01f, h * 0.02f), new Vector3(h * 0.045f, h * 0.035f, h * 0.045f));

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
        AudioClip C(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        a.voiceBlip = C("Assets/Audios/Cozy/pluck_002.ogg");
        a.whoosh = C("Assets/SlimUI/Modern Menu 1/Audio/Clicks/SFX_Click_Whoosh.mp3");
        a.pop = C("Assets/Audios/Cozy/drop_003.ogg");
        a.footstep = C("Assets/Audios/Cozy/impactSoft_medium_002.ogg");
        a.introJingle = C("Assets/Audios/Cozy/jingles_PIZZI00.ogg");
        a.proudJingle = C("Assets/Audios/Cozy/jingles_PIZZI07.ogg");
        a.nameJingle = C("Assets/Audios/Cozy/jingles_PIZZI16.ogg");
        a.dice = C("Assets/Audios/Cozy/impactWood_light_001.ogg");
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

    static void AddState(AnimatorStateMachine sm, string name, string fbx, float speed, bool isDefault)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var st = sm.AddState(name);
        st.motion = clip;
        st.speed = speed;
        if (isDefault) sm.defaultState = st;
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

    /// <summary>Renders a head-and-shoulders portrait with a transparent background.</summary>
    [MenuItem("Tools/Little Furmer/Render Grandpa Portrait")]
    public static string RenderPortrait()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var go = (GameObject)Object.Instantiate(prefab, new Vector3(0, -400, 0), Quaternion.Euler(0, 180f - 18f, 0));
        const int layer = 31;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        var clip = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var an = go.GetComponent<Animator>();
        an.Rebind();
        clip.SampleAnimation(go, 0.4f);

        Transform head = go.GetComponentsInChildren<Transform>().First(t => t.name == "mixamorig:Head");
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        float h = b.size.y;
        Vector3 focus = head.position + Vector3.up * h * 0.1f;

        var camGo = new GameObject("PortraitCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.cullingMask = 1 << layer;
        cam.fieldOfView = 22f;
        cam.nearClipPlane = 0.05f;
        cam.transform.position = focus + new Vector3(0, h * 0.04f, -h * 1.2f);
        cam.transform.LookAt(focus);

        var lightGo = new GameObject("PortraitKey");
        var key = lightGo.AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.05f; key.color = new Color(1f, 0.95f, 0.85f);
        key.cullingMask = 1 << layer;
        lightGo.transform.rotation = Quaternion.Euler(30f, 25f, 0f);
        var ambient = RenderSettings.ambientLight;

        const int size = 512;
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
}
