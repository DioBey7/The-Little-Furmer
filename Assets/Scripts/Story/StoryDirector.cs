using System;
using System.Collections;
using System.Reflection;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// The two story cutscenes with Grandpa Whiskers, the old mouse who owns the farm:
///  1. Intro, the first time a new game starts: he is retiring and will hand the farm over,
///     but first he will teach and test the player. The Level 1 tutorial waits for it.
///  2. Before the first visit to Level 4 (Free Farm): the player is ready to run the farm,
///     its future and its customers' happiness are in their paws, and they name the farm.
/// Everything is created at runtime (own overlay canvas, Grandpa from Resources), so the
/// scene file does not change. Hooks into the Free Farm code are bound by reflection so this
/// file compiles on its own.
/// </summary>
public class StoryDirector : MonoBehaviour
{
    public static StoryDirector Instance { get; private set; }

    /// <summary>The Level 1 tutorial waits while this is true (the intro has not played yet).</summary>
    public static bool HoldTutorial => Instance != null && Instance.introPending;
    public static bool IsPlaying => Instance != null && Instance.playing;

    public const string IntroSeenKey = "LF_IntroSeen";
    public const string FarmNameKey = "LF_FarmName";
    public const string GrandpaName = "GRANDPA WHISKERS";

    private StoryAssets assets;
    private UiSkin skin;
    private MenuManager menu;
    private bool introPending;
    private bool playing;
    private bool skipRequested;

    // ---------------- bootstrap ----------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null || FindObjectOfType<GameManager>() == null) return;
        new GameObject("StoryDirector").AddComponent<StoryDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        assets = StoryAssets.Get();
        skin = UiSkin.Get();
        introPending = assets != null && PlayerPrefs.GetInt(IntroSeenKey, 0) == 0;
    }

    private void Start()
    {
        menu = FindObjectOfType<MenuManager>(true);
        BindFreeFarmHook();
        BindNewGameEvent();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnbindNewGameEvent();
        SetFreeFarmHook(null);
    }

    private bool GameRunning =>
        Time.timeScale > 0f &&
        (menu == null || menu.mainMenuPanel == null || !menu.mainMenuPanel.gameObject.activeSelf) &&
        LevelManager.Instance != null && LevelManager.Instance.currentLevelInstance != null;

    private void Update()
    {
        if (!introPending || playing || !GameRunning) return;
        // Wait for the menu camera to settle back on the player first.
        CameraFollow cf = FindObjectOfType<CameraFollow>();
        if (cf != null && !cf.enabled) return;

        // The intro belongs to a brand-new farm: someone who continues a later level skips it.
        bool freeFarm = FreeFarmManager.IsActive || FreeFarmManager.ShouldResume();
        int savedLevel = GameManager.Instance != null ? GameManager.Instance.Data.currentLevelIndex : 0;
        if (freeFarm || LevelManager.Instance.CurrentLevelIndex != 0 || savedLevel != 0)
        {
            MarkIntroSeen();
            return;
        }
        StartCoroutine(IntroRoutine());
    }

    private void MarkIntroSeen()
    {
        introPending = false;
        PlayerPrefs.SetInt(IntroSeenKey, 1);
        PlayerPrefs.Save();
    }

    // ---------------- hooks into other systems (bound by reflection) ----------------

    private Delegate newGameHandler;

    private void BindNewGameEvent()
    {
        Type t = FindType("GameEvents");
        EventInfo ev = t != null ? t.GetEvent("NewGameStarted", BindingFlags.Public | BindingFlags.Static) : null;
        if (ev == null) return;
        Action a = OnNewGameStarted;
        newGameHandler = Delegate.CreateDelegate(ev.EventHandlerType, a.Target, a.Method, false);
        if (newGameHandler != null) ev.AddEventHandler(null, newGameHandler);
    }

    private void UnbindNewGameEvent()
    {
        if (newGameHandler == null) return;
        Type t = FindType("GameEvents");
        EventInfo ev = t != null ? t.GetEvent("NewGameStarted", BindingFlags.Public | BindingFlags.Static) : null;
        if (ev != null) ev.RemoveEventHandler(null, newGameHandler);
        newGameHandler = null;
    }

    /// <summary>NEW GAME wiped progress and reloaded Level 1: Grandpa tells his story again.</summary>
    public void OnNewGameStarted()
    {
        PlayerPrefs.SetInt(IntroSeenKey, 0);
        PlayerPrefs.Save();
        introPending = assets != null;
        if (TutorialManager.Instance != null) TutorialManager.Instance.RestartForNewGame();
    }

    private void BindFreeFarmHook()
    {
        Action<Action> hook = cont =>
        {
            if (playing || assets == null) { cont?.Invoke(); return; }
            StartCoroutine(Level4Routine(cont));
        };
        SetFreeFarmHook(hook);
    }

    private static void SetFreeFarmHook(Action<Action> hook)
    {
        Type t = typeof(FreeFarmManager);
        const BindingFlags F = BindingFlags.Public | BindingFlags.Static;
        FieldInfo f = t.GetField("FirstVisitHook", F);
        if (f != null && f.FieldType == typeof(Action<Action>)) { f.SetValue(null, hook); return; }
        PropertyInfo p = t.GetProperty("FirstVisitHook", F);
        if (p != null && p.CanWrite && p.PropertyType == typeof(Action<Action>)) p.SetValue(null, hook);
    }

    /// <summary>The farm's name (stored by the Free Farm code when it offers FarmName).</summary>
    public static string FarmName
    {
        get
        {
            PropertyInfo p = typeof(FreeFarmManager).GetProperty("FarmName", BindingFlags.Public | BindingFlags.Static);
            if (p != null && p.CanRead) return p.GetValue(null) as string;
            return PlayerPrefs.GetString(FarmNameKey, "");
        }
        set
        {
            PropertyInfo p = typeof(FreeFarmManager).GetProperty("FarmName", BindingFlags.Public | BindingFlags.Static);
            if (p != null && p.CanWrite) { p.SetValue(null, value); return; }
            PlayerPrefs.SetString(FarmNameKey, value);
            PlayerPrefs.Save();
        }
    }

    private static Type FindType(string name)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(name);
            if (t != null) return t;
        }
        return null;
    }

    // ======================= the cutscenes =======================

    private CutsceneStage stage;

    private IEnumerator IntroRoutine()
    {
        playing = true;
        skipRequested = false;
        stage = new CutsceneStage(this, assets, skin, menu, allowSkip: true);
        yield return stage.Begin(assets.introJingle);

        string[] lines =
        {
            "Well, well! There you are, little one! Welcome to the farm.",
            "I've looked after these fields for fifty long years... and my old paws are getting tired. It's time for me to <color=#C9821B>retire</color>.",
            "So I want to hand the whole farm over to <color=#3F8F1F>you</color>!",
            "But a farm is a big job. First I'll <color=#C9821B>teach</color> you everything I know... and then I'll <color=#C9821B>test</color> you.",
            "Pass all my tests and the farm is yours. Ready? Let's get growing!",
        };
        Mood[] moods = { Mood.Wave, Mood.Sigh, Mood.Happy, Mood.Nod, Mood.Happy };

        for (int i = 0; i < lines.Length && !stage.Skipped; i++)
        {
            stage.Act(moods[i]);
            yield return stage.Say(GrandpaName, lines[i]);
        }

        stage.Dialogue.Hide();
        if (stage.Skipped) stage.RemoveGrandpa();
        else yield return stage.GrandpaLeaves();
        MarkIntroSeen();   // releases the tutorial
        yield return stage.End();
        stage = null;
        playing = false;
    }

    private IEnumerator Level4Routine(Action continueAction)
    {
        playing = true;
        stage = new CutsceneStage(this, assets, skin, menu, allowSkip: false);
        yield return stage.Begin(assets.proudJingle);

        string[] lines =
        {
            "You did it! You've passed every single one of my tests.",
            "You've grown into a fine farmer. You're <color=#3F8F1F>ready to run this farm</color> on your own.",
            "From today, the farm's future, and every customer's happy smile, are in <color=#C9821B>your paws</color>.",
            "Every great farm needs a great name. What will you call yours?",
        };
        Mood[] moods = { Mood.Happy, Mood.Nod, Mood.Wave, Mood.Nod };
        for (int i = 0; i < lines.Length; i++)
        {
            stage.Act(moods[i]);
            yield return stage.Say(GrandpaName, lines[i]);
        }

        string chosen = null;
        yield return stage.AskFarmName(FarmName, n => chosen = n);
        FarmName = chosen;

        stage.Act(Mood.Happy);
        stage.Celebrate();
        yield return stage.Say(GrandpaName, "<color=#C9821B>" + chosen.ToUpperInvariant() + "</color>! What a wonderful name. Off you go now, and make an old mouse proud!");
        stage.Dialogue.Hide();
        yield return stage.WelcomeCard(chosen);

        // Fade out, open the Free Farm behind the curtain, fade back in.
        yield return stage.FadeCurtain(1f, 0.45f);
        stage.ClearWelcomeCard();
        stage.RemoveGrandpa();
        stage.RestoreWorld();
        continueAction?.Invoke();
        yield return new WaitForSecondsRealtime(0.5f);
        yield return stage.End(curtainOpen: true);
        stage = null;
        playing = false;
    }

    public void RequestSkip() { skipRequested = true; if (stage != null) stage.Skip(); }

    public enum Mood { Wave, Sigh, Happy, Nod }

    // ======================= stage: camera, actors, UI =======================

    /// <summary>One cutscene's state: overlay UI, the camera shot, Grandpa, and how to put things back.</summary>
    private class CutsceneStage
    {
        private readonly MonoBehaviour host;
        private readonly StoryAssets assets;
        private readonly UiSkin skin;
        private readonly MenuManager menu;
        private readonly bool allowSkip;

        public DialogueBox Dialogue { get; private set; }
        public bool Skipped { get; private set; }

        private Canvas canvas;
        private RectTransform root;
        private RectTransform barTop, barBottom;
        private Image curtain;
        private Button skipButton;
        private AudioSource voice;

        private Transform cam;
        private CameraFollow follow;
        private Vector3 camPos;
        private Quaternion camRot;
        private float camFov;
        private Camera camComp;

        private Character player;
        private Quaternion playerRot;
        private GameObject grandpa;
        private Animator grandpaAnim;
        private Vector3 grandpaSpot;
        private Vector3 facing;     // from the player towards Grandpa
        private float hudAlpha = 1f;

        public CutsceneStage(MonoBehaviour host, StoryAssets assets, UiSkin skin, MenuManager menu, bool allowSkip)
        {
            this.host = host; this.assets = assets; this.skin = skin; this.menu = menu; this.allowSkip = allowSkip;
        }

        // ---------- begin / end ----------

        public IEnumerator Begin(AudioClip jingle)
        {
            BuildCanvas();
            SetPlayerControl(false);
            HideHud(true);
            if (TutorialManager.Instance != null) TutorialManager.Instance.SetBannerHidden(true);

            Play(assets.whoosh, 0.7f);
            barTop.DOAnchorPosY(0f, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
            barBottom.DOAnchorPosY(0f, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);

            SetupShot();
            SpawnGrandpa();
            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(true);
                skipButton.transform.localScale = Vector3.zero;
                skipButton.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetDelay(0.5f).SetUpdate(true);
            }
            yield return new WaitForSecondsRealtime(0.15f);
            Play(jingle, 0.8f);
            yield return GrandpaWalksIn();
        }

        public IEnumerator End(bool curtainOpen = false)
        {
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            Dialogue.Hide();
            if (!curtainOpen) RestoreWorld();
            Play(assets.whoosh, 0.6f);
            barTop.DOAnchorPosY(barTop.sizeDelta.y, 0.45f).SetEase(Ease.InCubic).SetUpdate(true);
            barBottom.DOAnchorPosY(-barBottom.sizeDelta.y, 0.45f).SetEase(Ease.InCubic).SetUpdate(true);
            if (curtainOpen) yield return FadeCurtain(0f, 0.5f);
            else yield return new WaitForSecondsRealtime(0.5f);
            HideHud(false);
            if (TutorialManager.Instance != null) TutorialManager.Instance.SetBannerHidden(false);
            SetPlayerControl(true);
            RemoveGrandpa();
            if (canvas != null) Destroy(canvas.gameObject);
        }

        /// <summary>Camera goes back to following the player.</summary>
        public void RestoreWorld()
        {
            if (cam != null)
            {
                cam.DOKill();
                if (camComp != null) camComp.DOKill();
                Transform target = follow != null ? follow.Target : null;
                cam.position = target != null ? target.position + follow.Offset : camPos;
                cam.rotation = camRot;
                if (camComp != null) camComp.fieldOfView = camFov;
                if (follow != null) follow.enabled = true;
            }
            if (player != null) player.transform.rotation = playerRot;
        }

        public void Skip()
        {
            if (!allowSkip || Skipped) return;
            Skipped = true;
            Dialogue.Hide();
        }

        // ---------- camera ----------

        private void SetupShot()
        {
            follow = FindObjectOfType<CameraFollow>();
            cam = follow != null ? follow.transform : (Camera.main != null ? Camera.main.transform : null);
            camComp = cam != null ? cam.GetComponent<Camera>() : null;
            if (camComp == null && Camera.main != null) camComp = Camera.main;
            player = FindObjectOfType<Character>();
            if (cam == null || player == null) return;

            cam.DOKill();
            camPos = cam.position; camRot = cam.rotation;
            camFov = camComp != null ? camComp.fieldOfView : 60f;
            playerRot = player.transform.rotation;
            if (follow != null) follow.enabled = false;

            Vector3 p = player.transform.position;
            Vector3 fwd = follow != null ? Vector3.ProjectOnPlane(-follow.Offset, Vector3.up).normalized
                                         : Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;

            // Grandpa stands in front of the player (seen past the player's shoulder);
            // try a few directions until one lands on open, walkable ground.
            grandpaSpot = p + fwd * 2.4f;
            facing = fwd;
            float[] angles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            foreach (float a in angles)
            {
                Vector3 d = Quaternion.Euler(0, a, 0) * fwd;
                Vector3 want = p + d * 2.4f;
                if (NavMesh.SamplePosition(want, out NavMeshHit hit, 0.6f, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(p, hit.position, out _, NavMesh.AllAreas))
                {
                    grandpaSpot = hit.position;
                    facing = Vector3.ProjectOnPlane(hit.position - p, Vector3.up).normalized;
                    break;
                }
            }

            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Vector3 mid = Vector3.Lerp(p, grandpaSpot, 0.55f);
            Vector3 shotPos = p - facing * 4.6f + right * 1.9f + Vector3.up * 3.1f;
            Quaternion shotRot = Quaternion.LookRotation(mid + Vector3.up * 0.35f - shotPos);
            Vector3 pushPos = shotPos + (mid - shotPos).normalized * 0.9f;

            DOTween.Sequence().SetUpdate(true).SetTarget(cam)
                .Append(cam.DOMove(shotPos, 1.1f).SetEase(Ease.InOutSine))
                .Join(cam.DORotateQuaternion(shotRot, 1.1f).SetEase(Ease.InOutSine))
                .Append(cam.DOMove(pushPos, 14f).SetEase(Ease.Linear));
            if (camComp != null) camComp.DOFieldOfView(Mathf.Min(camFov, 45f), 1.1f).SetEase(Ease.InOutSine).SetUpdate(true);

            // The player turns to face Grandpa.
            player.transform.DORotateQuaternion(Quaternion.LookRotation(facing), 0.5f).SetUpdate(true);
        }

        // ---------- Grandpa ----------

        private void SpawnGrandpa()
        {
            if (assets.grandpa == null) return;
            Vector3 start = grandpaSpot + facing * 3.2f;
            grandpa = Instantiate(assets.grandpa, start, Quaternion.LookRotation(-facing));
            grandpa.name = "Grandpa (cutscene)";
            grandpaAnim = grandpa.GetComponent<Animator>();
            if (grandpaAnim != null) grandpaAnim.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        private IEnumerator GrandpaWalksIn()
        {
            if (grandpa == null) yield break;
            Anim("Walk");
            Transform g = grandpa.transform;
            float dur = 1.7f;
            g.DOMove(grandpaSpot, dur).SetEase(Ease.Linear).SetUpdate(true);
            for (float t = 0; t < dur; t += 0.42f)
            {
                Play(assets.footstep, 0.35f, UnityEngine.Random.Range(0.9f, 1.1f));
                yield return new WaitForSecondsRealtime(0.42f);
            }
            Anim("Happy");
            Play(assets.pop, 0.8f, 1.15f);
            g.DOPunchScale(new Vector3(0.12f, 0.18f, 0.12f), 0.45f, 5, 0.7f).SetUpdate(true);
        }

        public IEnumerator GrandpaLeaves()
        {
            if (grandpa == null) yield break;
            Transform g = grandpa.transform;
            Vector3 away = Quaternion.Euler(0, 75f, 0) * facing;
            g.DORotateQuaternion(Quaternion.LookRotation(away), 0.4f).SetUpdate(true);
            yield return new WaitForSecondsRealtime(0.3f);
            Anim("Walk");
            g.DOMove(g.position + away * 5f, 2.8f).SetEase(Ease.Linear).SetUpdate(true);
            for (int i = 0; i < 3; i++)
            {
                Play(assets.footstep, 0.3f, UnityEngine.Random.Range(0.9f, 1.1f));
                yield return new WaitForSecondsRealtime(0.42f);
            }
        }

        public void RemoveGrandpa()
        {
            if (grandpa == null) return;
            grandpa.transform.DOKill();
            Destroy(grandpa);
            grandpa = null;
        }

        public void Act(Mood mood)
        {
            if (grandpa == null) return;
            Transform g = grandpa.transform;
            g.DOKill(true);
            switch (mood)
            {
                case Mood.Wave:
                    Anim("Happy");
                    g.DOPunchRotation(new Vector3(0, 0, 8f), 0.6f, 6, 0.5f).SetUpdate(true);
                    break;
                case Mood.Happy:
                    Anim("Happy");
                    g.DOJump(g.position, 0.35f, 1, 0.45f).SetUpdate(true);
                    break;
                case Mood.Sigh:
                    Anim("Idle");
                    g.DOPunchScale(new Vector3(0.06f, -0.08f, 0.06f), 0.9f, 2, 0.4f).SetUpdate(true);
                    break;
                case Mood.Nod:
                    Anim("Idle");
                    g.DOPunchRotation(new Vector3(9f, 0, 0), 0.6f, 3, 0.4f).SetUpdate(true);
                    break;
            }
        }

        public void Celebrate()
        {
            Vector3 at = grandpa != null ? grandpa.transform.position : (player != null ? player.transform.position : Vector3.zero);
            if (FxManager.Instance != null)
            {
                FxManager.Instance.PlayFx("LevelComplete", at + Vector3.up * 0.4f);
                if (player != null) FxManager.Instance.PlayFx("LevelUp", player.transform.position + Vector3.up * 0.4f);
            }
            Play(assets.nameJingle, 0.9f);
        }

        private void Anim(string state)
        {
            if (grandpaAnim != null && grandpaAnim.isActiveAndEnabled) grandpaAnim.CrossFadeInFixedTime(state, 0.2f);
        }

        // ---------- dialogue ----------

        public IEnumerator Say(string speaker, string text)
        {
            if (Skipped) yield break;
            yield return Dialogue.Say(speaker, text, () => Skipped);
        }

        public IEnumerator AskFarmName(string current, Action<string> done)
        {
            Dialogue.Hide();
            var card = new FarmNameCard(root, skin, this);
            yield return card.Run(current, done);
        }

        public IEnumerator WelcomeCard(string farmName)
        {
            Image card = UiKit.Image(root, "WelcomeCard", skin.titleBar, Color.white, true);
            RectTransform rt = card.rectTransform.Place(new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 230f));
            TMP_Text small = UiKit.Text(card.transform, "Small", "WELCOME TO", 40f, UiSkin.Cream, true);
            small.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(900f, 56f));
            TMP_Text big = UiKit.Text(card.transform, "Name", farmName.ToUpperInvariant(), 92f, UiSkin.Gold, true);
            big.enableWordWrapping = false;
            big.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1040f, 120f));
            for (int i = 0; i < 2; i++)
            {
                Image star = UiKit.Image(card.transform, "Star" + i, skin.iconStar, Color.white, false);
                star.rectTransform.Place(new Vector2(i == 0 ? 0f : 1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? 20f : -20f, -10f), new Vector2(110f, 110f));
                star.transform.DORotate(new Vector3(0, 0, i == 0 ? 360f : -360f), 4f, RotateMode.FastBeyond360).SetLoops(-1).SetEase(Ease.Linear).SetUpdate(true);
            }
            rt.localScale = Vector3.one * 2.2f;
            rt.localRotation = Quaternion.Euler(0, 0, -6f);
            var cg = card.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            Play(assets.pop, 1f, 0.9f);
            DOTween.Sequence().SetUpdate(true)
                .Append(rt.DOScale(1f, 0.45f).SetEase(Ease.OutBack))
                .Join(cg.DOFade(1f, 0.2f))
                .Join(rt.DOLocalRotate(Vector3.zero, 0.45f).SetEase(Ease.OutBack))
                .Append(rt.DOPunchScale(Vector3.one * 0.06f, 0.4f, 4, 0.6f));
            yield return new WaitForSecondsRealtime(2.4f);
            welcomeCard = card.gameObject;
        }

        private GameObject welcomeCard;
        public void ClearWelcomeCard()
        {
            if (welcomeCard == null) return;
            foreach (Transform t in welcomeCard.GetComponentsInChildren<Transform>(true)) t.DOKill();
            Destroy(welcomeCard);
        }

        public IEnumerator FadeCurtain(float to, float duration)
        {
            curtain.gameObject.SetActive(true);
            curtain.transform.SetAsLastSibling();
            yield return curtain.DOFade(to, duration).SetUpdate(true).WaitForCompletion();
            if (to <= 0f) curtain.gameObject.SetActive(false);
        }

        // ---------- canvas ----------

        private void BuildCanvas()
        {
            var go = new GameObject("StoryCanvas", typeof(RectTransform));
            go.layer = 5;
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = Screen.width >= Screen.height ? 1f : 0f;
            go.AddComponent<GraphicRaycaster>();
            root = (RectTransform)go.transform;

            // Taps anywhere advance the dialogue (and keep them away from the game).
            Image hit = UiKit.Image(root, "TapCatcher", null, new Color(0, 0, 0, 0), false, true);
            hit.rectTransform.Stretch();
            var tap = hit.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.navigation = new Navigation { mode = Navigation.Mode.None };

            barTop = UiKit.Image(root, "BarTop", null, new Color(0.07f, 0.04f, 0.02f, 1f), false).rectTransform;
            barTop.anchorMin = new Vector2(0f, 1f); barTop.anchorMax = new Vector2(1f, 1f); barTop.pivot = new Vector2(0.5f, 1f);
            barTop.sizeDelta = new Vector2(0f, 96f); barTop.anchoredPosition = new Vector2(0f, 96f);
            barBottom = UiKit.Image(root, "BarBottom", null, new Color(0.07f, 0.04f, 0.02f, 1f), false).rectTransform;
            barBottom.anchorMin = new Vector2(0f, 0f); barBottom.anchorMax = new Vector2(1f, 0f); barBottom.pivot = new Vector2(0.5f, 0f);
            barBottom.sizeDelta = new Vector2(0f, 96f); barBottom.anchoredPosition = new Vector2(0f, -96f);

            voice = host.gameObject.GetComponent<AudioSource>();
            if (voice == null)
            {
                voice = host.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                if (SoundManager.Instance != null && SoundManager.Instance.sfxSource != null)
                    voice.outputAudioMixerGroup = SoundManager.Instance.sfxSource.outputAudioMixerGroup;
            }

            Dialogue = new DialogueBox(root, skin, assets, this);
            tap.onClick.AddListener(Dialogue.Advance);

            if (allowSkip)
            {
                skipButton = UiKit.Button(root, "Skip", skin.buttonYellow, new Vector2(230f, 84f), "SKIP", 36f, skin.iconPlay,
                    () => { if (StoryDirector.Instance != null) StoryDirector.Instance.RequestSkip(); });
                ((RectTransform)skipButton.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -112f), new Vector2(230f, 84f));
                skipButton.gameObject.SetActive(false);
            }

            curtain = UiKit.Image(root, "Curtain", null, new Color(1f, 0.94f, 0.84f, 0f), false, true);
            curtain.rectTransform.Stretch();
            curtain.gameObject.SetActive(false);
        }

        public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            if (voice == null) { UiSkin.Play(clip, volume); return; }
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }

        private void HideHud(bool hide)
        {
            CanvasGroup hud = menu != null ? menu.hudGroup : null;
            if (hud == null) return;
            hud.DOKill();
            if (hide) hudAlpha = hud.alpha <= 0.01f ? 1f : hud.alpha;
            hud.interactable = !hide;
            hud.blocksRaycasts = !hide;
            hud.DOFade(hide ? 0f : hudAlpha, 0.35f).SetUpdate(true);
        }

        private void SetPlayerControl(bool on)
        {
            Character c = player != null ? player : FindObjectOfType<Character>();
            if (c == null) return;
            c.enabled = on;
            NavMeshAgent agent = c.GetComponent<NavMeshAgent>();
            if (!on && agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.velocity = Vector3.zero;
            Animator anim = c.GetComponent<Animator>();
            if (!on && anim != null) anim.SetBool("IsMoving", false);
        }
    }

    // ======================= dialogue box =======================

    private class DialogueBox
    {
        private readonly RectTransform box;
        private readonly CanvasGroup group;
        private readonly TMP_Text nameText, body;
        private readonly RectTransform portrait, nextArrow;
        private readonly CutsceneStage stage;
        private readonly StoryAssets assets;
        private bool advance;
        private bool visible;

        public DialogueBox(RectTransform parent, UiSkin skin, StoryAssets assets, CutsceneStage stage)
        {
            this.stage = stage;
            this.assets = assets;

            Image panel = UiKit.Image(parent, "Dialogue", skin.panel, Color.white, true);
            box = panel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 290f));
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            // Portrait in a round wooden frame, overlapping the box's left edge.
            Image frame = UiKit.Image(box, "PortraitFrame", skin.buttonYellowSquare, Color.white, true);
            frame.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(166f, 34f), new Vector2(280f, 280f));
            Image face = UiKit.Image(frame.transform, "Portrait", assets.portrait, Color.white, false);
            face.rectTransform.Stretch(10f, 10f, 4f, 22f);
            portrait = frame.rectTransform;

            Image plate = UiKit.Image(box, "NamePlate", skin.titleBar, Color.white, true);
            plate.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(330f, 4f), new Vector2(440f, 82f));
            nameText = UiKit.Text(plate.transform, "Name", GrandpaName, 38f, UiSkin.Cream, true);
            nameText.rectTransform.Stretch(18f, 18f, 6f, 14f);

            body = UiKit.Text(box, "Body", "", 44f, UiSkin.DarkBrown, false, TextAlignmentOptions.TopLeft);
            body.enableAutoSizing = false;
            body.fontSize = 44f;
            body.lineSpacing = 6f;
            body.rectTransform.Stretch(338f, 70f, 66f, 40f);

            Image arrow = UiKit.Image(box, "Next", skin.buttonGreenSquare, Color.white, true);
            nextArrow = arrow.rectTransform.Place(new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-46f, 46f), new Vector2(66f, 66f));
            Image play = UiKit.Image(arrow.transform, "Icon", skin.iconPlay, Color.white, false);
            play.rectTransform.Stretch(14f, 12f, 10f, 16f);
            nextArrow.gameObject.SetActive(false);

            box.gameObject.SetActive(false);
        }

        public void Advance() { advance = true; }

        public void Hide()
        {
            if (!visible) return;
            visible = false;
            box.DOKill();
            group.DOKill();
            group.DOFade(0f, 0.2f).SetUpdate(true);
            box.DOAnchorPosY(-60f, 0.25f).SetEase(Ease.InBack).SetUpdate(true)
                .OnComplete(() => box.gameObject.SetActive(false));
        }

        private void Show()
        {
            if (visible) return;
            visible = true;
            box.gameObject.SetActive(true);
            box.DOKill(); group.DOKill();
            box.anchoredPosition = new Vector2(box.anchoredPosition.x, -340f);
            group.alpha = 0f;
            box.DOAnchorPosY(40f, 0.4f).SetEase(Ease.OutBack).SetUpdate(true);
            group.DOFade(1f, 0.2f).SetUpdate(true);
            portrait.localScale = Vector3.zero;
            portrait.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.12f).SetUpdate(true);
        }

        public IEnumerator Say(string speaker, string text, Func<bool> skipped)
        {
            Show();
            nameText.text = speaker;
            body.text = text;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
            int total = body.textInfo.characterCount;
            nextArrow.gameObject.SetActive(false);
            nextArrow.DOKill();
            advance = false;
            yield return new WaitForSecondsRealtime(0.15f);

            // Typewriter with a little "voice" blip and a talking wiggle.
            portrait.DOKill(true);
            Tween talk = portrait.DOScaleY(1.04f, 0.12f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
            float perChar = 0.026f;
            int shown = 0;
            float t = 0f;
            while (shown < total)
            {
                if (skipped()) { talk.Kill(); portrait.localScale = Vector3.one; yield break; }
                if (advance || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) { advance = false; shown = total; break; }
                t += Time.unscaledDeltaTime;
                int want = Mathf.Min(total, Mathf.FloorToInt(t / perChar));
                if (want > shown)
                {
                    char ch = body.textInfo.characterInfo[Mathf.Min(want - 1, total - 1)].character;
                    if (want / 3 != shown / 3 && !char.IsWhiteSpace(ch))
                        stage.Play(assets.voiceBlip, 0.35f, UnityEngine.Random.Range(1.25f, 1.6f));
                    shown = want;
                    // Small pause after punctuation so it reads like speech.
                    if (ch == '.' || ch == '!' || ch == '?' || ch == ',') t -= ch == ',' ? 0.08f : 0.16f;
                }
                body.maxVisibleCharacters = shown;
                yield return null;
            }
            body.maxVisibleCharacters = total;
            talk.Kill();
            portrait.localScale = Vector3.one;

            nextArrow.gameObject.SetActive(true);
            nextArrow.localScale = Vector3.one;
            nextArrow.DOAnchorPosY(54f, 0.4f).From(new Vector2(-46f, 42f)).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
            advance = false;
            while (!advance && !skipped())
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) break;
                yield return null;
            }
            advance = false;
            nextArrow.DOKill();
            nextArrow.gameObject.SetActive(false);
            if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
        }
    }

    // ======================= farm name card =======================

    private class FarmNameCard
    {
        private static readonly string[] Ideas =
        {
            "Sunny Meadow Farm", "Whisker Acres", "Cheddar Fields", "Clover Hill Farm", "Golden Sprout Farm",
            "Little Paws Farm", "Maple Burrow Farm", "Honeycomb Farm", "Acorn Valley", "Buttercup Farm",
            "Tiny Tail Ranch", "Carrot Top Farm", "Sweetpea Farm", "Willow Creek Farm",
        };
        public const int MaxLength = 22;

        private readonly RectTransform parent;
        private readonly UiSkin skin;
        private readonly CutsceneStage stage;

        public FarmNameCard(RectTransform parent, UiSkin skin, CutsceneStage stage)
        {
            this.parent = parent; this.skin = skin; this.stage = stage;
        }

        public IEnumerator Run(string current, Action<string> done)
        {
            Image dim = UiKit.Image(parent, "NameDim", null, new Color(0.08f, 0.05f, 0.02f, 0f), false, true);
            dim.rectTransform.Stretch();
            dim.DOFade(0.55f, 0.3f).SetUpdate(true);

            Image panel = UiKit.Image(dim.transform, "NamePanel", skin.panel, Color.white, true, true);
            RectTransform card = panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1000f, 560f));

            Image title = UiKit.Image(card, "TitleBar", skin.titleBar, Color.white, true);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(620f, 110f));
            UiKit.Text(title.transform, "Text", "NAME YOUR FARM", 60f, UiSkin.Cream, true).rectTransform.Stretch(20, 20, 8, 14);

            Image land = UiKit.Image(card, "Icon", skin.iconLand, Color.white, false);
            land.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(110f, 110f));
            land.transform.DOPunchRotation(new Vector3(0, 0, 12f), 1.2f, 4, 0.5f).SetLoops(-1).SetUpdate(true);

            TMP_Text hint = UiKit.Text(card, "Hint", "Grandpa is painting a brand-new sign for your farm!", 32f, UiSkin.Brown);
            hint.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(860f, 48f));

            // Text field on a cream inner panel.
            Image fieldBg = UiKit.Image(card, "Field", skin.panelInner, Color.white, true, true);
            RectTransform fieldRt = fieldBg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-54f, -282f), new Vector2(720f, 112f));
            RectTransform area = UiKit.Rect("TextArea", fieldRt).Stretch(28f, 28f, 14f, 18f);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text placeholder = UiKit.Text(area, "Placeholder", "Type a name...", 50f, new Color(UiSkin.Muted.r, UiSkin.Muted.g, UiSkin.Muted.b, 0.7f));
            placeholder.enableWordWrapping = false;
            placeholder.rectTransform.Stretch();
            TMP_Text text = UiKit.Text(area, "Text", "", 50f, UiSkin.DarkBrown);
            text.enableWordWrapping = false;
            text.enableAutoSizing = false;
            text.fontSize = 50f;
            text.rectTransform.Stretch();
            var input = fieldBg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = text.font;
            input.pointSize = 50f;
            input.characterLimit = MaxLength;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.caretColor = UiSkin.Brown;
            input.customCaretColor = true;
            input.caretWidth = 4;
            input.selectionColor = new Color(1f, 0.79f, 0.24f, 0.45f);
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.text = string.IsNullOrWhiteSpace(current) ? Ideas[UnityEngine.Random.Range(0, Ideas.Length)] : current;

            Button dice = UiKit.Button(card, "Dice", skin.buttonBlueSquare, new Vector2(112f, 112f), null, 0f, skin.iconRotate, null);
            ((RectTransform)dice.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(380f, -282f), new Vector2(112f, 112f));
            dice.onClick.AddListener(() =>
            {
                string pick;
                do pick = Ideas[UnityEngine.Random.Range(0, Ideas.Length)]; while (pick == input.text && Ideas.Length > 1);
                input.text = pick;
                stage.Play(StoryAssets.Get().dice, 0.8f, UnityEngine.Random.Range(0.95f, 1.15f));
                dice.transform.DOKill(true);
                dice.transform.DOPunchRotation(new Vector3(0, 0, 25f), 0.35f, 6, 0.6f).SetUpdate(true);
                fieldRt.DOKill(true);
                fieldRt.DOPunchScale(Vector3.one * 0.05f, 0.25f, 5, 0.6f).SetUpdate(true);
            });

            TMP_Text error = UiKit.Text(card, "Error", "", 28f, new Color32(201, 70, 44, 255));
            error.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(860f, 40f));

            bool submitted = false;
            string result = null;
            void TrySubmit()
            {
                string n = Clean(input.text);
                if (n.Length < 2)
                {
                    error.text = "Your farm needs a name (at least 2 letters)!";
                    UiSkin.Play(UiSkin.Get().sfxInvalid);
                    fieldRt.DOKill(true);
                    fieldRt.DOShakeAnchorPos(0.35f, new Vector2(16f, 0f), 18, 0f).SetUpdate(true);
                    return;
                }
                result = n;
                submitted = true;
            }

            Button ok = UiKit.Button(card, "Confirm", skin.buttonGreen, new Vector2(400f, 118f), "THAT'S IT!", 50f, skin.iconCheck, TrySubmit);
            ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(400f, 118f));
            input.onSubmit.AddListener(_ => TrySubmit());
            input.onValueChanged.AddListener(_ => error.text = "");

            card.localScale = Vector3.one * 0.6f;
            var cg = panel.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            stage.Play(StoryAssets.Get().pop, 0.9f);
            card.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetUpdate(true);
            cg.DOFade(1f, 0.2f).SetUpdate(true);
            yield return new WaitForSecondsRealtime(0.3f);
            input.ActivateInputField();
            input.MoveTextEnd(false);

            while (!submitted) yield return null;

            input.DeactivateInputField();
            land.transform.DOKill();
            card.DOKill();
            card.DOPunchScale(Vector3.one * 0.08f, 0.25f, 5, 0.6f).SetUpdate(true);
            yield return new WaitForSecondsRealtime(0.22f);
            cg.DOFade(0f, 0.25f).SetUpdate(true);
            card.DOScale(0.7f, 0.25f).SetEase(Ease.InBack).SetUpdate(true);
            yield return dim.DOFade(0f, 0.3f).SetUpdate(true).WaitForCompletion();
            UnityEngine.Object.Destroy(dim.gameObject);
            done(result);
        }

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
                if (!char.IsControl(c) && c != '<' && c != '>') sb.Append(c);
            string r = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            return r.Length > MaxLength ? r.Substring(0, MaxLength).Trim() : r;
        }
    }
}
