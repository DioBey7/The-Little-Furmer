using System.Collections.Generic;
using CitrioN.Common;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UiManager : MonoBehaviour
{
    public static UiManager Instance { get; private set; }

    [System.Serializable]
    public struct ItemUI
    {
        public ItemType itemType;
        public TMP_Text countText;
        public GameObject uiContainerObject;
    }

    [SerializeField] private TMP_Text cashText;
    [SerializeField] private GameObject notificationPrefab;
    [SerializeField] private Transform notificationParent;
    [SerializeField] private List<ItemUI> itemUIList = new List<ItemUI>();

    [SerializeField] private Transform objectivePanelParent;
    [SerializeField] private GameObject objectiveUIPrefab;
    [SerializeField] private Image levelProgressBar;
    [SerializeField] private GameObject levelCompletePopup;
    [Tooltip("Full-screen dim drawn behind the level complete popup.")]
    [SerializeField] private CanvasGroup levelCompleteBackdrop;
    [SerializeField] private TMP_Text levelText;

    [SerializeField] private RectTransform objectiveContentContainer;
    [SerializeField] private TMP_Text toggleButtonIndicatorText;
    [SerializeField] private CanvasGroup objectiveCanvasGroup;

    private int currentCash = 0;
    public int CurrentCash => currentCash;

    private Dictionary<ItemType, int> itemCounts = new Dictionary<ItemType, int>();
    private List<GameObject> notificationPool = new List<GameObject>();
    private Dictionary<Level.LevelObjective, TMP_Text> objectiveTexts = new Dictionary<Level.LevelObjective, TMP_Text>();

    private bool isObjectivePanelOpen = true;
    private bool isTransitioning = false;
    private float notificationVerticalOffset = 60f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        UpdateAllUI();
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            currentCash = GameManager.Instance.Data.currentCash;
        }
        RefreshItemUIVisibility();
        UpdateAllUI();
    }

    private void OnEnable()
    {
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.OnLevelStarted += InitializeProgressBar;
            LevelManager.Instance.OnLevelStarted += SetupObjectiveUI;
            LevelManager.Instance.OnLevelStarted += RefreshItemUIVisibility;
        }

        if (ObjectiveManager.Instance != null)
        {
            ObjectiveManager.Instance.OnObjectiveUpdated += UpdateProgressBar;
            ObjectiveManager.Instance.OnObjectiveUpdated += UpdateObjectiveUI;
        }
    }

    private void OnDisable()
    {
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.OnLevelStarted -= InitializeProgressBar;
            LevelManager.Instance.OnLevelStarted -= SetupObjectiveUI;
            LevelManager.Instance.OnLevelStarted -= RefreshItemUIVisibility;
        }

        if (ObjectiveManager.Instance != null)
        {
            ObjectiveManager.Instance.OnObjectiveUpdated -= UpdateProgressBar;
            ObjectiveManager.Instance.OnObjectiveUpdated -= UpdateObjectiveUI;
        }
    }

    public static string FormatMoney(int value)
    {
        if (value >= 1000000000) return (value / 1000000000f).ToString("0.#") + "B";
        if (value >= 1000000) return (value / 1000000f).ToString("0.#") + "M";
        if (value >= 1000) return (value / 1000f).ToString("0.#") + "K";
        return value.ToString();
    }

    private void RefreshItemUIVisibility()
    {
        int currentLevelIndex = 0;
        if (LevelManager.Instance != null)
        {
            currentLevelIndex = LevelManager.Instance.CurrentLevelIndex;
        }

        for (int i = 0; i < itemUIList.Count; i++)
        {
            ItemUI ui = itemUIList[i];
            if (ui.uiContainerObject != null)
            {
                bool shouldShow = true;

                if (currentLevelIndex == 0 && (ui.itemType == ItemType.Onion || ui.itemType == ItemType.Garlic))
                {
                    shouldShow = false;
                }

                ui.uiContainerObject.SetActive(shouldShow);
            }
        }
    }

    private void InitializeProgressBar()
    {
        isTransitioning = false;
        if (levelProgressBar != null)
        {
            levelProgressBar.DOKill();
            levelProgressBar.fillAmount = 0f;
        }
    }

    private void UpdateProgressBar()
    {
        if (ObjectiveManager.Instance == null || ObjectiveManager.Instance.currentObjectives == null) return;

        int totalObjectives = ObjectiveManager.Instance.currentObjectives.Count;
        int completedObjectives = 0;

        for (int i = 0; i < totalObjectives; i++)
        {
            if (ObjectiveManager.Instance.currentObjectives[i].IsCompleted) completedObjectives++;
        }

        if (totalObjectives > 0 && levelProgressBar != null)
        {
            float targetFill = (float)completedObjectives / totalObjectives;
            levelProgressBar.DOKill();
            levelProgressBar.DOFillAmount(targetFill, 0.5f).SetEase(Ease.OutQuad).SetUpdate(true);
        }
    }

    public void ForceCompleteProgressBar()
    {
        if (levelProgressBar != null)
        {
            levelProgressBar.DOKill();
            levelProgressBar.DOFillAmount(1f, 0.3f).SetEase(Ease.OutQuad).SetUpdate(true);
        }
    }

    private void UpdateAllUI()
    {
        if (cashText != null) cashText.text = "$" + FormatMoney(currentCash);
        for (int i = 0; i < itemUIList.Count; i++)
        {
            ItemUI ui = itemUIList[i];
            if (ui.uiContainerObject != null && !ui.uiContainerObject.activeSelf) continue;

            int count = GetItemCount(ui.itemType);
            if (ui.countText != null) ui.countText.text = FormatMoney(count);
        }
    }

    public void UpdateCashUI()
    {
        if (cashText != null)
        {
            cashText.text = "$" + FormatMoney(currentCash);
            cashText.transform.DOKill(true);
            cashText.transform.localScale = Vector3.one;
            cashText.transform.DOPunchScale(new Vector3(0.3f, 0.3f, 0f), 0.3f, 5, 1f);
        }
    }

    public void UpdateItemUI(ItemType changedItemType)
    {
        for (int i = 0; i < itemUIList.Count; i++)
        {
            ItemUI ui = itemUIList[i];
            if (ui.itemType == changedItemType && ui.countText != null)
            {
                int count = GetItemCount(changedItemType);
                ui.countText.text = FormatMoney(count);
                ui.countText.transform.DOKill(true);
                ui.countText.transform.localScale = Vector3.one;
                ui.countText.transform.DOPunchScale(new Vector3(0f, 0.2f, 0f), 0.3f, 5, 1f);
            }
        }
    }

    public int GetItemCount(ItemType itemType)
    {
        if (itemCounts.TryGetValue(itemType, out int count)) return count;
        return 0;
    }

    public void IncrementItem(ItemType itemType)
    {
        if (isTransitioning) return;
        if (!itemCounts.ContainsKey(itemType)) itemCounts[itemType] = 0;
        itemCounts[itemType]++;

        for (int i = 0; i < itemUIList.Count; i++)
        {
            ItemUI ui = itemUIList[i];
            if (ui.itemType == itemType && ui.uiContainerObject != null && !ui.uiContainerObject.activeSelf)
            {
                ui.uiContainerObject.SetActive(true);
            }
        }

        UpdateItemUI(itemType);
    }

    public void AddCash(int amount)
    {
        if (isTransitioning) return;
        currentCash += amount;
        if (amount > 0) earnedThisLevel += amount;

        if (GameManager.Instance != null) GameManager.Instance.Data.currentCash = currentCash;

        UpdateCashUI();

        if (amount > 0 && ObjectiveManager.Instance != null)
        {
            ObjectiveManager.Instance.ProgressObjective(Level.ObjectiveType.EarnMoney, amount);
        }
    }

    /// <summary>Sets the wallet directly (level loads), without counting it as earnings.</summary>
    public void SetCash(int amount)
    {
        currentCash = Mathf.Max(0, amount);
        if (GameManager.Instance != null) GameManager.Instance.Data.currentCash = currentCash;
        if (cashText != null) cashText.text = "$" + FormatMoney(currentCash);
    }

    private bool freeFarmMode;

    /// <summary>Level 4 (Free Farm) has no objectives: hide that panel and name the level.</summary>
    public void SetFreeFarmMode(bool on)
    {
        freeFarmMode = on;
        if (objectivePanelParent != null)
        {
            Transform panel = objectivePanelParent.parent != null ? objectivePanelParent.parent : objectivePanelParent;
            panel.gameObject.SetActive(!on);
        }
        if (on && levelText != null) levelText.text = FreeFarmManager.DisplayName;
        if (levelProgressBar != null && levelProgressBar.transform.parent != null)
        {
            levelProgressBar.transform.parent.gameObject.SetActive(!on);
        }
    }

    public void SpendCash(int amount)
    {
        currentCash -= amount;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.Data.currentCash = currentCash;
            GameManager.Instance.SaveData();
        }
        UpdateCashUI();
    }

    private GameObject GetNotificationFromPool()
    {
        for (int i = 0; i < notificationPool.Count; i++)
        {
            GameObject notif = notificationPool[i];
            if (notif != null && !notif.activeSelf)
            {
                notif.SetActive(true);
                return notif;
            }
        }

        if (notificationPrefab == null || notificationParent == null) return null;
        GameObject newNotif = Instantiate(notificationPrefab, notificationParent);
        newNotif.SetActive(true);
        notificationPool.Add(newNotif);
        return newNotif;
    }

    public void AddNotification(string message, Color color)
    {
        GameObject notifObj = GetNotificationFromPool();
        if (notifObj == null) return;

        notifObj.SetActive(true);
        notifObj.transform.SetAsLastSibling();

        if (notifObj.TryGetComponent(out TMP_Text notifText))
        {
            notifText.text = message;
            notifText.color = new Color(color.r, color.g, color.b, 1f);
        }

        if (notifObj.TryGetComponent(out RectTransform rect))
        {
            int activeNotifCount = 0;
            foreach (GameObject notif in notificationPool)
            {
                if (notif.activeSelf && notif != notifObj)
                {
                    activeNotifCount++;
                }
            }

            float startY = activeNotifCount * notificationVerticalOffset;
            rect.anchoredPosition = new Vector2(0f, startY);
            rect.anchoredPosition += new Vector2(Random.Range(-20f, 20f), 0f);

            notifObj.transform.DOKill();
            notifObj.transform.localScale = Vector3.zero;

            Sequence seq = DOTween.Sequence();
            seq.Append(notifObj.transform.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutBack));
            seq.Join(rect.DOAnchorPosY(rect.anchoredPosition.y + 120f, 0.7f).SetEase(Ease.OutCubic));

            if (notifText != null) seq.Insert(0.6f, notifText.DOFade(0f, 0.6f));

            seq.OnComplete(() =>
            {
                if (notifObj != null) notifObj.SetActive(false);
            });
        }
    }

    public void UpdateFactoryWorldUI(TMP_Text uiText, bool isProcessing, List<FactoryArea.RequiredIngredient> requiredIngredients, Dictionary<ItemType, int> currentDeposited)
    {
        if (uiText == null) return;

        // Recipe list: gold heading, white lines, finished lines in leaf green (outlined text reads on grass).
        var sb = new System.Text.StringBuilder();
        sb.Append(isProcessing ? "<color=#B6F25A>MAKING...</color>" : "<color=#FFC93C>RECIPE</color>");
        for (int i = 0; i < requiredIngredients.Count; i++)
        {
            var req = requiredIngredients[i];
            int current = currentDeposited.ContainsKey(req.itemType) ? currentDeposited[req.itemType] : 0;
            bool done = current >= req.requiredAmount;
            string col = done ? "#B6F25A" : "#FFFFFF";
            sb.Append($"\n<color={col}>{req.itemType.ToString().ToUpperInvariant()}  {FormatMoney(current)}/{FormatMoney(req.requiredAmount)}</color>");
        }
        uiText.text = sb.ToString();
    }

    private string GetFormattedObjectiveText(Level.LevelObjective objective)
    {
        string actionName = "";
        switch (objective.type)
        {
            case Level.ObjectiveType.HarvestItem: actionName = "Harvest"; break;
            case Level.ObjectiveType.ProduceItem: actionName = "Produce"; break;
            case Level.ObjectiveType.SellItem: actionName = "Sell"; break;
            case Level.ObjectiveType.ServeCustomer: actionName = "Serve Customer"; break;
            case Level.ObjectiveType.EarnMoney: actionName = "Earn Money"; break;
        }

        bool needsItem = objective.type == Level.ObjectiveType.HarvestItem ||
                         objective.type == Level.ObjectiveType.ProduceItem ||
                         objective.type == Level.ObjectiveType.SellItem;

        string currentAmountText = FormatMoney(objective.currentAmount);
        string targetAmountText = FormatMoney(objective.targetAmount);

        string title = needsItem ? $"{actionName} {objective.itemType}" : actionName;
        return $"{title}\n<size=85%><color=#7A5A3A>{currentAmountText} / {targetAmountText}</color></size>";
    }

    // Optional green progress bar inside an objective row (an Image named "ObjectiveFill").
    private static void SetObjectiveFill(TMP_Text textComp, Level.LevelObjective objective, bool animate)
    {
        if (textComp == null) return;
        Transform row = textComp.transform.parent;
        if (row == null) return;
        Transform fillT = row.Find("ObjectiveFill");
        if (fillT == null || !fillT.TryGetComponent(out Image fill)) return;
        float target = objective.targetAmount > 0 ? Mathf.Clamp01((float)objective.currentAmount / objective.targetAmount) : 0f;
        fill.DOKill();
        if (animate) fill.DOFillAmount(target, 0.35f).SetEase(Ease.OutQuad).SetUpdate(true);
        else fill.fillAmount = target;
    }

    private void SetupObjectiveUI()
    {
        isTransitioning = false;
        earnedThisLevel = 0;
        if (objectivePanelParent == null) return;

        foreach (Transform child in objectivePanelParent)
        {
            child.DOKill(true);
            Destroy(child.gameObject);
        }

        objectiveTexts.Clear();

        if (LevelManager.Instance == null || LevelManager.Instance.currentLevelInstance == null) return;
        if (levelText != null) levelText.text = LevelManager.Instance.IsFreeFarm ? FreeFarmManager.DisplayName : "LEVEL " + (LevelManager.Instance.CurrentLevelIndex + 1).ToString();

        Level currentLevel = LevelManager.Instance.currentLevelInstance;

        for (int i = 0; i < currentLevel.objectives.Count; i++)
        {
            var objective = currentLevel.objectives[i];
            if (objectiveUIPrefab == null) continue;
            GameObject objUI = Instantiate(objectiveUIPrefab, objectivePanelParent);
            TMP_Text textComp = objUI.GetComponentInChildren<TMP_Text>();

            if (textComp != null)
            {
                textComp.text = GetFormattedObjectiveText(objective);
                SetObjectiveFill(textComp, objective, false);
                if (!objectiveTexts.ContainsKey(objective)) objectiveTexts.Add(objective, textComp);
            }
        }

        if (levelProgressBar != null) levelProgressBar.fillAmount = 0f;
        HideLevelCompletePopup();

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(objectivePanelParent.GetComponent<RectTransform>());
    }

    private void UpdateObjectiveUI()
    {
        if (ObjectiveManager.Instance == null || ObjectiveManager.Instance.currentObjectives == null) return;
        List<Level.LevelObjective> currentObjectives = ObjectiveManager.Instance.currentObjectives;

        List<Level.LevelObjective> completedToRemove = new List<Level.LevelObjective>();

        for (int i = 0; i < currentObjectives.Count; i++)
        {
            var objective = currentObjectives[i];
            if (objectiveTexts.TryGetValue(objective, out TMP_Text textComp) && textComp != null)
            {
                string newText = GetFormattedObjectiveText(objective);
                bool textChanged = textComp.text != newText;

                if (textChanged)
                {
                    textComp.text = newText;
                    SetObjectiveFill(textComp, objective, true);
                }

                if (objective.IsCompleted)
                {
                    Transform rootUI = textComp.transform;
                    while (rootUI.parent != null && rootUI.parent != objectivePanelParent)
                    {
                        rootUI = rootUI.parent;
                    }

                    rootUI.DOKill();
                    textComp.transform.DOKill();

                    rootUI.localScale = Vector3.one;

                    Sequence seq = DOTween.Sequence();
                    seq.SetUpdate(true);

                    // Finished: the card turns green before it slides away (the objectives card shows it).
                    if (rootUI.GetComponent<ObjectiveFinished>() == null) rootUI.gameObject.AddComponent<ObjectiveFinished>();
                    rootUI.gameObject.SetActive(true);
                    textComp.color = new Color32(46, 110, 18, 255);
                    textComp.text = "DONE!  " + System.Text.RegularExpressions.Regex.Replace(GetFormattedObjectiveText(objective), "<[^>]+>", "").Split('\n')[0];
                    Transform bgT = rootUI.Find("ProgresBarBG"); Image rowBg = bgT != null ? bgT.GetComponent<Image>() : rootUI.GetComponentInChildren<Image>(true);
                    if (rowBg != null) rowBg.DOColor(new Color32(198, 238, 150, 255), 0.2f).SetUpdate(true);
                    seq.PrependInterval(0.6f); // hold the green card long enough to be read

                    if (SoundManager.Instance != null && SoundManager.Instance.objectiveCompleteClip != null)
                    {
                        SoundManager.Instance.PlaySFX(SoundManager.Instance.objectiveCompleteClip, 1f);
                    }

                    seq.Append(rootUI.DOPunchScale(new Vector3(0.1f, 0.1f, 0f), 0.25f, 2, 0.5f));
                    seq.AppendInterval(0.2f);
                    seq.Append(rootUI.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InBack));
                    seq.OnComplete(() =>
                    {
                        if (rootUI != null) Destroy(rootUI.gameObject);
                    });

                    completedToRemove.Add(objective);
                }
                else if (textChanged)
                {
                    textComp.transform.DOKill();
                    textComp.transform.localScale = Vector3.one;
                    textComp.transform.DOPunchScale(new Vector3(0.15f, 0.15f, 0f), 0.15f, 2, 0.5f).SetUpdate(true);
                }
            }
        }

        for (int i = 0; i < completedToRemove.Count; i++)
        {
            objectiveTexts.Remove(completedToRemove[i]);
        }
    }

    // ---------------- level complete ----------------
    private int earnedThisLevel;
    private RectTransform completeStars, completeEarned, confettiLayer;
    private TMP_Text completeEarnedText;
    private readonly List<CanvasGroup> hiddenHud = new List<CanvasGroup>();

    private static readonly string[] NextTeasers =
    {
        "New crops to grow!",
        "Hire helpers to farm for you!",
        "Shops, upgrades and bigger profits!",
    };

    public void ShowLevelCompletePopup()
    {
        isTransitioning = true;

        // The tutorial banner sits on the same canvas; keep it from drawing over the popup.
        if (TutorialManager.Instance != null) TutorialManager.Instance.HideForLevelComplete();
        HideHudForPopup(true);

        // Confetti in the world, in front of the camera, behind the popup.
        Camera cam = Camera.main;
        if (FxManager.Instance != null && cam != null)
        {
            FxManager.Instance.PlayFx("LevelComplete", cam.transform.position + cam.transform.forward * 12f + Vector3.up * 2f);
        }

        if (levelCompleteBackdrop != null)
        {
            levelCompleteBackdrop.DOKill();
            levelCompleteBackdrop.gameObject.SetActive(true);
            levelCompleteBackdrop.transform.SetAsLastSibling();
            levelCompleteBackdrop.alpha = 0f;
            levelCompleteBackdrop.DOFade(1f, 0.35f).SetUpdate(true);
        }

        if (levelCompletePopup != null)
        {
            Transform popup = levelCompletePopup.transform;
            EnsureCompleteExtras();

            // Tease what comes next so the player wants to press Continue.
            Transform sub = popup.Find("SubText");
            if (sub != null && sub.TryGetComponent(out TMP_Text subText) && LevelManager.Instance != null)
            {
                int next = LevelManager.Instance.CurrentLevelIndex + 2;
                subText.text = $"<color=#5A3820>NEXT: LEVEL {next}</color>\n<size=82%>{NextTeasers[(next - 2) % NextTeasers.Length]}</size>";
            }
            if (completeEarnedText != null) completeEarnedText.text = "$" + FormatMoney(LevelEarnings());

            popup.DOKill(true);
            popup.SetAsLastSibling();
            popup.localScale = Vector3.zero;
            levelCompletePopup.SetActive(true);

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetTarget(popup);
            seq.Append(popup.DOScale(Vector3.one * popupScale, 0.5f).SetEase(Ease.OutBack));

            TMP_Text title = popup.Find("TitleBar") != null ? popup.Find("TitleBar").GetComponentInChildren<TMP_Text>(true) : levelCompletePopup.GetComponentInChildren<TMP_Text>(true);
            if (title != null)
            {
                title.transform.DOKill(true);
                title.transform.localScale = Vector3.one;
                seq.Append(title.transform.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6, 0.6f));
            }

            // Stars pop in one after another.
            if (completeStars != null)
            {
                for (int i = 0; i < completeStars.childCount; i++)
                {
                    Transform s = completeStars.GetChild(i);
                    s.DOKill(); s.localScale = Vector3.zero;
                    seq.Insert(0.45f + i * 0.16f, s.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
                    seq.InsertCallback(0.45f + i * 0.16f, () => { if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound(); });
                }
            }
            if (completeEarned != null)
            {
                completeEarned.localScale = Vector3.zero;
                seq.Insert(0.95f, completeEarned.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            }

            Button continueButton = levelCompletePopup.GetComponentInChildren<Button>(true);
            if (continueButton != null)
            {
                Transform btn = continueButton.transform;
                btn.DOKill(true);
                btn.localScale = Vector3.one;
                seq.AppendCallback(() =>
                {
                    if (btn != null) btn.DOScale(1.06f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
                });
            }
            PlayUiConfetti();
        }
    }

    private int LevelEarnings()
    {
        int earned = earnedThisLevel;
        if (ObjectiveManager.Instance != null && ObjectiveManager.Instance.currentObjectives != null)
            foreach (var o in ObjectiveManager.Instance.currentObjectives)
                if (o.type == Level.ObjectiveType.EarnMoney) earned = Mathf.Max(earned, o.currentAmount);
        return earned;
    }

    private float popupScale = 1f;

    // Stars over the title, an "EARNED" line and a confetti layer, added once to the scene's popup.
    private void EnsureCompleteExtras()
    {
        if (completeStars != null || levelCompletePopup == null) return;
        UiSkin skin = UiSkin.Get();
        var popup = (RectTransform)levelCompletePopup.transform;
        popupScale = popup.localScale.x > 0.01f ? popup.localScale.x : 1.25f;
        popup.sizeDelta = new Vector2(popup.sizeDelta.x, 500f);

        // Layout: title bar, earned line, next-level line, continue button.
        Transform sub = popup.Find("SubText");
        if (sub is RectTransform subRt)
        {
            subRt.anchoredPosition = new Vector2(0f, -38f); subRt.sizeDelta = new Vector2(640f, 92f);
            if (subRt.TryGetComponent(out TMP_Text st)) { st.fontSize = 38f; st.enableAutoSizing = true; st.fontSizeMax = 38f; st.fontSizeMin = 24f; st.lineSpacing = -8f; }
        }
        Transform cont = popup.Find("ContinueButton");
        if (cont is RectTransform contRt) contRt.anchoredPosition = new Vector2(0f, -164f);

        if (skin == null) return;
        completeStars = UiKit.Rect("Stars", popup).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(360f, 110f));
        float[] xs = { -118f, 0f, 118f }, ys = { -8f, 14f, -8f }, ss = { 84f, 112f, 84f }, rz = { 14f, 0f, -14f };
        for (int i = 0; i < 3; i++)
        {
            Image s = UiKit.Image(completeStars, "Star" + i, skin.iconStar, Color.white, false);
            s.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(xs[i], ys[i]), new Vector2(ss[i], ss[i]));
            s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rz[i]);
        }

        Image pill = UiKit.Image(popup, "Earned", skin.titleBar, Color.white, true);
        completeEarned = pill.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 64f), new Vector2(440f, 84f));
        Image cash = UiKit.Image(pill.transform, "Cash", skin.iconCash, Color.white, false);
        cash.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 3f), new Vector2(58f, 58f));
        TMP_Text label = UiKit.Text(pill.transform, "Label", "EARNED", 30f, UiSkin.Cream, true, TextAlignmentOptions.Left);
        label.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 3f), new Vector2(150f, 50f));
        completeEarnedText = UiKit.Text(pill.transform, "Amount", "$0", 46f, UiSkin.Gold, true, TextAlignmentOptions.Right);
        completeEarnedText.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f), new Vector2(200f, 60f));

        confettiLayer = UiKit.Rect("UiConfetti", popup.parent);
        confettiLayer.Stretch();
    }

    private void PlayUiConfetti()
    {
        if (confettiLayer == null) return;
        confettiLayer.gameObject.SetActive(true);
        confettiLayer.SetSiblingIndex(levelCompletePopup.transform.GetSiblingIndex()); // above the dimmer, below the card
        foreach (Transform c in confettiLayer) { c.DOKill(); Destroy(c.gameObject); }
        Color[] colors = { UiSkin.Gold, UiSkin.Leaf, new Color32(232, 70, 60, 255), new Color32(80, 160, 235, 255), UiSkin.Cream };
        Rect area = confettiLayer.rect;
        for (int i = 0; i < 46; i++)
        {
            Image bit = UiKit.Image(confettiLayer, "Bit", null, colors[i % colors.Length], false);
            RectTransform r = bit.rectTransform;
            float x = Random.Range(area.xMin, area.xMax);
            r.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Random.Range(12f, 20f), Random.Range(20f, 32f)));
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(x - area.center.x, Random.Range(20f, 160f));
            r.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float fall = area.height + 200f, dur = Random.Range(2.2f, 3.4f), delay = Random.Range(0f, 0.6f);
            r.DOAnchorPosY(r.anchoredPosition.y - fall, dur).SetDelay(delay).SetEase(Ease.InQuad).SetUpdate(true);
            r.DOAnchorPosX(r.anchoredPosition.x + Random.Range(-140f, 140f), dur).SetDelay(delay).SetEase(Ease.InOutSine).SetUpdate(true);
            r.DOLocalRotate(new Vector3(0f, 0f, Random.Range(-720f, 720f)), dur, RotateMode.FastBeyond360).SetDelay(delay).SetUpdate(true)
                .OnComplete(() => { if (r != null) Destroy(r.gameObject); });
        }
    }

    // While the card is up the HUD (cash, level, objectives, buttons) fades out so only the card shows.
    private void HideHudForPopup(bool hide)
    {
        if (hide)
        {
            hiddenHud.Clear();
            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf) continue;
                if (levelCompletePopup != null && child == levelCompletePopup.transform) continue;
                if (levelCompleteBackdrop != null && child == levelCompleteBackdrop.transform) continue;
                if (confettiLayer != null && child == confettiLayer) continue;
                var g = child.GetComponent<CanvasGroup>();
                if (g == null) g = child.gameObject.AddComponent<CanvasGroup>();
                if (g.alpha < 0.01f) continue;
                g.DOKill(); g.DOFade(0f, 0.25f).SetUpdate(true);
                hiddenHud.Add(g);
            }
        }
        else
        {
            foreach (var g in hiddenHud) if (g != null) { g.DOKill(); g.DOFade(1f, 0.3f).SetUpdate(true); }
            hiddenHud.Clear();
        }
    }

    private void HideLevelCompletePopup()
    {
        if (levelCompletePopup != null)
        {
            levelCompletePopup.transform.DOKill(true);
            Button continueButton = levelCompletePopup.GetComponentInChildren<Button>(true);
            if (continueButton != null)
            {
                continueButton.transform.DOKill();
                continueButton.transform.localScale = Vector3.one;
            }
            levelCompletePopup.SetActive(false);
        }
        if (confettiLayer != null)
        {
            foreach (Transform c in confettiLayer) { c.DOKill(); Destroy(c.gameObject); }
        }
        HideHudForPopup(false);

        if (levelCompleteBackdrop != null)
        {
            levelCompleteBackdrop.DOKill();
            levelCompleteBackdrop.alpha = 0f;
            levelCompleteBackdrop.gameObject.SetActive(false);
        }
    }
    public void UpdateLevelText(int levelNumber)
    {
        if (levelText != null) levelText.text = freeFarmMode ? FreeFarmManager.DisplayName : "LEVEL " + levelNumber.ToString();
    }

    public void ResetProgress()
    {
        itemCounts.Clear();
        UpdateAllUI();
    }

    public void TriggerLevelCompleteUI()
    {
        ShowLevelCompletePopup();
        ForceCompleteProgressBar();
    }

    public void ToggleObjectivePanel()
    {
        if (objectivePanelParent == null) return;
        Transform targetPanelToToggle = objectivePanelParent.parent;
        if (targetPanelToToggle == null) targetPanelToToggle = objectivePanelParent;

        RectTransform panelRect = targetPanelToToggle.GetComponent<RectTransform>();
        CanvasGroup canvasGroup = targetPanelToToggle.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
        {
            canvasGroup = targetPanelToToggle.gameObject.AddComponent<CanvasGroup>();
        }

        isObjectivePanelOpen = !isObjectivePanelOpen;

        panelRect.DOKill();
        canvasGroup.DOKill();

        if (isObjectivePanelOpen)
        {
            targetPanelToToggle.gameObject.SetActive(true);
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            canvasGroup.DOFade(1f, 0.3f).SetUpdate(true);
            panelRect.DOScale(Vector3.one, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);

            if (toggleButtonIndicatorText != null)
            {
                toggleButtonIndicatorText.text = "^";
                toggleButtonIndicatorText.color = Color.white;
            }
        }
        else
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            canvasGroup.DOFade(0f, 0.25f).SetUpdate(true);
            panelRect.DOScale(Vector3.zero, 0.25f).SetEase(Ease.InBack).SetUpdate(true);

            if (toggleButtonIndicatorText != null)
            {
                toggleButtonIndicatorText.text = "--";
                toggleButtonIndicatorText.color = Color.white;
            }
        }
    }
}
