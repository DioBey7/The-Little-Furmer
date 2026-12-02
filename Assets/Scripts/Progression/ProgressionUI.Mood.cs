using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Free Farm happiness meter (HUD) and the PERKS tab of the build tray.</summary>
public partial class ProgressionUI
{
    private class PerkCard
    {
        public CustomerMood.Perk perk;
        public Button button;
        public CanvasGroup group;
        public TMP_Text price, note;
    }

    private readonly List<PerkCard> perkCards = new List<PerkCard>();
    private PerkCard armedPerk;
    private float armedUntil;

    private RectTransform moodPanel;
    private Image moodFace;
    private RectTransform moodBar;
    private TMP_Text moodPercent, moodInfo;
    private float moodTimer;

    // ---------------- happiness meter ----------------

    private void BuildMoodHud()
    {
        moodPanel = UiKit.Rect("HappinessPanel", canvasRoot).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -120f), new Vector2(320f, 150f));

        Image body = UiKit.Image(moodPanel, "Body", skin.panelInner != null ? skin.panelInner : skin.panel, Color.white, true);
        body.rectTransform.Stretch(0, 0, 30, 0);
        Image title = UiKit.Image(moodPanel, "Title", skin.titleBar, Color.white, true);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(320f, 46f));
        UiKit.Text(title.transform, "Text", "HAPPINESS", 28f, UiSkin.Cream, true).rectTransform.Stretch(10, 10, 4, 8);

        moodFace = UiKit.Image(body.transform, "Face", skin.iconSmile, Color.white, false);
        moodFace.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -22f), new Vector2(58f, 58f));
        moodBar = MakeBar(body.transform, "Bar", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(80f, -30f), new Vector2(160f, 26f), UiSkin.Leaf);
        moodPercent = UiKit.Text(body.transform, "Percent", "60%", 30f, UiSkin.Brown, false, TextAlignmentOptions.Right);
        moodPercent.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -24f), new Vector2(70f, 40f));
        moodInfo = UiKit.Text(body.transform, "Info", "", 20f, UiSkin.Muted, false, TextAlignmentOptions.TopLeft);
        moodInfo.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -84f), new Vector2(296f, 32f));
        moodPanel.gameObject.SetActive(false);

        if (CustomerMood.Instance != null)
        {
            CustomerMood.Instance.Changed += RefreshMood;
            CustomerMood.Instance.CustomerReacted += happy =>
            {
                if (moodFace == null || !moodPanel.gameObject.activeInHierarchy) return;
                moodFace.transform.DOKill(true);
                moodFace.transform.DOPunchScale(Vector3.one * (happy ? 0.25f : 0.35f), 0.35f, 5, 0.6f);
            };
        }
    }

    private void UpdateMoodHud(bool showHud, bool buildOn)
    {
        if (moodPanel == null) return;
        bool show = FreeFarmManager.IsActive && (showHud || buildOn) && CustomerMood.Instance != null;
        if (moodPanel.gameObject.activeSelf != show) { moodPanel.gameObject.SetActive(show); if (show) RefreshMood(); }
        if (!show) return;
        // Booster timers tick: refresh twice a second.
        moodTimer -= Time.unscaledDeltaTime;
        if (moodTimer <= 0f) { moodTimer = 0.5f; RefreshMood(); }
    }

    private void RefreshMood()
    {
        CustomerMood m = CustomerMood.Instance;
        if (m == null || moodPanel == null) return;
        float h = m.Happiness01;
        SetBar(moodBar, h);
        Color c = h >= 0.66f ? (Color)UiSkin.Leaf : h >= 0.33f ? (Color)UiSkin.Gold : new Color32(232, 96, 72, 255);
        moodBar.GetComponent<Image>().color = c;
        moodFace.sprite = h >= 0.66f ? skin.iconSmile : h >= 0.33f ? skin.iconMeh : skin.iconSad;
        moodPercent.text = Mathf.RoundToInt(m.Happiness) + "%";

        string info = "PAY x" + m.PayMultiplier.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
        float samples = m.BoostLeft("samples"), flyers = m.BoostLeft("flyers");
        if (samples > 0f) info += "  ·  SAMPLES " + Clock(samples);
        if (flyers > 0f) info += "  ·  FLYERS " + Clock(flyers);
        moodInfo.text = info;
    }

    private static string Clock(float s)
    {
        int t = Mathf.CeilToInt(s);
        return (t / 60) + ":" + (t % 60).ToString("00");
    }

    // ---------------- PERKS tab ----------------

    private void CreatePerkCards()
    {
        if (cardContent == null || CustomerMood.Instance == null || perkCards.Count > 0) return;
        foreach (CustomerMood.Perk p in CustomerMood.Instance.Perks)
        {
            var pc = new PerkCard { perk = p };
            Image bg = UiKit.Image(cardContent, "Perk_" + p.id, skin.panelInner, Color.white, true, true);
            bg.rectTransform.sizeDelta = new Vector2(196f, 190f);
            pc.button = bg.gameObject.AddComponent<Button>();
            pc.button.targetGraphic = bg;
            pc.button.navigation = new Navigation { mode = Navigation.Mode.None };
            pc.button.transition = Selectable.Transition.None;
            bg.canvasRenderer.SetColor(Color.white);
            pc.button.onClick.AddListener(() => OnPerk(pc));
            var hover = bg.gameObject.AddComponent<HoverRelay>();
            hover.Enter = () => ShowPerkTip(pc);
            hover.Exit = () => HidePerkTip(pc);
            pc.group = bg.gameObject.AddComponent<CanvasGroup>();

            Image icon = UiKit.Image(bg.transform, "Icon", p.icon != null ? p.icon(skin) : skin.iconStar, Color.white, false);
            icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(84f, 84f));
            TMP_Text name = UiKit.Text(bg.transform, "Name", p.title.ToUpperInvariant(), 22f, UiSkin.Brown, false);
            name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(184f, 30f));
            Image cash = UiKit.Image(bg.transform, "Cash", skin.iconCash, Color.white, false);
            cash.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 10f), new Vector2(34f, 34f));
            pc.price = UiKit.Text(bg.transform, "Price", "", 26f, UiSkin.Brown, false, TextAlignmentOptions.Left);
            pc.price.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-30f, 8f), new Vector2(110f, 36f));
            pc.note = UiKit.Text(bg.transform, "Note", "", 19f, new Color32(201, 69, 55, 255), false);
            pc.note.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(186f, 26f));
            Text0(pc.note);
            bg.gameObject.AddComponent<PressFeedback>();
            bg.gameObject.SetActive(currentTab == BuildCategory.Perks);
            perkCards.Add(pc);
        }
    }

    private static void Text0(TMP_Text t) { t.enableWordWrapping = false; }

    // ---------------- perk info tooltip (mouse hover) ----------------

    private RectTransform perkTip;
    private TMP_Text perkTipTitle, perkTipBody, perkTipState;
    private PerkCard tipFor;

    private void EnsurePerkTip()
    {
        if (perkTip != null) return;
        Image bg = UiKit.Image(canvasRoot, "PerkTooltip", skin.panelInner, Color.white, true);
        perkTip = bg.rectTransform;
        perkTip.pivot = new Vector2(0.5f, 0f);
        perkTip.sizeDelta = new Vector2(420f, 176f);
        Image bar = UiKit.Image(bg.transform, "Title", skin.titleBar, Color.white, true);
        bar.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(420f, 50f));
        perkTipTitle = UiKit.Text(bar.transform, "Text", "", 28f, UiSkin.Gold, true);
        perkTipTitle.rectTransform.Stretch(12, 12, 4, 9);
        perkTipBody = UiKit.Text(bg.transform, "Body", "", 26f, UiSkin.Brown, false, TextAlignmentOptions.Top);
        perkTipBody.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(392f, 70f));
        perkTipState = UiKit.Text(bg.transform, "State", "", 22f, UiSkin.Muted, false);
        perkTipState.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(392f, 32f));
        var cg = bg.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false; cg.interactable = false;
        perkTip.gameObject.SetActive(false);
    }

    private void ShowPerkTip(PerkCard pc)
    {
        CustomerMood m = CustomerMood.Instance;
        if (m == null || pc == null || !pc.button.gameObject.activeInHierarchy) return;
        EnsurePerkTip();
        tipFor = pc;
        CustomerMood.Perk p = pc.perk;
        perkTipTitle.text = p.title.ToUpperInvariant();
        perkTipBody.text = p.description;
        float left = p.booster ? m.BoostLeft(p.id) : 0f;
        perkTipState.text = !p.booster ? (m.Has(p.id) ? "Owned · works forever" : "Perk · works forever")
                          : left > 0f ? "Active · " + Clock(left) + " left"
                          : p.duration > 0f ? "Booster · lasts " + Mathf.RoundToInt(p.duration / 60f) + " min" : "Booster · works at once";

        // Sit just above the hovered card, kept on screen.
        RectTransform card = (RectTransform)pc.button.transform;
        Vector3[] corners = new Vector3[4];
        card.GetWorldCorners(corners);
        Vector3 topMid = (corners[1] + corners[2]) * 0.5f;
        perkTip.SetAsLastSibling();
        perkTip.position = topMid;
        perkTip.anchoredPosition += new Vector2(0f, 14f);
        float half = perkTip.sizeDelta.x * 0.5f, w = canvasRoot.rect.width;
        Vector2 a = perkTip.anchoredPosition;
        perkTip.anchorMin = perkTip.anchorMax = new Vector2(0.5f, 0.5f);
        perkTip.position = topMid;
        a = perkTip.anchoredPosition + new Vector2(0f, 14f);
        a.x = Mathf.Clamp(a.x, -w * 0.5f + half + 16f, w * 0.5f - half - 16f);
        perkTip.anchoredPosition = a;

        perkTip.gameObject.SetActive(true);
        perkTip.DOKill();
        perkTip.localScale = Vector3.one * 0.85f;
        perkTip.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetUpdate(true);
        UiSkin.Play(skin.sfxTick, 0.5f);
    }

    private void HidePerkTip(PerkCard pc)
    {
        if (perkTip == null || (pc != null && tipFor != pc)) return;
        tipFor = null;
        perkTip.DOKill();
        perkTip.gameObject.SetActive(false);
    }

    private void RefreshPerkCards()
    {
        if (perkCards.Count == 0) CreatePerkCards();
        CustomerMood m = CustomerMood.Instance;
        if (m == null) return;
        if (armedPerk != null && Time.unscaledTime > armedUntil) armedPerk = null;
        int cash = FreeFarmManager.Instance != null ? FreeFarmManager.Instance.Cash : 0;
        foreach (PerkCard pc in perkCards)
        {
            if (!pc.button.gameObject.activeSelf) continue;
            CustomerMood.Perk p = pc.perk;
            int price = m.PriceOf(p);
            bool owned = !p.booster && m.Has(p.id);
            float left = p.booster ? m.BoostLeft(p.id) : 0f;
            pc.price.text = owned ? "OWNED" : "$" + UiManager.FormatMoney(price);
            bool can = m.CanBuy(p);
            pc.group.alpha = owned || left > 0f ? 0.8f : (cash >= price ? 1f : 0.55f);
            pc.price.color = owned || cash >= price ? (Color)UiSkin.Brown : new Color32(201, 69, 55, 255);
            pc.note.color = armedPerk == pc ? (Color)UiSkin.Leaf : new Color32(201, 69, 55, 255);
            pc.note.text = armedPerk == pc ? "TAP AGAIN TO BUY"
                         : left > 0f ? "ACTIVE " + Clock(left)
                         : owned ? "" : (!can && cash < price ? "NEED CASH" : (p.booster ? "BOOSTER" : "PERK"));
        }
    }

    private void OnPerk(PerkCard pc)
    {
        CustomerMood m = CustomerMood.Instance;
        if (m == null) return;
        CustomerMood.Perk p = pc.perk;
        if (!m.CanBuy(p))
        {
            pc.button.transform.DOKill(true);
            pc.button.transform.DOPunchPosition(new Vector3(10f, 0f, 0f), 0.3f, 10, 1f).SetUpdate(true);
            UiSkin.Play(skin.sfxInvalid);
            ShowToast(p.title.ToUpperInvariant(), p.description, p.icon != null ? p.icon(skin) : skin.iconStar);
            return;
        }
        // Perks are not cheap: first tap explains, second tap buys.
        if (armedPerk != pc)
        {
            armedPerk = pc;
            armedUntil = Time.unscaledTime + 3f;
            UiSkin.Play(skin.sfxTab);
            ShowToast(p.title.ToUpperInvariant() + " · TAP AGAIN TO BUY", p.description, p.icon != null ? p.icon(skin) : skin.iconStar);
            RefreshPerkCards();
            return;
        }
        armedPerk = null;
        if (m.Buy(p))
        {
            UiSkin.Play(skin.sfxClaim);
            pc.button.transform.DOKill(true);
            pc.button.transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6, 0.6f).SetUpdate(true);
            ShowToast(p.title.ToUpperInvariant() + "!", p.description, p.icon != null ? p.icon(skin) : skin.iconStar);
        }
        RefreshPerkCards();
    }
}
