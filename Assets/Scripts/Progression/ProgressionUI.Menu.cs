using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu: SAVES (see your farm and continue it) and NEW GAME (start over, after a warning).
/// Added at runtime next to the scene's PLAY / OPTIONS buttons, in the same style.
/// </summary>
public partial class ProgressionUI
{
    public const string HasSaveKey = "LF_HasSave";

    private RectTransform menuRoot;
    private GameObject savesPanel, confirmPanel;
    private TMP_Text slotTitle, slotBody;

    private void BuildMainMenuExtras()
    {
        if (menu == null || menu.menuButtons == null || menu.menuButtons.Length < 2 || menu.mainMenuPanel == null) return;
        RectTransform start = menu.menuButtons[0], options = menu.menuButtons[1];
        if (start == null || options == null) return;
        menuRoot = (RectTransform)menu.mainMenuPanel.transform.parent;

        Button startBtn = start.GetComponent<Button>();
        if (!HasSave())
        {
            // First launch: PLAY stays PLAY; remember that a game now exists.
            if (startBtn != null) startBtn.onClick.AddListener(MarkSaved);
            return;
        }

        // A save exists: PLAY becomes SAVES, and NEW GAME sits between it and OPTIONS.
        if (startBtn != null)
        {
            startBtn.onClick = new Button.ButtonClickedEvent();
            startBtn.onClick.AddListener(OpenSaves);
        }
        SetMenuLabel(start, "SAVES", skin.iconHome);

        GameObject ng = Instantiate(options.gameObject, start.parent);
        ng.name = "NewGame";
        ng.transform.SetSiblingIndex(options.GetSiblingIndex());
        Button ngBtn = ng.GetComponent<Button>();
        if (ngBtn != null)
        {
            ngBtn.onClick = new Button.ButtonClickedEvent();
            ngBtn.onClick.AddListener(OpenConfirmNewGame);
            Image img = ng.GetComponent<Image>();
            if (img != null) img.sprite = skin.buttonBlue;
            ngBtn.transition = Selectable.Transition.SpriteSwap;
            ngBtn.spriteState = new SpriteState { pressedSprite = skin.buttonBluePressed, highlightedSprite = skin.buttonBlue, selectedSprite = skin.buttonBlue, disabledSprite = skin.buttonBlue };
        }
        SetMenuLabel((RectTransform)ng.transform, "NEW GAME", skin.iconSprout);

        BuildSavesPanel();
        BuildConfirmPanel();
        StartCoroutine(LayoutMenuColumn(start, (RectTransform)ng.transform, options));
    }

    private static void SetMenuLabel(RectTransform button, string label, Sprite icon)
    {
        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = label;
        Transform ic = button.Find("Icon");
        if (ic != null && icon != null && ic.TryGetComponent(out Image img)) img.sprite = icon;
    }

    // Three buttons instead of two: make them a little shorter and move the column up so all fit
    // under the title (MenuManager positions the column in its own Start, so wait a frame).
    private IEnumerator LayoutMenuColumn(RectTransform a, RectTransform b, RectTransform c)
    {
        b.localScale = Vector3.zero;
        yield return null;
        RectTransform column = (RectTransform)a.parent;
        var vlg = column.GetComponent<VerticalLayoutGroup>();
        if (vlg != null) vlg.spacing = 16f;
        foreach (RectTransform r in new[] { a, b, c }) r.sizeDelta = new Vector2(r.sizeDelta.x, 112f);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.36f);
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);

        Transform card = column.Find("MenuCard");
        if (card is RectTransform cr)
        {
            float top = a.anchoredPosition.y + 56f, bottom = c.anchoredPosition.y - 56f;
            cr.anchoredPosition = new Vector2(cr.anchoredPosition.x, (top + bottom) * 0.5f);
            cr.sizeDelta = new Vector2(cr.sizeDelta.x, top - bottom + 56f);
        }
        b.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.5f).SetUpdate(true);
    }

    public static bool HasSave()
    {
        if (PlayerPrefs.GetInt(HasSaveKey, 0) == 1) return true;
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            GameData d = gm.Data;
            if (d.currentLevelIndex > 0 || d.currentCash > 0 || d.unlockedAreas.Count > 0) return true;
            foreach (int p in d.currentObjectiveProgress) if (p > 0) return true;
        }
        if (FreeFarmManager.Instance != null && FreeFarmManager.Instance.HasVisited) return true;
        return ChallengeManager.Instance != null && ChallengeManager.Instance.GetStat(ChallengeManager.Stat.Harvested) > 0;
    }

    private static void MarkSaved()
    {
        PlayerPrefs.SetInt(HasSaveKey, 1);
        PlayerPrefs.Save();
    }

    // ---------------- SAVES ----------------

    private GameObject ModalCard(string name, string title, Vector2 size, out RectTransform panel)
    {
        Image backdrop = UiKit.Image(menuRoot, name, null, new Color(0.08f, 0.05f, 0.02f, 0.72f), false, true);
        backdrop.rectTransform.Stretch();
        Image p = UiKit.Image(backdrop.transform, "Panel", skin.panel, Color.white, true, true);
        panel = p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        Image bar = UiKit.Image(p.transform, "TitleBar", skin.titleBar, Color.white, true);
        bar.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(460f, 104f));
        UiKit.Text(bar.transform, "Text", title, 56f, UiSkin.Cream, true).rectTransform.Stretch(18, 18, 8, 14);
        backdrop.gameObject.AddComponent<CanvasGroup>();
        backdrop.gameObject.SetActive(false);
        return backdrop.gameObject;
    }

    private void BuildSavesPanel()
    {
        savesPanel = ModalCard("SavesPanel", "YOUR FARM", new Vector2(820f, 600f), out RectTransform panel);
        Button close = UiKit.Button(panel, "Close", skin.buttonRedSquare, new Vector2(84f, 84f), null, 0, skin.iconCross, () => CloseModal(savesPanel));
        ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(84f, 84f));

        Image slot = UiKit.Image(panel, "Slot", skin.panelInner, Color.white, true);
        slot.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(700f, 320f));
        Image icon = UiKit.Image(slot.transform, "Icon", skin.iconLand, Color.white, false);
        icon.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(110f, 110f));
        slotTitle = UiKit.Text(slot.transform, "Title", "MY FARM", 50f, UiSkin.Brown, false, TextAlignmentOptions.Left);
        slotTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(152f, -26f), new Vector2(520f, 52f));
        slotBody = UiKit.Text(slot.transform, "Body", "", 36f, UiSkin.Muted, false, TextAlignmentOptions.TopLeft);
        slotBody.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(152f, -86f), new Vector2(520f, 220f));
        slotBody.enableAutoSizing = false;

        Button cont = UiKit.Button(panel, "Continue", skin.buttonGreen, new Vector2(400f, 116f), "CONTINUE", 48f, skin.iconPlay, ContinueSave);
        ((RectTransform)cont.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(400f, 116f));
    }

    private void OpenSaves()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
        RefreshSlot();
        OpenModal(savesPanel);
    }

    private void RefreshSlot()
    {
        if (slotTitle == null) return;
        string name = FreeFarmManager.FarmName;
        slotTitle.text = string.IsNullOrEmpty(name) ? "MY FARM" : name.ToUpperInvariant();
        GameData d = GameManager.Instance != null ? GameManager.Instance.Data : new GameData();
        ChallengeManager cm = ChallengeManager.Instance;
        bool inFarm = FreeFarmManager.IsActive;
        int lvl = d.currentLevelIndex + 1;
        string story = d.currentLevelIndex >= 3 ? "Story: all 3 levels done" : "Story: Level " + lvl;
        string goals = cm != null ? "Goals: " + cm.CompletedCount + " / " + cm.TotalCount : "";
        string farm = FreeFarmManager.IsUnlocked
            ? "Level 4: open" + (FreeFarmManager.Instance != null && FreeFarmManager.Instance.HasVisited ? ", " + FreeFarmManager.Instance.OwnedParcelCount + " plots bought" : "")
            : "Level 4: locked";
        string cash = "Cash: $" + UiManager.FormatMoney(d.currentCash) + (inFarm ? " (Free Farm)" : "");
        string where = "You left off in " + (inFarm ? "the Free Farm" : "Level " + lvl);
        slotBody.text = story + "\n" + goals + "\n" + farm + "\n" + cash + "\n<color=#5A3820>" + where + "</color>";
    }

    private void ContinueSave()
    {
        CloseModal(savesPanel, true);
        MarkSaved();
        if (menu != null) menu.PlayGame();
    }

    // ---------------- NEW GAME ----------------

    private void BuildConfirmPanel()
    {
        confirmPanel = ModalCard("NewGamePanel", "NEW GAME?", new Vector2(820f, 520f), out RectTransform panel);
        TMP_Text body = UiKit.Text(panel, "Body", "Start over from Level 1?\nYour farm, cash, goals and Free Farm will be erased. This cannot be undone.", 34f, UiSkin.Brown, false);
        body.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(700f, 220f));
        Button yes = UiKit.Button(panel, "Yes", skin.buttonRed, new Vector2(320f, 112f), "START OVER", 40f, null, ConfirmNewGame);
        ((RectTransform)yes.transform).Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 40f), new Vector2(320f, 112f));
        Button no = UiKit.Button(panel, "No", skin.buttonGreen, new Vector2(320f, 112f), "KEEP MY FARM", 36f, null, () => CloseModal(confirmPanel));
        ((RectTransform)no.transform).Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(14f, 40f), new Vector2(320f, 112f));
    }

    private void OpenConfirmNewGame()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
        OpenModal(confirmPanel);
    }

    private void ConfirmNewGame()
    {
        CloseModal(confirmPanel, true);
        StartNewGame();
        if (menu != null) menu.PlayGame();
    }

    /// <summary>Wipes every save (story, challenges, Free Farm, happiness, tutorials) and reloads Level 1.</summary>
    public static void StartNewGame()
    {
        if (FreeFarmManager.Instance != null) FreeFarmManager.Instance.ResetAll();
        if (CustomerMood.Instance != null) CustomerMood.Instance.ResetAll();
        if (ChallengeManager.Instance != null) ChallengeManager.Instance.ResetAll();
        for (int i = 0; i < 10; i++) PlayerPrefs.DeleteKey("TutorialCompleted_Lvl" + i);
        PlayerPrefs.DeleteKey("LF_FarmIntroSeen");
        MarkSaved();
        if (GameManager.Instance != null) GameManager.Instance.ResetData();
        if (LevelManager.Instance != null && GameManager.Instance != null)
        {
            LevelManager.Instance.ResetCashOnNextLoad();
            LevelManager.Instance.LoadLevel(0, GameManager.Instance.Data.currentObjectiveProgress);
        }
        GameEvents.RaiseNewGameStarted();
    }

    // ---------------- modal helpers ----------------

    private void OpenModal(GameObject m)
    {
        if (m == null) return;
        m.SetActive(true);
        m.transform.SetAsLastSibling();
        var cg = m.GetComponent<CanvasGroup>();
        cg.DOKill(); cg.alpha = 0f; cg.DOFade(1f, 0.2f).SetUpdate(true);
        Transform p = m.transform.Find("Panel");
        if (p != null) { p.DOKill(); p.localScale = Vector3.one * 0.85f; p.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true); }
        UiSkin.Play(skin.sfxOpen);
    }

    private void CloseModal(GameObject m, bool instant = false)
    {
        if (m == null || !m.activeSelf) return;
        var cg = m.GetComponent<CanvasGroup>();
        cg.DOKill();
        if (instant) { m.SetActive(false); return; }
        UiSkin.Play(skin.sfxClose);
        cg.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() => m.SetActive(false));
    }
}
