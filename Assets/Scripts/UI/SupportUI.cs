using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Support the game" for the itch.io release: the game is free with no ads, and players who
/// enjoy it can tip any amount on the itch.io page (opened in a new tab).
/// - The gift box (RewardManager) opens a gift card: COLLECT pays the free gift, and beside it a
///   TIP ON ITCH.IO button. The gift is always paid, whatever the player picks.
/// - A SUPPORT button on the main menu and in the options card opens the same card without a gift.
/// Everything is built at runtime in the UiSkin style. While GameLinks.ItchPage is empty the
/// Support buttons stay hidden and the gift box pays at once, as before.
/// </summary>
public class SupportUI : MonoBehaviour
{
    public static SupportUI Instance { get; private set; }

    private UiSkin skin;
    private MenuManager menu;
    private Canvas canvas;
    private CanvasScaler scaler, sourceScaler;
    private GameObject modal;
    private CanvasGroup modalGroup;
    private RectTransform panel;
    private TMP_Text body, title;
    private Image icon;
    private Button openButton, collectButton;
    private System.Action pendingGift;
    private WebLink openLink;
    private Button menuButton, optionsButton;
    private RectTransform doneButton;
    private Vector2 doneHome;
    private Sprite heart;
    private float timeScaleBefore = 1f;

    // Gift card button row (COLLECT, gap, TIP ON ITCH.IO), centred on the panel.
    private const float GiftCollectWidth = 340f;
    private const float GiftTipWidth = 400f;
    private const float GiftRowGap = 28f;

    private const string Pitch =
        "The Little Furmer is free to play, with no ads.\n" +
        "Enjoying your farm? Leave a tip of any size on our itch.io page. " +
        "A rating or a comment helps a lot too!";
    private const string GiftPitch =
        "Grandpa Whiskers left you a little gift:\n<size=130%><color=#E8463C>+${0}</color></size>\n" +
        "Liking the farm? The game is free with no ads. A tip of any size on itch.io helps us grow it!";
    private const string Thanks =
        "Thank you so much!\nThe itch.io page opened in a new tab.\nEvery tip, rating and kind word keeps the farm growing.";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance == null) new GameObject("SupportUI").AddComponent<SupportUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private IEnumerator Start()
    {
        // Let the menus and the runtime HUD (ProgressionUI) lay themselves out first.
        yield return null;
        yield return null;
        skin = UiSkin.Get();
        if (skin == null || UiManager.Instance == null) yield break;
        menu = FindObjectOfType<MenuManager>(true);
        heart = Resources.Load<Sprite>("LF_IconHeart");
        sourceScaler = UiManager.Instance.GetComponent<CanvasScaler>();

        BuildCanvas();
        BuildModal();
        BuildEntryButtons();
        Refresh();
    }

    /// <summary>Shows or hides the Support buttons (call after changing GameLinks.ItchPage).</summary>
    public void Refresh()
    {
        bool on = GameLinks.HasItchPage;
        if (menuButton != null) menuButton.gameObject.SetActive(on);
        if (optionsButton != null) optionsButton.gameObject.SetActive(on);
        // Options card: DONE and SUPPORT share the bottom row; DONE goes back to the middle without it.
        if (doneButton != null) doneButton.anchoredPosition = on ? doneHome + new Vector2(-190f, 0f) : doneHome;
        if (openLink != null) openLink.url = GameLinks.ItchPage;
        if (!on && modal != null) modal.SetActive(false);
    }

    private void LateUpdate()
    {
        // Same scaling as the game HUD (the WebGL build changes it for landscape at runtime).
        if (scaler != null && sourceScaler != null)
        {
            scaler.referenceResolution = sourceScaler.referenceResolution;
            scaler.matchWidthOrHeight = sourceScaler.matchWidthOrHeight;
        }
        // The settings card has its own SUPPORT button: hide the corner one behind it.
        if (menuButton != null && menu != null && menu.optionsPanel != null)
        {
            bool show = GameLinks.HasItchPage && !menu.optionsPanel.gameObject.activeSelf;
            if (menuButton.gameObject.activeSelf != show) menuButton.gameObject.SetActive(show);
        }
    }

    // ======================= building =======================

    private void BuildCanvas()
    {
        var go = new GameObject("SupportCanvas", typeof(RectTransform));
        go.layer = 5;
        DontDestroyOnLoad(go);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 350; // above the game and menu canvases, below the story overlay
        scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.referenceResolution = sourceScaler != null ? sourceScaler.referenceResolution : new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = sourceScaler != null ? sourceScaler.matchWidthOrHeight : 1f;
        go.AddComponent<GraphicRaycaster>();
    }

    private void BuildModal()
    {
        Image backdrop = UiKit.Image(canvas.transform, "SupportPanel", null, new Color(0.08f, 0.05f, 0.02f, 0.72f), false, true);
        backdrop.rectTransform.Stretch();
        modal = backdrop.gameObject;
        modalGroup = modal.AddComponent<CanvasGroup>();
        // Tapping the dim area closes the card.
        Button dim = modal.AddComponent<Button>();
        dim.transition = Selectable.Transition.None;
        dim.navigation = new Navigation { mode = Navigation.Mode.None };
        dim.onClick.AddListener(Close);

        Image p = UiKit.Image(modal.transform, "Panel", skin.panel, Color.white, true, true);
        panel = p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(900f, 620f));

        Image bar = UiKit.Image(p.transform, "TitleBar", skin.titleBar, Color.white, true);
        bar.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(560f, 104f));
        title = UiKit.Text(bar.transform, "Text", "SUPPORT THE GAME", 52f, UiSkin.Cream, true);
        title.rectTransform.Stretch(18, 18, 8, 14);

        // The cross sits in the cream band right of the title bar, clear of the panel edge and of
        // the text card below it.
        Button close = UiKit.Button(p.transform, "Close", skin.buttonRedSquare, new Vector2(76f, 76f), null, 0, skin.iconCross, Close);
        ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(76f, 76f));

        Image inner = UiKit.Image(p.transform, "Card", skin.panelInner, Color.white, true);
        inner.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(790f, 288f));
        icon = UiKit.Image(inner.transform, "Heart", heart != null ? heart : skin.iconGift, Color.white, false);
        icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 4f), new Vector2(150f, 150f));
        icon.transform.DOScale(1.07f, 0.9f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        body = UiKit.Text(inner.transform, "Body", Pitch, 34f, UiSkin.Brown, false, TextAlignmentOptions.Left);
        body.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(200f, 0f), new Vector2(560f, 260f));
        body.fontSizeMin = 24f;

        openButton = UiKit.Button(p.transform, "OpenItch", skin.buttonGreen, new Vector2(460f, 116f), "TIP ON ITCH.IO", 44f, heart, null);
        ((RectTransform)openButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(460f, 116f));
        openLink = openButton.gameObject.AddComponent<WebLink>();
        openLink.Opened = OnOpened;

        collectButton = UiKit.Button(p.transform, "Collect", skin.buttonGreen, new Vector2(340f, 116f), "COLLECT", 46f, skin.iconCash, Close);
        ((RectTransform)collectButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-(GiftCollectWidth + GiftRowGap + GiftTipWidth) / 2f + GiftCollectWidth / 2f, 74f), new Vector2(GiftCollectWidth, 116f));

        TMP_Text note = UiKit.Text(p.transform, "Note", "Opens in a new browser tab. The game stays free either way.", 30f, UiSkin.Muted, false);
        note.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(820f, 44f));

        modal.SetActive(false);
    }

    private void BuildEntryButtons()
    {
        // Main menu: a small gold button in a corner, out of the way of PLAY (WebUiPolish moves it
        // to the top-left, beside the fullscreen button, on desktop).
        if (menu != null && menu.mainMenuPanel != null)
        {
            menuButton = UiKit.Button(menu.mainMenuPanel.transform, "SupportButton", skin.buttonYellow, new Vector2(300f, 104f), "SUPPORT", 40f, heart, Open);
            ((RectTransform)menuButton.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(300f, 104f));
            menuButton.transform.localScale = Vector3.zero;
            menuButton.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.9f).SetUpdate(true);
        }

        // Options card (main menu and in game): a button under the volume rows.
        if (menu != null && menu.optionsPanel != null)
        {
            doneButton = menu.optionsPanel.transform.Find("DoneButton") as RectTransform;
            if (doneButton != null) doneHome = doneButton.anchoredPosition;
            Vector2 size = doneButton != null ? new Vector2(340f, doneButton.sizeDelta.y) : new Vector2(340f, 110f);
            float y = doneButton != null ? doneHome.y : 40f;
            optionsButton = UiKit.Button(menu.optionsPanel.transform, "SupportButton", skin.buttonYellow, size, "SUPPORT", 44f, heart, Open);
            ((RectTransform)optionsButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(190f, y), size);
        }
    }


    // ======================= open / close =======================

    /// <summary>True when the gift box should open the gift card instead of paying at once.</summary>
    public bool CanShowGift => modal != null && GameLinks.HasItchPage;

    /// <summary>Opens the card for the gift box. collect pays the gift when the card closes.</summary>
    public void OpenGift(int amount, System.Action collect)
    {
        if (!CanShowGift) { collect?.Invoke(); return; }
        if (pendingGift != null) { var prev = pendingGift; pendingGift = null; prev(); }
        pendingGift = collect;
        title.text = "A LITTLE GIFT!";
        icon.sprite = skin.iconGift;
        body.text = string.Format(GiftPitch, UiManager.FormatMoney(amount));
        UiKit.SetLabel(openButton, "TIP ON ITCH.IO");
        UiKit.SetSprite(openButton, skin.buttonYellow);
        collectButton.gameObject.SetActive(true);
        // COLLECT and TIP ON ITCH.IO as one row centred on the panel.
        float row = GiftCollectWidth + GiftRowGap + GiftTipWidth;
        ((RectTransform)collectButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-row / 2f + GiftCollectWidth / 2f, 74f), new Vector2(GiftCollectWidth, 116f));
        ((RectTransform)openButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(row / 2f - GiftTipWidth / 2f, 74f), new Vector2(GiftTipWidth, 116f));
        Show();
    }

    public void Open()
    {
        if (modal == null || !GameLinks.HasItchPage) return;
        title.text = "SUPPORT THE GAME";
        icon.sprite = heart != null ? heart : skin.iconGift;
        body.text = Pitch;
        UiKit.SetLabel(openButton, "TIP ON ITCH.IO");
        UiKit.SetSprite(openButton, skin.buttonGreen);
        collectButton.gameObject.SetActive(false);
        ((RectTransform)openButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(460f, 116f));
        Show();
    }

    private void Show()
    {
        openLink.url = GameLinks.ItchPage;
        // Reopened while the close fade runs: keep the time scale saved by the first open.
        if (!modal.activeSelf) timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;
        modal.SetActive(true);
        modalGroup.DOKill();
        modalGroup.alpha = 0f;
        modalGroup.DOFade(1f, 0.2f).SetUpdate(true);
        panel.DOKill();
        panel.localScale = Vector3.one * 0.85f;
        panel.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        UiSkin.Play(skin.sfxOpen);
    }

    public void Close()
    {
        if (modal == null || !modal.activeSelf) return;
        // The gift is paid however the card is closed (COLLECT, the cross or the dim area).
        if (pendingGift != null) { var pay = pendingGift; pendingGift = null; pay(); }
        else UiSkin.Play(skin.sfxClose);
        modalGroup.DOKill();
        modalGroup.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            modal.SetActive(false);
            Time.timeScale = timeScaleBefore;
        });
    }

    private void OnOpened()
    {
        body.text = Thanks;
        title.text = "THANK YOU!";
        icon.sprite = heart != null ? heart : skin.iconGift;
        UiKit.SetLabel(openButton, "OPEN AGAIN");
        UiSkin.Play(skin.sfxClaim);
        Transform t = body.transform.parent.Find("Heart");
        if (t != null)
        {
            t.DOKill(true);
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.3f, 0.5f, 5, 0.6f).SetUpdate(true)
                .OnComplete(() => t.DOScale(1.07f, 0.9f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true));
        }
    }
}
