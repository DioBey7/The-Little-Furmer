using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screens for challenges and the Free Farm, built at runtime on the game's HUD canvas in the
/// cozy farm board game style: a trophy button with a "ready to claim" badge, the challenges
/// board with the Level 4 card, completion toasts, and the Free Farm build tray.
/// </summary>
public partial class ProgressionUI : MonoBehaviour
{
    private UiSkin skin;
    private RectTransform canvasRoot;
    private RectTransform resourcePanel;
    private MenuManager menu;

    // HUD
    private Button trophyButton;
    private RectTransform trophyRoot;
    private GameObject badge;
    private TMP_Text badgeText;
    private Button buildButton;
    private int lastBadgeCount = -1;

    // Challenges board
    private GameObject board;
    private CanvasGroup boardGroup;
    private RectTransform boardPanel;
    private TMP_Text boardCount;
    private RectTransform boardBar;
    private readonly List<Row> rows = new List<Row>();
    private TMP_Text farmTitle, farmSub;
    private Button farmButton;
    private float timeScaleBeforeBoard = 1f;

    // Toasts
    private RectTransform toast;
    private CanvasGroup toastGroup;
    private TMP_Text toastTitle, toastBody;
    private Image toastIcon;
    private readonly Queue<(string title, string body, Sprite icon)> toastQueue = new Queue<(string, string, Sprite)>();
    private bool toastBusy;

    // Build mode
    private RectTransform tray;
    private RectTransform cardContent;
    private ScrollRect cardScroll;
    private readonly List<Button> tabButtons = new List<Button>();
    private readonly List<Card> cards = new List<Card>();
    private BuildCategory currentTab = BuildCategory.Crops;
    private RectTransform hint;
    private TMP_Text hintText;
    private RectTransform actionBar;
    private Button actRotate, actCancel, actConfirm, actMove, actSell, actDone;
    private float refreshTimer;

    private class Row
    {
        public ChallengeManager.Challenge c;
        public Image star;
        public TMP_Text title, desc, count;
        public RectTransform fill;
        public Button claim;
        public GameObject pill, done;
        public TMP_Text pillText;
    }

    private class Card
    {
        public BuildItem item;
        public Button button;
        public CanvasGroup group;
        public TMP_Text price;
        public TMP_Text note;
    }

    private static readonly (BuildCategory cat, string label)[] Tabs =
    {
        (BuildCategory.Crops, "CROPS"), (BuildCategory.Stocks, "STOCKS"), (BuildCategory.Shops, "SHOPS"),
        (BuildCategory.Helpers, "HELPERS"), (BuildCategory.Upgrades, "UPGRADES"), (BuildCategory.Perks, "PERKS"), (BuildCategory.Nature, "NATURE"), (BuildCategory.Props, "PROPS"),
    };

    private void Start()
    {
        skin = UiSkin.Get();
        if (skin == null || UiManager.Instance == null) { enabled = false; return; }
        canvasRoot = (RectTransform)UiManager.Instance.transform;
        Transform rp = canvasRoot.Find("ResourcePanelContainer");
        resourcePanel = rp as RectTransform;
        menu = FindObjectOfType<MenuManager>(true);

        BuildHud();
        BuildBoard();
        BuildToast();
        BuildMoodHud();
        BuildBuildMode();
        BuildMainMenuExtras();
        FreeFarmManager.FarmNameChanged += OnFarmNameChanged;

        if (ChallengeManager.Instance != null)
        {
            ChallengeManager.Instance.Changed += RefreshBoard;
            ChallengeManager.Instance.Completed += OnChallengeCompleted;
            ChallengeManager.Instance.FreeFarmUnlocked += OnFreeFarmUnlocked;
        }
        if (BuildController.Instance != null) BuildController.Instance.StateChanged += RefreshBuildMode;
        if (FreeFarmManager.Instance != null)
        {
            FreeFarmManager.Instance.Changed += RefreshCards;
            FreeFarmManager.Instance.LandBought += _ => ShowToast("NEW LAND!", "Your farm just got bigger.", skin.iconLand);
        }
        if (LevelManager.Instance != null) LevelManager.Instance.OnLevelStarted += OnLevelStarted;

        RefreshBoard();
        RefreshBuildMode();
    }

    private void OnDestroy()
    {
        if (ChallengeManager.Instance != null)
        {
            ChallengeManager.Instance.Changed -= RefreshBoard;
            ChallengeManager.Instance.Completed -= OnChallengeCompleted;
            ChallengeManager.Instance.FreeFarmUnlocked -= OnFreeFarmUnlocked;
        }
        if (BuildController.Instance != null) BuildController.Instance.StateChanged -= RefreshBuildMode;
        if (FreeFarmManager.Instance != null) FreeFarmManager.Instance.Changed -= RefreshCards;
        if (LevelManager.Instance != null) LevelManager.Instance.OnLevelStarted -= OnLevelStarted;
        FreeFarmManager.FarmNameChanged -= OnFarmNameChanged;
    }

    private void OnFarmNameChanged()
    {
        if (FreeFarmManager.IsActive && UiManager.Instance != null) UiManager.Instance.UpdateLevelText(FreeFarmManager.LevelIndex + 1);
        RefreshBoard();
    }

    // Progress bars: a sliced rounded track with a sliced fill whose right edge moves (no squashed caps).
    private RectTransform MakeBar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fillColor)
    {
        Image track = UiKit.Image(parent, name, skin.barBackground, Color.white, true);
        track.pixelsPerUnitMultiplier = 120f / size.y;
        track.rectTransform.Place(anchor, pivot, pos, size);
        Image fill = UiKit.Image(track.transform, "Fill", skin.barFill, fillColor, true);
        fill.pixelsPerUnitMultiplier = 120f / (size.y - 6f);
        RectTransform f = fill.rectTransform;
        f.anchorMin = new Vector2(0f, 0f); f.anchorMax = new Vector2(0f, 1f); f.pivot = new Vector2(0f, 0.5f);
        f.offsetMin = new Vector2(3f, 3f); f.offsetMax = new Vector2(3f, -3f);
        return f;
    }

    private static void SetBar(RectTransform fill, float value)
    {
        if (fill == null) return;
        value = Mathf.Clamp01(value);
        RectTransform track = (RectTransform)fill.parent;
        float inner = track.rect.width - 6f;
        float minW = Mathf.Min(inner, track.rect.height); // keeps the rounded caps whole
        fill.gameObject.SetActive(value > 0.001f);
        fill.anchorMax = new Vector2(0f, 1f);
        fill.sizeDelta = new Vector2(Mathf.Max(minW, inner * value), -6f);
    }

    private void OnLevelStarted()
    {
        RefreshBoard();
        RefreshBuildMode();
    }

    private bool MenuOpen => menu != null && menu.mainMenuPanel != null && menu.mainMenuPanel.gameObject.activeSelf;

    private void Update()
    {
        bool buildOn = BuildController.Instance != null && BuildController.Instance.CurrentMode != BuildController.Mode.Off;
        bool boardOn = board != null && board.activeSelf;
        bool gameOn = GameManager.Instance == null || GameManager.Instance.isGameActive;
        bool showHud = gameOn && !MenuOpen && !buildOn && !boardOn;
        // GOALS stays on screen while its board is open (it sits above the backdrop and closes it).
        bool showGoals = boardOn || (gameOn && !MenuOpen && !buildOn);

        if (trophyRoot != null && trophyRoot.gameObject.activeSelf != showGoals) trophyRoot.gameObject.SetActive(showGoals);
        bool showBuild = showHud && FreeFarmManager.IsActive;
        UpdateMoodHud(showHud, buildOn);
        if (buildButton != null && buildButton.gameObject.activeSelf != showBuild) buildButton.gameObject.SetActive(showBuild);

        if (buildOn)
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) { refreshTimer = 0.3f; RefreshCards(); RefreshActionBar(); }
        }
    }

    private void LateUpdate()
    {
        // Keep the trophy just under the "Total Items" card, whose height changes per level.
        if (trophyRoot != null && resourcePanel != null)
        {
            float y = resourcePanel.anchoredPosition.y - resourcePanel.rect.height - 18f;
            trophyRoot.anchoredPosition = new Vector2(resourcePanel.anchoredPosition.x + resourcePanel.rect.width * 0.5f, y);
        }
    }

    // ======================= HUD =======================

    private void BuildHud()
    {
        trophyRoot = UiKit.Rect("ChallengesButton", canvasRoot).Place(new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(124f, -370f), new Vector2(200f, 96f));
        trophyButton = UiKit.Button(trophyRoot, "Button", skin.buttonYellow, new Vector2(200f, 96f), "GOALS", 34f, skin.iconTrophy, ToggleBoard);
        ((RectTransform)trophyButton.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 96f));

        Image b = UiKit.Image(trophyRoot, "Badge", skin.buttonRedSquare, Color.white, true);
        b.rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -4f), new Vector2(50f, 50f));
        badgeText = UiKit.Text(b.transform, "Count", "1", 30f, UiSkin.Cream, true);
        badgeText.rectTransform.Stretch(2, 2, 2, 6);
        badge = b.gameObject;

        buildButton = UiKit.Button(canvasRoot, "BuildButton", skin.buttonGreen, new Vector2(290f, 120f), "BUILD", 52f, skin.iconHammer, OpenBuild);
        ((RectTransform)buildButton.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 34f), new Vector2(290f, 120f));
        buildButton.gameObject.SetActive(false);
    }

    private void UpdateBadge()
    {
        if (badge == null || ChallengeManager.Instance == null) return;
        int n = ChallengeManager.Instance.ClaimableCount;
        badge.SetActive(n > 0);
        badgeText.text = n.ToString();
        // One soft pop when something new is ready to claim; no looping motion.
        if (n > lastBadgeCount && lastBadgeCount >= 0)
        {
            Transform t = badge.transform;
            t.DOKill(true);
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.25f, 0.35f, 4, 0.6f).SetUpdate(true);
        }
        lastBadgeCount = n;
    }

    // ======================= Challenges board =======================

    private void BuildBoard()
    {
        Image backdrop = UiKit.Image(canvasRoot, "ChallengesBoard", null, new Color(0.08f, 0.05f, 0.02f, 0.72f), false, true);
        backdrop.rectTransform.Stretch();
        board = backdrop.gameObject;
        boardGroup = board.AddComponent<CanvasGroup>();

        Image panel = UiKit.Image(board.transform, "Panel", skin.panel, Color.white, true, true);
        boardPanel = panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1240f, 800f));

        Image title = UiKit.Image(panel.transform, "TitleBar", skin.titleBar, Color.white, true);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(520f, 110f));
        UiKit.Text(title.transform, "Text", "CHALLENGES", 64f, UiSkin.Cream, true).rectTransform.Stretch(20, 20, 8, 14);

        Button close = UiKit.Button(panel.transform, "Close", skin.buttonRedSquare, new Vector2(84f, 84f), null, 0, skin.iconCross, CloseBoard);
        ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -26f), new Vector2(84f, 84f));

        // Header line: just how many challenges are done, and a long progress bar beside it.
        boardCount = UiKit.Text(panel.transform, "Count", "COMPLETED 0 / 12", 40f, UiSkin.Brown, false, TextAlignmentOptions.Left);
        boardCount.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -112f), new Vector2(400f, 52f));
        boardBar = MakeBar(panel.transform, "Track", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-54f, -124f), new Vector2(700f, 32f), UiSkin.Leaf);

        // Scrolling list (two columns).
        RectTransform view = UiKit.Rect("List", panel.transform);
        view.anchorMin = new Vector2(0f, 0f); view.anchorMax = new Vector2(1f, 1f);
        view.offsetMin = new Vector2(40f, 214f); view.offsetMax = new Vector2(-40f, -176f);
        view.gameObject.AddComponent<RectMask2D>();
        Image viewHit = view.gameObject.AddComponent<Image>(); viewHit.color = new Color(0, 0, 0, 0);
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 40f;

        RectTransform content = UiKit.Rect("Content", view);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(570f, 140f);
        grid.spacing = new Vector2(20f, 16f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
        grid.padding = new RectOffset(0, 0, 4, 4);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content; scroll.viewport = view;

        if (ChallengeManager.Instance != null)
            foreach (var c in ChallengeManager.Instance.Challenges) rows.Add(BuildRow(content, c));

        // Level 4 card.
        Image card = UiKit.Image(panel.transform, "FreeFarmCard", skin.titleBar, Color.white, true);
        card.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(1160f, 160f));
        Image land = UiKit.Image(card.transform, "Icon", skin.iconLand, Color.white, false);
        land.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 4f), new Vector2(118f, 118f));
        farmTitle = UiKit.Text(card.transform, "Title", "LEVEL 4 · FREE FARM", 48f, UiSkin.Cream, true, TextAlignmentOptions.Left);
        farmTitle.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(166f, 4f), new Vector2(620f, 60f));
        farmSub = UiKit.Text(card.transform, "Sub", "Buy land and build your own farm, your way.", 32f, UiSkin.Cream, false, TextAlignmentOptions.TopLeft);
        farmSub.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(166f, 2f), new Vector2(640f, 64f));
        farmButton = UiKit.Button(card.transform, "Play", skin.buttonGreen, new Vector2(300f, 116f), "PLAY", 48f, skin.iconPlay, OnFarmButton);
        ((RectTransform)farmButton.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 4f), new Vector2(300f, 116f));
        // Centre the lock / play icon and the "0/12" label on the raised face of the button, not
        // on the whole sprite (its thick bottom edge pulled them down).
        LiftContent(farmButton.transform, "Icon", 8f);
        LiftContent(farmButton.transform, "Label", 12f);

        board.SetActive(false);
    }

    private static void LiftContent(Transform button, string child, float up)
    {
        if (button.Find(child) is RectTransform rt) rt.anchoredPosition += new Vector2(0f, up);
    }

    private Row BuildRow(Transform parent, ChallengeManager.Challenge c)
    {
        var r = new Row { c = c };
        Image bg = UiKit.Image(parent, c.id, skin.panelInner, Color.white, true);

        r.star = UiKit.Image(bg.transform, "Star", skin.iconStar, Color.white, false);
        r.star.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 2f), new Vector2(78f, 78f));

        r.title = UiKit.Text(bg.transform, "Title", c.title.ToUpperInvariant(), 36f, UiSkin.Brown, false, TextAlignmentOptions.Left);
        r.title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(102f, -10f), new Vector2(276f, 44f));
        r.desc = UiKit.Text(bg.transform, "Desc", c.description, 29f, UiSkin.Muted, false, TextAlignmentOptions.Left);
        r.desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(102f, -54f), new Vector2(276f, 36f));

        r.fill = MakeBar(bg.transform, "Track", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(102f, 16f), new Vector2(140f, 26f), UiSkin.Leaf);
        r.count = UiKit.Text(bg.transform, "Count", "0/0", 27f, UiSkin.Muted, false, TextAlignmentOptions.Left);
        r.count.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(252f, 12f), new Vector2(130f, 34f));

        // Reward: price pill, claim button, or done mark.
        Image pill = UiKit.Image(bg.transform, "Reward", skin.titleBar, Color.white, true);
        pill.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(160f, 74f));
        Image coin = UiKit.Image(pill.transform, "Coin", skin.iconCash, Color.white, false);
        coin.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 3f), new Vector2(44f, 44f));
        r.pillText = UiKit.Text(pill.transform, "Text", "$" + UiManager.FormatMoney(c.reward), 34f, UiSkin.Gold, true);
        r.pillText.rectTransform.Stretch(58f, 10f, 8f, 14f);
        r.pill = pill.gameObject;

        r.claim = UiKit.Button(bg.transform, "Claim", skin.buttonGreen, new Vector2(176f, 84f), "CLAIM", 34f, skin.iconCash, () => Claim(r));
        ((RectTransform)r.claim.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 2f), new Vector2(176f, 84f));

        RectTransform done = UiKit.Rect("Done", bg.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(160f, 74f));
        Image check = UiKit.Image(done, "Check", skin.iconCheck, UiSkin.Leaf, false);
        check.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(56f, 56f));
        UiKit.Text(done, "Text", "DONE", 32f, UiSkin.Leaf, false, TextAlignmentOptions.Left).rectTransform.Stretch(62f, 0f, 0f, 0f);
        r.done = done.gameObject;
        return r;
    }

    private void RefreshBoard()
    {
        ChallengeManager cm = ChallengeManager.Instance;
        if (cm == null) return;
        UpdateBadge();
        if (board == null) return;

        foreach (Row r in rows)
        {
            bool complete = cm.IsComplete(r.c), claimed = cm.IsClaimed(r.c);
            long p = cm.Progress(r.c);
            SetBar(r.fill, r.c.target > 0 ? (float)p / r.c.target : 0f);
            string fmt(long v) => r.c.stat == ChallengeManager.Stat.Earned ? "$" + UiManager.FormatMoney((int)v) : UiManager.FormatMoney((int)v);
            r.count.text = fmt(p) + "/" + fmt(r.c.target);
            r.star.color = complete ? Color.white : new Color(0.55f, 0.45f, 0.36f, 0.45f);
            r.claim.gameObject.SetActive(complete && !claimed);
            r.pill.SetActive(!complete);
            r.done.SetActive(claimed);
            r.fill.GetComponent<Image>().color = complete ? UiSkin.Gold : UiSkin.Leaf;
        }

        int done = cm.CompletedCount, total = cm.TotalCount;
        boardCount.text = "COMPLETED <color=#C9821B>" + done + " / " + total + "</color>";
        SetBar(boardBar, total > 0 ? (float)done / total : 0f);

        bool unlocked = FreeFarmManager.IsUnlocked;
        bool inFarm = FreeFarmManager.IsActive;
        farmTitle.text = "LEVEL 4 · " + FreeFarmManager.DisplayName;
        farmButton.interactable = unlocked;
        if (!unlocked)
        {
            UiKit.SetSprite(farmButton, skin.buttonGray);
            UiKit.SetLabel(farmButton, done + "/" + total);
            farmSub.text = "Buy land and build your own farm, your way.";
        }
        else if (inFarm)
        {
            UiKit.SetSprite(farmButton, skin.buttonBlue);
            UiKit.SetLabel(farmButton, "STORY");
            farmSub.text = "You are building here. Your farm is saved, come back any time.";
        }
        else
        {
            UiKit.SetSprite(farmButton, skin.buttonGreen);
            UiKit.SetLabel(farmButton, "PLAY");
            farmSub.text = "Unlocked! Buy land and build your own farm, your way.";
        }
        // One icon slot, centered with the label: a lock while closed, play / home once open.
        Transform icon = farmButton.transform.Find("Icon");
        if (icon != null && icon.TryGetComponent(out Image iconImg))
            iconImg.sprite = !unlocked ? skin.iconLock : inFarm ? skin.iconHome : skin.iconPlay;
    }

    private void Claim(Row r)
    {
        if (ChallengeManager.Instance == null) return;
        int paid = ChallengeManager.Instance.Claim(r.c);
        if (paid <= 0) return;
        if (UiManager.Instance != null) UiManager.Instance.AddNotification("+$" + UiManager.FormatMoney(paid) + " REWARD!", Color.yellow);
        UiSkin.Play(skin.sfxClaim);
        Transform t = r.done.transform;
        t.DOKill(true);
        t.localScale = Vector3.one * 0.4f;
        t.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    private void ToggleBoard()
    {
        if (board.activeSelf) CloseBoard();
        else OpenBoard();
    }

    private void OpenBoard()
    {
        if (board.activeSelf) return;
        RefreshBoard();
        UiSkin.Play(skin.sfxOpen);
        // Narrow canvases (small browser frames draw the UI bigger): slide the board right so the
        // GOALS button on the left never covers it.
        if (boardPanel != null && canvasRoot != null)
            boardPanel.anchoredPosition = new Vector2(Mathf.Max(0f, 250f + boardPanel.rect.width * 0.5f - canvasRoot.rect.width * 0.5f), boardPanel.anchoredPosition.y);
        board.SetActive(true);
        board.transform.SetAsLastSibling();
        if (trophyRoot != null) trophyRoot.SetAsLastSibling(); // GOALS stays visible above the dimmed backdrop
        if (toast != null && toast.gameObject.activeSelf) toast.SetSiblingIndex(board.transform.GetSiblingIndex() - 1);
        timeScaleBeforeBoard = Time.timeScale;
        Time.timeScale = 0f;
        BuildController.SetPlayerControl(false);
        boardGroup.DOKill();
        boardGroup.alpha = 0f;
        boardGroup.DOFade(1f, 0.25f).SetUpdate(true);
        boardPanel.DOKill();
        boardPanel.localScale = Vector3.one * 0.85f;
        boardPanel.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    private void CloseBoard()
    {
        if (!board.activeSelf) return;
        UiSkin.Play(skin.sfxClose);
        boardGroup.DOKill();
        boardGroup.DOFade(0f, 0.18f).SetUpdate(true).OnComplete(() =>
        {
            board.SetActive(false);
            Time.timeScale = timeScaleBeforeBoard <= 0f ? 1f : timeScaleBeforeBoard;
            if (BuildController.Instance == null || BuildController.Instance.CurrentMode == BuildController.Mode.Off)
                BuildController.SetPlayerControl(true);
        });
    }

    private void OnFarmButton()
    {
        FreeFarmManager ff = FreeFarmManager.Instance;
        if (ff == null || !FreeFarmManager.IsUnlocked) return;
        board.SetActive(false);
        Time.timeScale = 1f;
        BuildController.SetPlayerControl(true);
        if (FreeFarmManager.IsActive) ff.ExitToStory();
        else if (!ff.HasVisited && FreeFarmManager.FirstVisitHook != null)
        {
            // The Level 4 cutscene plays, names the farm, then opens it.
            FreeFarmManager.FirstVisitHook(() => { if (!FreeFarmManager.IsActive) ff.Enter(); });
        }
        else { UiSkin.Play(skin.sfxUnlock); ff.Enter(); }
    }

    // ======================= toasts =======================

    private void BuildToast()
    {
        Image bg = UiKit.Image(canvasRoot, "ProgressToast", skin.titleBar, Color.white, true);
        // Small and short: it slides in under the level bar and gets out of the way.
        toast = bg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(620f, 92f));
        toastGroup = bg.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastIcon = UiKit.Image(bg.transform, "Icon", skin.iconStar, Color.white, false);
        toastIcon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 2f), new Vector2(60f, 60f));
        toastTitle = UiKit.Text(bg.transform, "Title", "", 32f, UiSkin.Gold, true, TextAlignmentOptions.Left);
        toastTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -8f), new Vector2(500f, 38f));
        toastBody = UiKit.Text(bg.transform, "Body", "", 27f, UiSkin.Cream, false, TextAlignmentOptions.TopLeft);
        toastBody.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -46f), new Vector2(500f, 36f));
        bg.gameObject.SetActive(false);
    }

    public void ShowToast(string title, string body, Sprite icon)
    {
        toastQueue.Enqueue((title, body, icon));
        if (!toastBusy) NextToast();
    }

    private void NextToast()
    {
        if (toastQueue.Count == 0) { toastBusy = false; toast.gameObject.SetActive(false); return; }
        toastBusy = true;
        var (title, body, icon) = toastQueue.Dequeue();
        toastTitle.text = title;
        toastBody.text = body;
        toastIcon.sprite = icon != null ? icon : skin.iconStar;
        toast.gameObject.SetActive(true);
        toast.SetAsLastSibling();
        // Never cover the challenges board.
        if (board != null && board.activeSelf) toast.SetSiblingIndex(board.transform.GetSiblingIndex());
        // Below the build hint when it is showing.
        float y = hint != null && hint.gameObject.activeSelf ? -262f : -206f; // below the cash and level pills
        toast.DOKill();
        toastGroup.DOKill();
        toast.localScale = Vector3.one;
        toast.anchoredPosition = new Vector2(0f, y + 40f);
        toastGroup.alpha = 0f;
        DOTween.Sequence().SetUpdate(true).SetTarget(toast)
            .Append(toast.DOAnchorPosY(y, 0.3f).SetEase(Ease.OutCubic))
            .Join(toastGroup.DOFade(1f, 0.25f))
            .AppendInterval(2.2f)
            .Append(toastGroup.DOFade(0f, 0.3f))
            .OnComplete(NextToast);
    }

    private readonly List<ChallengeManager.Challenge> pendingDone = new List<ChallengeManager.Challenge>();

    private void OnChallengeCompleted(ChallengeManager.Challenge c)
    {
        // Several at once become one small note instead of a stack of banners.
        pendingDone.Add(c);
        CancelInvoke(nameof(FlushChallengeToast));
        Invoke(nameof(FlushChallengeToast), 0.4f);
    }

    private void FlushChallengeToast()
    {
        if (pendingDone.Count == 0) return;
        if (pendingDone.Count == 1)
            ShowToast("CHALLENGE COMPLETE!", pendingDone[0].title + " · claim it in GOALS", skin.iconTrophy);
        else
            ShowToast(pendingDone.Count + " CHALLENGES DONE!", "Claim your rewards in GOALS", skin.iconTrophy);
        pendingDone.Clear();
        UiSkin.Play(skin.sfxChallenge);
    }

    private void OnFreeFarmUnlocked()
    {
        ShowToast("LEVEL 4 UNLOCKED!", "Free Farm is open. Tap GOALS and press PLAY.", skin.iconLand);
        UiSkin.Play(skin.sfxUnlock);
    }

    // ======================= build mode =======================

    private void BuildBuildMode()
    {
        // Hint banner.
        Image h = UiKit.Image(canvasRoot, "BuildHint", skin.titleBar, Color.white, true);
        hint = h.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(860f, 54f));
        hintText = UiKit.Text(h.transform, "Text", "", 24f, UiSkin.Cream, false);
        hintText.rectTransform.Stretch(18, 18, 4, 9);
        hint.gameObject.SetActive(false);

        // Tray with tabs and cards.
        Image t = UiKit.Image(canvasRoot, "BuildTray", skin.panel, Color.white, true, true);
        tray = t.rectTransform;
        tray.anchorMin = new Vector2(0f, 0f); tray.anchorMax = new Vector2(1f, 0f); tray.pivot = new Vector2(0.5f, 0f);
        tray.offsetMin = new Vector2(24f, 18f); tray.offsetMax = new Vector2(-24f, 18f + 330f);

        RectTransform tabRow = UiKit.Rect("Tabs", tray);
        tabRow.anchorMin = new Vector2(0f, 1f); tabRow.anchorMax = new Vector2(1f, 1f); tabRow.pivot = new Vector2(0f, 1f);
        tabRow.offsetMin = new Vector2(26f, -100f); tabRow.offsetMax = new Vector2(-130f, -18f);
        var hl = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 12f; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childAlignment = TextAnchor.MiddleLeft;
        foreach (var (cat, label) in Tabs)
        {
            BuildCategory c = cat;
            Button b = UiKit.Button(tabRow, "Tab_" + label, skin.buttonGray, new Vector2(192f, 78f), label, 26f, TabIcon(cat), () => SelectTab(c));
            tabButtons.Add(b);
        }

        Button close = UiKit.Button(tray, "Done", skin.buttonRedSquare, new Vector2(84f, 84f), null, 0, skin.iconCross, CloseBuild);
        ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(84f, 84f));

        RectTransform view = UiKit.Rect("Cards", tray);
        view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
        view.offsetMin = new Vector2(26f, 18f); view.offsetMax = new Vector2(-26f, -112f);
        view.gameObject.AddComponent<RectMask2D>();
        Image vh = view.gameObject.AddComponent<Image>(); vh.color = new Color(0, 0, 0, 0);
        cardScroll = view.gameObject.AddComponent<ScrollRect>();
        cardScroll.vertical = false; cardScroll.movementType = ScrollRect.MovementType.Clamped; cardScroll.scrollSensitivity = 40f;
        cardContent = UiKit.Rect("Content", view);
        cardContent.anchorMin = new Vector2(0f, 0f); cardContent.anchorMax = new Vector2(0f, 1f); cardContent.pivot = new Vector2(0f, 0.5f);
        cardContent.offsetMin = Vector2.zero; cardContent.offsetMax = Vector2.zero;
        var ch = cardContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        ch.spacing = 16f; ch.childControlWidth = false; ch.childControlHeight = false; ch.childForceExpandWidth = false; ch.childAlignment = TextAnchor.MiddleLeft;
        cardContent.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        cardScroll.content = cardContent; cardScroll.viewport = view;

        BuildCatalog cat2 = BuildCatalog.Load();
        if (cat2 != null)
            foreach (BuildItem it in cat2.items) if (it != null && it.prefab != null) cards.Add(BuildCard(it));

        tray.gameObject.SetActive(false);

        // Action bar for placing / moving / a selected building.
        actionBar = UiKit.Rect("BuildActions", canvasRoot).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1200f, 130f));
        var ah = actionBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        ah.spacing = 18f; ah.childControlWidth = false; ah.childControlHeight = false; ah.childForceExpandWidth = false; ah.childAlignment = TextAnchor.MiddleCenter;
        actMove = UiKit.Button(actionBar, "Move", skin.buttonBlue, new Vector2(230f, 120f), "MOVE", 40f, skin.iconMove, () => BuildController.Instance.BeginMove());
        actRotate = UiKit.Button(actionBar, "Rotate", skin.buttonBlue, new Vector2(220f, 120f), "TURN", 40f, skin.iconRotate, () => BuildController.Instance.Rotate());
        actCancel = UiKit.Button(actionBar, "Cancel", skin.buttonRedSquare, new Vector2(120f, 120f), null, 0, skin.iconCross, () => BuildController.Instance.CancelAction());
        actSell = UiKit.Button(actionBar, "Sell", skin.buttonRed, new Vector2(340f, 120f), "REMOVE", 40f, skin.iconCash, () => BuildController.Instance.SellSelected());
        actConfirm = UiKit.Button(actionBar, "Confirm", skin.buttonGreen, new Vector2(340f, 120f), "BUILD", 44f, skin.iconCheck, () => BuildController.Instance.ConfirmPlace());
        actDone = UiKit.Button(actionBar, "Done", skin.buttonGreenSquare, new Vector2(120f, 120f), null, 0, skin.iconCheck, () => BuildController.Instance.CancelAction());
        actionBar.gameObject.SetActive(false);

        SelectTab(BuildCategory.Crops);
    }

    private Sprite TabIcon(BuildCategory c)
    {
        switch (c)
        {
            case BuildCategory.Crops: return skin.iconSprout;
            case BuildCategory.Stocks: return skin.iconCrate;
            case BuildCategory.Shops: return skin.iconShop;
            case BuildCategory.Helpers: return skin.iconHome;
            case BuildCategory.Upgrades: return skin.iconUpgrade;
            case BuildCategory.Perks: return skin.iconSmile;
            case BuildCategory.Nature: return skin.iconTree;
            default: return skin.iconBarrel;
        }
    }

    private Card BuildCard(BuildItem it)
    {
        var card = new Card { item = it };
        Image bg = UiKit.Image(cardContent, "Card_" + it.id, skin.panelInner, Color.white, true, true);
        bg.rectTransform.sizeDelta = new Vector2(196f, 190f);
        card.button = bg.gameObject.AddComponent<Button>();
        card.button.targetGraphic = bg;
        card.button.navigation = new Navigation { mode = Navigation.Mode.None };
        card.button.transition = Selectable.Transition.None;
        bg.canvasRenderer.SetColor(Color.white);
        card.button.onClick.AddListener(() => OnCard(card));
        card.button.onClick.AddListener(() => { if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound(); });
        card.group = bg.gameObject.AddComponent<CanvasGroup>();

        Image thumb = UiKit.Image(bg.transform, "Thumb", it.icon, Color.white, false);
        thumb.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(112f, 112f));
        TMP_Text name = UiKit.Text(bg.transform, "Name", it.title.ToUpperInvariant(), 24f, UiSkin.Brown, false);
        name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(184f, 32f));
        Image coin = UiKit.Image(bg.transform, "Coin", skin.iconCash, Color.white, false);
        coin.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 10f), new Vector2(34f, 34f));
        card.price = UiKit.Text(bg.transform, "Price", "$" + UiManager.FormatMoney(it.price), 28f, UiSkin.Brown, false, TextAlignmentOptions.Left);
        card.price.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-30f, 8f), new Vector2(110f, 36f));
        card.note = UiKit.Text(bg.transform, "Note", "", 22f, new Color32(201, 69, 55, 255), false);
        card.note.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(180f, 28f));
        bg.gameObject.AddComponent<PressFeedback>();
        return card;
    }

    private void SelectTab(BuildCategory c)
    {
        if (currentTab != c && tray != null && tray.gameObject.activeInHierarchy) UiSkin.Play(skin.sfxTab);
        currentTab = c;
        HidePerkTip(null);
        for (int i = 0; i < tabButtons.Count; i++)
            UiKit.SetSprite(tabButtons[i], Tabs[i].cat == c ? skin.buttonYellow : skin.buttonGray);
        foreach (Card card in cards) card.button.gameObject.SetActive(card.item.category == c);
        foreach (PerkCard pc in perkCards) pc.button.gameObject.SetActive(c == BuildCategory.Perks);
        if (cardScroll != null) cardScroll.horizontalNormalizedPosition = 0f;
        if (tray != null && tray.gameObject.activeInHierarchy)
        {
            int k = 0;
            foreach (Transform card in cardContent)
            {
                if (!card.gameObject.activeSelf) continue;
                card.DOKill(true);
                card.localScale = Vector3.one * 0.8f;
                card.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetDelay(k++ * 0.03f).SetUpdate(true);
            }
        }
        RefreshCards();
    }

    private void RefreshCards()
    {
        FreeFarmManager ff = FreeFarmManager.Instance;
        if (ff == null) return;
        RefreshPerkCards();
        int cash = ff.Cash;
        foreach (Card card in cards)
        {
            if (!card.button.gameObject.activeSelf) continue;
            bool limit = ff.IsAtLimit(card.item);
            bool afford = cash >= card.item.price;
            card.group.alpha = !limit && afford ? 1f : 0.55f;
            card.note.text = limit ? "BUILT" : (!afford ? "NEED CASH" : "");
            card.price.color = afford ? (Color)UiSkin.Brown : new Color32(201, 69, 55, 255);
        }
    }

    private void OnCard(Card card)
    {
        FreeFarmManager ff = FreeFarmManager.Instance;
        if (ff == null || BuildController.Instance == null) return;
        if (ff.IsAtLimit(card.item))
        {
            ShowToast("ALREADY BUILT", "You can have one " + card.item.title + ". Tap it on the farm to move it.", skin.iconHammer);
            return;
        }
        if (ff.Cash < card.item.price)
        {
            card.button.transform.DOKill(true);
            card.button.transform.DOPunchPosition(new Vector3(10f, 0f, 0f), 0.3f, 10, 1f).SetUpdate(true);
            UiSkin.Play(skin.sfxInvalid);
            return;
        }
        BuildController.Instance.BeginPlace(card.item);
        int pad = ff.PadKind(card.item);
        if (pad != 0) ShowToast(card.item.title.ToUpperInvariant(), pad == 1 ? "Place it next to a stock without an upgrade pad." : "Place it next to a 9-hole crop plot without an upgrade pad.", card.item.icon);
    }

    // The build tray slides up and its cards pop in one after another.
    private void AnimateTrayIn()
    {
        tray.DOKill();
        Vector2 home = new Vector2(tray.anchoredPosition.x, 18f);
        tray.anchoredPosition = home - new Vector2(0f, 360f);
        tray.DOAnchorPos(home, 0.32f).SetEase(Ease.OutBack, 0.8f).SetUpdate(true);
        int i = 0;
        foreach (Transform card in cardContent)
        {
            if (!card.gameObject.activeSelf) continue;
            card.DOKill(true);
            card.localScale = Vector3.one * 0.6f;
            card.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetDelay(0.12f + i * 0.035f).SetUpdate(true);
            i++;
        }
    }

    private void OpenBuild()
    {
        if (BuildController.Instance != null) BuildController.Instance.Open();
    }

    private void CloseBuild()
    {
        if (BuildController.Instance != null) BuildController.Instance.Close();
    }

    private void RefreshBuildMode()
    {
        if (tray == null || BuildController.Instance == null) return;
        BuildController bc = BuildController.Instance;
        BuildController.Mode m = bc.CurrentMode;
        bool on = m != BuildController.Mode.Off;

        bool trayWas = tray.gameObject.activeSelf;
        tray.gameObject.SetActive(m == BuildController.Mode.Browse);
        if (!trayWas && tray.gameObject.activeSelf) AnimateTrayIn();
        if (!tray.gameObject.activeSelf) HidePerkTip(null);
        // No hint banner in build mode: the Level 4 tutorial explains building instead.
        hint.gameObject.SetActive(false);
        actionBar.gameObject.SetActive(m == BuildController.Mode.Place || m == BuildController.Mode.Move || m == BuildController.Mode.Selected);
        if (toast != null) toast.anchoredPosition = new Vector2(0f, -186f);
        if (on)
        {
            hint.SetAsLastSibling();
            tray.SetAsLastSibling();
            actionBar.SetAsLastSibling();
        }

        switch (m)
        {
            case BuildController.Mode.Browse: hintText.text = "PICK AN ITEM  ·  DRAG TO LOOK AROUND  ·  TAP A BUILDING TO EDIT"; break;
            case BuildController.Mode.Place:
                int pad = FreeFarmManager.Instance != null ? FreeFarmManager.Instance.PadKind(bc.PendingItem) : 0;
                hintText.text = pad == 1 ? "PUT IT NEXT TO A STOCK THAT HAS NO UPGRADE PAD YET"
                              : pad == 2 ? "PUT IT NEXT TO A 9-HOLE CROP PLOT THAT HAS NO UPGRADE PAD YET"
                              : "TAP THE GROUND TO AIM  ·  TURN TO ROTATE  ·  GREEN MEANS IT FITS";
                break;
            case BuildController.Mode.Move: hintText.text = "DRAG THE MAP OR TAP THE GROUND TO MOVE IT"; break;
            case BuildController.Mode.Selected: hintText.text = bc.Selected != null && bc.Selected.Item != null ? bc.Selected.Item.title.ToUpperInvariant() + "  ·  MOVE IT, TURN IT OR REMOVE IT" : ""; break;
        }

        actMove.gameObject.SetActive(m == BuildController.Mode.Selected);
        actSell.gameObject.SetActive(m == BuildController.Mode.Selected);
        actDone.gameObject.SetActive(m == BuildController.Mode.Selected);
        actRotate.gameObject.SetActive(on && m != BuildController.Mode.Browse);
        actCancel.gameObject.SetActive(m == BuildController.Mode.Place || m == BuildController.Mode.Move);
        actConfirm.gameObject.SetActive(m == BuildController.Mode.Place || m == BuildController.Mode.Move);
        RefreshActionBar();
        if (m == BuildController.Mode.Browse) RefreshCards();
    }

    private void RefreshActionBar()
    {
        BuildController bc = BuildController.Instance;
        if (bc == null || actionBar == null || !actionBar.gameObject.activeSelf) return;
        if (bc.CurrentMode == BuildController.Mode.Place && bc.PendingItem != null)
        {
            UiKit.SetLabel(actConfirm, "BUILD $" + UiManager.FormatMoney(bc.PendingItem.price));
            UiKit.SetSprite(actConfirm, bc.PlacementValid ? skin.buttonGreen : skin.buttonGray);
        }
        else if (bc.CurrentMode == BuildController.Mode.Move)
        {
            UiKit.SetLabel(actConfirm, "PLACE");
            UiKit.SetSprite(actConfirm, bc.PlacementValid ? skin.buttonGreen : skin.buttonGray);
        }
        else if (bc.CurrentMode == BuildController.Mode.Selected && bc.Selected != null && FreeFarmManager.Instance != null)
        {
            int back = FreeFarmManager.Instance.SellValue(bc.Selected);
            UiKit.SetLabel(actSell, back > 0 ? "REMOVE +$" + UiManager.FormatMoney(back) : "REMOVE");
        }
    }
}
