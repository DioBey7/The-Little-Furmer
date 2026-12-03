using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Game-wide UI touches for the itch.io WebGL release, applied at runtime so no scene edits are needed:
/// - Small browser frames (itch.io embeds at 960x540): every screen-space canvas is drawn up to 25%
///   larger so text stays readable.
/// - Buttons: icon and label centred together, contents sink with the pressed sprite, and a small
///   grow on mouse-over.
/// - A fullscreen button in the top-right corner of the main menu and the game HUD.
/// </summary>
public class WebUiPolish : MonoBehaviour
{
    private const float MaxBoost = 1.25f;      // at 540 px tall
    private const float FullHeight = 900f;     // no boost from this height up

    private readonly Dictionary<CanvasScaler, (Vector2 original, Vector2 applied)> scalers =
        new Dictionary<CanvasScaler, (Vector2, Vector2)>();
    private readonly Dictionary<CanvasScaler, float> matchBefore = new Dictionary<CanvasScaler, float>();
    private float nextScan;
    private int lastW, lastH;
    private Sprite fullscreenIcon;
    private Button hudFullscreen, menuFullscreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectOfType<WebUiPolish>() != null) return;
        var go = new GameObject("WebUiPolish");
        DontDestroyOnLoad(go);
        go.AddComponent<WebUiPolish>();
    }

    private void Start()
    {
        fullscreenIcon = Resources.Load<Sprite>("LF_IconFullscreen");
    }

    private void LateUpdate()
    {
        bool resized = Screen.width != lastW || Screen.height != lastH;
        if (!resized && Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.5f;
        lastW = Screen.width; lastH = Screen.height;

        BoostCanvases();
        PolishButtons();
        EnlargePadLabels();
        EnsureFullscreenButtons();
    }

    // ---------------- readable sizes on small screens ----------------

    /// <summary>Editor testing: pretend the screen is this many pixels tall (0 = real size).</summary>
    public static float TestHeight;

    public static float Boost()
    {
        float h = TestHeight > 0f ? TestHeight : Mathf.Min(Screen.width, Screen.height);
        return Mathf.Clamp(1f + (MaxBoost - 1f) * (FullHeight - h) / (FullHeight - 540f), 1f, MaxBoost);
    }

    private void BoostCanvases()
    {
        float boost = Boost();
        foreach (var s in FindObjectsOfType<CanvasScaler>(true))
        {
            if (s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
            if (s.name == "SupportCanvas") continue; // copies the game HUD's scaler every frame
            var c = s.GetComponent<Canvas>();
            if (c == null || c.renderMode == RenderMode.WorldSpace || !c.isRootCanvas) continue;
            if (!scalers.TryGetValue(s, out var rec) || s.referenceResolution != rec.applied)
                rec = (s.referenceResolution, s.referenceResolution); // first time, or someone else changed it
            Vector2 want = rec.original / boost;
            if (s.referenceResolution != want) s.referenceResolution = want;
            // Canvases laid out for a portrait phone (the main menu) are matched on height in a
            // landscape browser, so they keep their proportions instead of growing with the width.
            if (rec.original.y > rec.original.x)
            {
                if (!matchBefore.ContainsKey(s)) matchBefore[s] = s.matchWidthOrHeight;
                float m = Screen.width > Screen.height ? 1f : matchBefore[s];
                if (!Mathf.Approximately(s.matchWidthOrHeight, m)) s.matchWidthOrHeight = m;
            }
            scalers[s] = (rec.original, want);
        }
    }

    // World-space "SELL HERE" / pad labels were sized for a phone held close; on a laptop browser
    // they read better a third bigger.
    private readonly HashSet<int> grownLabels = new HashSet<int>();
    private void EnlargePadLabels()
    {
        foreach (var c in FindObjectsOfType<Canvas>())
        {
            if (c.renderMode != RenderMode.WorldSpace || c.name != "PadLabel") continue;
            if (!grownLabels.Add(c.GetInstanceID())) continue;
            c.transform.localScale *= 1.3f;
        }
    }

    // ---------------- buttons ----------------

    private void PolishButtons()
    {
        foreach (var b in FindObjectsOfType<Button>())
        {
            if (b.GetComponent<ButtonHover>() != null) continue;
            var canvas = b.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.rootCanvas.renderMode == RenderMode.WorldSpace) continue;
            b.gameObject.AddComponent<ButtonHover>();

            // Contents sink with the chunky pressed sprite (CustomButton does its own icon sink).
            bool chunky = b.transition == Selectable.Transition.SpriteSwap && b.spriteState.pressedSprite != null;
            if (chunky && b.GetComponent<PressFeedback>() == null && b.GetComponent<FGUIStarter.CustomButton>() == null)
                b.gameObject.AddComponent<PressFeedback>();

            // Icon + label as one centred group.
            if (b.GetComponent<ButtonContentLayout>() == null)
            {
                var icon = b.transform.Find("Icon") as RectTransform;
                TMP_Text label = null;
                foreach (Transform ch in b.transform)
                    if (ch.gameObject.activeSelf && ch.TryGetComponent(out TMP_Text t)) { label = t; break; }
                if (icon != null && icon.gameObject.activeSelf && label != null && !string.IsNullOrEmpty(label.text))
                {
                    var rt = (RectTransform)b.transform;
                    ButtonContentLayout.Attach(rt, icon, label, rt.rect.height * 0.16f);
                }
            }
        }
    }

    // ---------------- fullscreen ----------------

    private void EnsureFullscreenButtons()
    {
        if (Application.isMobilePlatform || fullscreenIcon == null) return;
        UiSkin skin = UiSkin.Get();
        if (skin == null) return;

        if (hudFullscreen == null && UiManager.Instance != null)
        {
            var gear = FindDeep(UiManager.Instance.transform, "OptionsButton") as RectTransform;
            if (gear != null)
            {
                // Top-right row, right to left: gear, fullscreen, gift box.
                const float Gap = 12f;
                float left = gear.anchoredPosition.x - gear.rect.width * gear.pivot.x;
                // A copy of the gear button (same green chunky square, size, icon size and press
                // feel), so the two read as a matching pair.
                RectTransform copy = CloneButton(gear, out hudFullscreen);
                copy.anchoredPosition = new Vector2(left - Gap - copy.rect.width * (1f - copy.pivot.x), gear.anchoredPosition.y);
                // The gift box was placed from the left edge of a 1920-wide screen, so it ended up
                // under the new button on wide frames and off screen on small ones (the canvas is
                // narrower there): pin it to the right edge, next in the row.
                var gift = FindDeep(UiManager.Instance.transform, "RewardButton") as RectTransform;
                if (gift != null && gift.parent == gear.parent)
                {
                    float giftRight = left - Gap - copy.rect.width - Gap;
                    gift.anchorMin = gift.anchorMax = gear.anchorMin;
                    gift.anchoredPosition = new Vector2(giftRight - gift.rect.width * (1f - gift.pivot.x), gear.anchoredPosition.y);
                }
            }
        }

        if (menuFullscreen == null)
        {
            var menu = FindObjectOfType<MenuManager>();
            if (menu != null && menu.mainMenuPanel != null)
            {
                // Bottom-right, in the same row and style as the SUPPORT button.
                menuFullscreen = MakeButton(menu.mainMenuPanel.transform, skin, 104f, skin.buttonYellowSquare);
                menuSupport = menu.mainMenuPanel.transform.Find("SupportButton") as RectTransform;
            }
        }
    }

    private RectTransform menuSupport;
    private MenuManager menuManager;

    // Main menu corner row: [fullscreen][SUPPORT] in the top-left corner, over the sky. The title
    // and the button card fill the right side of a landscape frame, so a bottom-right row ran into
    // the card on smaller or less wide browser frames.
    private const float CornerMargin = 30f, RowGap = 16f;
    private void Update()
    {
        if (menuFullscreen == null) return;
        var rt = (RectTransform)menuFullscreen.transform;
        if (menuSupport == null) menuSupport = rt.parent.Find("SupportButton") as RectTransform;
        var menu = menuManager != null ? menuManager : (menuManager = FindObjectOfType<MenuManager>());
        bool optionsOpen = menu != null && menu.optionsPanel != null && menu.optionsPanel.gameObject.activeSelf;
        if (menuFullscreen.gameObject.activeSelf == optionsOpen) menuFullscreen.gameObject.SetActive(!optionsOpen);

        var corner = new Vector2(0f, 1f);
        Vector2 want = new Vector2(CornerMargin, -CornerMargin);
        if (rt.anchorMin != corner || rt.anchoredPosition != want)
            rt.Place(corner, corner, want, new Vector2(104f, 104f));
        if (menuSupport != null)
        {
            Vector2 supportPos = new Vector2(CornerMargin + 104f + RowGap, -CornerMargin);
            if (menuSupport.anchorMin != corner || menuSupport.anchoredPosition != supportPos)
                menuSupport.Place(corner, corner, supportPos, menuSupport.sizeDelta);
        }
    }

    // Copies a scene button (with its holder), clears what it did and gives it the fullscreen icon.
    private RectTransform CloneButton(RectTransform source, out Button button)
    {
        var copy = (RectTransform)Instantiate(source.gameObject, source.parent).transform;
        copy.name = "FullscreenButton";
        copy.SetSiblingIndex(source.GetSiblingIndex());
        button = null;
        foreach (var b in copy.GetComponentsInChildren<Button>(true))
        {
            b.onClick = new Button.ButtonClickedEvent();
            if (button == null) button = b;
        }
        if (button == null) button = copy.gameObject.AddComponent<Button>();
        foreach (var img in copy.GetComponentsInChildren<Image>(true))
            if (img.name == "Icon") img.sprite = fullscreenIcon;
        button.gameObject.AddComponent<FullscreenToggle>();
        return copy;
    }

    private Button MakeButton(Transform parent, UiSkin skin, float size, Sprite sprite)
    {
        Button b = UiKit.Button(parent, "FullscreenButton", sprite, new Vector2(size, size), null, 0f, fullscreenIcon, null);
        b.gameObject.AddComponent<FullscreenToggle>();
        return b;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root) { var r = FindDeep(c, name); if (r != null) return r; }
        return null;
    }
}

/// <summary>
/// Toggles fullscreen. Browsers only allow fullscreen inside a user gesture, and Unity's WebGL
/// player requests it on the next pointer-up, so the switch is made on pointer-down.
/// </summary>
public class FullscreenToggle : MonoBehaviour, IPointerDownHandler
{
    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        Screen.fullScreen = !Screen.fullScreen;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
    }
}

/// <summary>A small grow when the mouse is over a button (and a little squash while it is held).</summary>
public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private const float Over = 1.05f, Down = 0.97f;
    private Selectable selectable;
    private bool over, down;
    private Vector3 rest = Vector3.one;
    private bool hasRest;

    private void Awake() => selectable = GetComponent<Selectable>();

    private void OnDisable()
    {
        over = down = false;
        transform.DOKill(false);
        if (hasRest) transform.localScale = rest;
    }

    public void OnPointerEnter(PointerEventData e) { if (Input.touchCount > 0) return; over = true; Apply(); }
    public void OnPointerExit(PointerEventData e) { over = false; Apply(); }
    public void OnPointerDown(PointerEventData e) { down = true; Apply(); }
    public void OnPointerUp(PointerEventData e) { down = false; Apply(); }

    private void Apply()
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        // Leave buttons alone while their own intro / pulse animation runs.
        var tweens = DOTween.TweensByTarget(transform);
        if (tweens != null)
            foreach (var tw in tweens) if (tw.id == null || !Equals(tw.id, "hover")) return;
        if (!hasRest) { rest = transform.localScale; hasRest = true; if (rest.x < 0.5f) { hasRest = false; return; } }
        float k = down ? Down : over ? Over : 1f;
        transform.DOKill(false);
        transform.DOScale(rest * k, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true).SetId("hover");
    }
}
