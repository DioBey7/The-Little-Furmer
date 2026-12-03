using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using TMPro;

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    public enum TutorialStep { None, Welcome, Collect, Sell, Produce, UnlockArea, BuyAI, Upgrade, Completed }
    public TutorialStep currentStep = TutorialStep.None;

    [Header("Debug & Calibration")]
    // Was "forceTutorial", which was left ticked in the scene and made every level replay its
    // tutorial after CONTINUE. Renamed so that stale value is dropped; it only works in the Editor.
    [Tooltip("Editor testing only: replay the tutorial every time a level loads.")]
    public bool replayTutorialInEditor = false;
    public Vector3 arrowRotationOffset = new Vector3(0f, 0f, 0f);
    public float arrowOrbitRadius = 1.35f;
    public float arrowHeightOffset = 0.25f;

    [Header("References")]
    public Transform arrowPointer;
    public GameObject instructionTextObject;

    private Transform playerTransform;
    private ItemCollecting playerInventory;

    private Field.CropArea targetCropArea;
    private StockArea targetStockArea;
    private FactoryArea targetFactoryArea;
    private UnlockArea targetUnlockArea;
    private AiBuyArea targetAiBuyArea;
    private Transform upgradeTarget;

    private Transform currentTarget;
    private Vector3 customTargetPosition;
    private bool useCustomTargetPosition = false;

    private int collectedCount = 0;
    private int targetCollectAmount = 3;
    private int soldCount = 0;
    private int producedCount = 0;

    private Coroutine arrowCoroutine;
    private int currentLevelIndex;
    private bool isInitialized = false;
    private TMP_Text cachedTextComponent;

    private Vector3 originalArrowScale = Vector3.one;
    private Vector3 originalTextScale = Vector3.one;

    // Grandpa Whiskers "speaks" every tutorial line: his portrait sits on the banner.
    private RectTransform grandpaIcon;
    private RectTransform grandpaFace;
    private bool bannerHidden;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (instructionTextObject != null)
        {
            cachedTextComponent = instructionTextObject.GetComponentInChildren<TMP_Text>(true);
            originalTextScale = instructionTextObject.transform.localScale;
            if (originalTextScale == Vector3.zero) originalTextScale = Vector3.one;
            instructionTextObject.SetActive(false);
            AttachGrandpaIcon();
            // A slimmer banner: it covers less of the farm (the whole UI already scales up on small screens).
            if (cachedTextComponent != null) { cachedTextComponent.enableAutoSizing = false; cachedTextComponent.fontSize = 27f; }
            var hl = instructionTextObject.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (hl != null) hl.padding = new RectOffset(hl.padding.left, 30, 12, 12);
        }

        if (arrowPointer != null)
        {
            originalArrowScale = arrowPointer.localScale;
            if (originalArrowScale == Vector3.zero) originalArrowScale = Vector3.one;
            arrowPointer.gameObject.SetActive(false);
        }

        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.OnLevelStarted -= InitializeAutoTutorial;
            LevelManager.Instance.OnLevelStarted += InitializeAutoTutorial;

            if (LevelManager.Instance.currentLevelInstance != null)
            {
                InitializeAutoTutorial();
            }
        }
    }

    private void OnDestroy()
    {
        if (LevelManager.Instance != null)
        {
            LevelManager.Instance.OnLevelStarted -= InitializeAutoTutorial;
        }

        if (arrowPointer != null) arrowPointer.DOKill();
        if (instructionTextObject != null) instructionTextObject.transform.DOKill();
    }

    private void InitializeAutoTutorial()
    {
        if (isInitialized)
        {
            // A new level was loaded while the previous level's tutorial was still running:
            // its targets are gone, so drop it and start fresh for this level.
            if (LevelManager.Instance == null || LevelManager.Instance.CurrentLevelIndex == currentLevelIndex) return;
            HideForLevelComplete();
        }

        if (LevelManager.Instance != null)
            currentLevelIndex = LevelManager.Instance.CurrentLevelIndex;

        bool replay = Application.isEditor && replayTutorialInEditor;
        if (!replay && PlayerPrefs.GetInt($"TutorialCompleted_Lvl{currentLevelIndex}", 0) == 1)
        {
            CompleteTutorial(false, false);
            return;
        }

        StartCoroutine(DelayedSetupRoutine());
    }

    private IEnumerator DelayedSetupRoutine()
    {
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(0.15f);

        // Grandpa's intro cutscene plays first on a new farm.
        while (StoryDirector.HoldTutorial || StoryDirector.IsPlaying) yield return null;

        isInitialized = true;
        collectedCount = 0;
        soldCount = 0;
        producedCount = 0;

        AutoFindLevelTargets();
        StartLevelTutorial();
    }

    private void AutoFindLevelTargets()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerInventory = playerObj.GetComponent<ItemCollecting>();
        }
        else
        {
            Character charComp = FindObjectOfType<Character>();
            if (charComp != null)
            {
                playerTransform = charComp.transform;
                playerInventory = charComp.GetComponent<ItemCollecting>();
            }
        }

        Field[] fields = FindObjectsOfType<Field>();
        targetCropArea = null;
        foreach (Field f in fields)
        {
            if (!f.gameObject.activeInHierarchy) continue;
            foreach (var area in f.cropAreas)
            {
                bool isLocked = area.cachedUnlockArea != null && area.cachedUnlockArea.gameObject.activeInHierarchy;
                if (!isLocked && area.dirtPoints.Count > 0)
                {
                    targetCropArea = area;
                    break;
                }
            }
            if (targetCropArea != null) break;
        }

        StockArea[] stocks = FindObjectsOfType<StockArea>();
        targetStockArea = null;
        foreach (StockArea s in stocks)
        {
            if (!s.gameObject.activeInHierarchy) continue;
            if (targetCropArea != null && s.isTypeCached && s.AcceptedItemType == targetCropArea.cachedItemType)
            {
                targetStockArea = s;
                break;
            }
        }
        if (targetStockArea == null && stocks.Length > 0) targetStockArea = stocks[0];

        FactoryArea[] factories = FindObjectsOfType<FactoryArea>();
        targetFactoryArea = null;
        foreach (FactoryArea fac in factories)
        {
            if (fac.gameObject.activeInHierarchy)
            {
                targetFactoryArea = fac;
                break;
            }
        }

        UnlockArea[] unlocks = FindObjectsOfType<UnlockArea>();
        targetUnlockArea = null;
        float minUnlockDist = Mathf.Infinity;
        foreach (UnlockArea u in unlocks)
        {
            if (u.gameObject.activeInHierarchy)
            {
                float d = playerTransform != null ? Vector3.Distance(playerTransform.position, u.transform.position) : 0f;
                if (d < minUnlockDist)
                {
                    minUnlockDist = d;
                    targetUnlockArea = u;
                }
            }
        }

        AiBuyArea[] aiBuys = FindObjectsOfType<AiBuyArea>();
        targetAiBuyArea = null;
        foreach (AiBuyArea a in aiBuys)
        {
            if (a.gameObject.activeInHierarchy)
            {
                targetAiBuyArea = a;
                break;
            }
        }

        upgradeTarget = null;
        BackpackUpgradeArea bagUpgrade = FindObjectOfType<BackpackUpgradeArea>();
        if (bagUpgrade != null && bagUpgrade.gameObject.activeInHierarchy)
        {
            upgradeTarget = GetInteractableCenter(bagUpgrade.transform);
        }
        else
        {
            StockUpgradeArea stockUpg = FindObjectOfType<StockUpgradeArea>();
            if (stockUpg != null && stockUpg.gameObject.activeInHierarchy)
                upgradeTarget = GetInteractableCenter(stockUpg.transform);
            else
            {
                FieldUpgradeArea fieldUpg = FindObjectOfType<FieldUpgradeArea>();
                if (fieldUpg != null && fieldUpg.gameObject.activeInHierarchy)
                    upgradeTarget = GetInteractableCenter(fieldUpg.transform);
            }
        }
    }

    private Vector3 GetCropAreaCenter(Field.CropArea area)
    {
        if (area == null || area.dirtPoints == null || area.dirtPoints.Count == 0)
            return Vector3.zero;

        Vector3 sum = Vector3.zero;
        int activeCount = 0;
        foreach (Transform t in area.dirtPoints)
        {
            if (t != null && t.gameObject.activeInHierarchy)
            {
                sum += t.position;
                activeCount++;
            }
        }
        if (activeCount > 0) return sum / activeCount;
        if (area.areaRoot != null) return area.areaRoot.position;
        return area.dirtPoints[0] != null ? area.dirtPoints[0].position : Vector3.zero;
    }

    private Transform GetStockTargetTransform(StockArea stock)
    {
        if (stock == null) return null;
        if (stock.fillPoint != null) return stock.fillPoint;
        StockPointReference refComp = stock.GetComponentInChildren<StockPointReference>();
        if (refComp != null) return refComp.transform;
        return stock.transform;
    }

    private Transform GetFactoryTargetTransform(FactoryArea factory)
    {
        if (factory == null) return null;
        if (factory.inputPoint != null) return factory.inputPoint;
        FactoryTrigger trig = factory.GetComponentInChildren<FactoryTrigger>();
        if (trig != null) return trig.transform;
        return factory.transform;
    }

    private Transform GetInteractableCenter(Transform root)
    {
        if (root == null) return null;
        Collider col = root.GetComponentInChildren<Collider>();
        if (col != null) return col.transform;
        return root;
    }

    private void StartLevelTutorial()
    {
        if (currentLevelIndex == 0)
        {
            if (targetCropArea != null)
            {
                StartCoroutine(WelcomeSequenceRoutine());
            }
            else CompleteTutorial(false, false);
        }
        else if (currentLevelIndex == 1)
        {
            if (targetUnlockArea != null)
            {
                TransitionToStep(TutorialStep.UnlockArea, GetInteractableCenter(targetUnlockArea.transform), "BIG FARM, BIG PLANS! STAND ON A LOCKED PAD\nAND YOUR CASH UNLOCKS IT BIT BY BIT.");
            }
            else if (targetAiBuyArea != null)
            {
                TransitionToStep(TutorialStep.BuyAI, GetInteractableCenter(targetAiBuyArea.transform), "STAND ON THE HELPER PAD TO HIRE A HELPER.\nHELPERS HARVEST AND STOCK CROPS FOR YOU!");
            }
            else CompleteTutorial(false, false);
        }
        else if (currentLevelIndex == 2)
        {
            if (upgradeTarget != null)
            {
                TransitionToStep(TutorialStep.Upgrade, upgradeTarget, "SPEND CASH ON UPGRADES: A BIGGER BACKPACK\nAND BIGGER STOCKS MEAN MORE MONEY PER TRIP!");
            }
            else CompleteTutorial(false, false);
        }
        else if (currentLevelIndex == FreeFarmManager.LevelIndex && FreeFarmManager.IsActive)
        {
            StartCoroutine(FreeFarmTutorialRoutine());
        }
        else
        {
            CompleteTutorial(false, false);
        }
    }

    private IEnumerator WelcomeSequenceRoutine()
    {
        currentStep = TutorialStep.Welcome;
        SetInstructionText(Application.isMobilePlatform
            ? "WELCOME, LITTLE FARMER!\nDRAG ANYWHERE TO WALK. GROW CROPS AND SELL THEM!"
            : "WELCOME, LITTLE FARMER! WALK WITH <color=#7EC300>WASD</color>,\nTHE <color=#7EC300>ARROW KEYS</color> OR BY DRAGGING THE MOUSE.");

        yield return new WaitForSeconds(2.6f);

        Vector3 cropCenter = GetCropAreaCenter(targetCropArea);
        string cropName = targetCropArea != null ? targetCropArea.cachedItemType.ToString().ToUpperInvariant() + "S" : "CROPS";

        TransitionToCustomPosStep(TutorialStep.Collect, cropCenter, $"WALK THROUGH THE FIELD - RIPE CROPS JUMP\nINTO YOUR BACKPACK! ({cropName} 0/{targetCollectAmount})");
    }

    private void TransitionToStep(TutorialStep nextStep, Transform targetTransform, string instruction)
    {
        currentStep = nextStep;
        currentTarget = targetTransform;
        useCustomTargetPosition = false;

        SetInstructionText(instruction);
        ActivateArrow();
    }

    private void TransitionToCustomPosStep(TutorialStep nextStep, Vector3 worldPos, string instruction)
    {
        currentStep = nextStep;
        currentTarget = null;
        customTargetPosition = worldPos;
        useCustomTargetPosition = true;

        SetInstructionText(instruction);
        ActivateArrow();
    }

    private void ActivateArrow()
    {
        if (arrowPointer == null) return;

        arrowPointer.gameObject.SetActive(true);
        arrowPointer.DOKill();
        arrowPointer.localScale = originalArrowScale;
        arrowPointer.DOScale(originalArrowScale * 1.25f, 0.45f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);

        if (arrowCoroutine != null) StopCoroutine(arrowCoroutine);
        arrowCoroutine = StartCoroutine(ArrowPointerRoutine());
    }

    private IEnumerator ArrowPointerRoutine()
    {
        while (currentStep != TutorialStep.Completed && arrowPointer != null)
        {
            if (playerTransform == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) playerTransform = p.transform;
            }

            Vector3 targetPos = GetActiveTargetWorldPosition();

            if (playerTransform != null && targetPos != Vector3.zero)
            {
                Vector3 direction = targetPos - playerTransform.position;
                direction.y = 0f;
                float distance = direction.magnitude;

                if (distance < 1.15f)
                {
                    arrowPointer.position = Vector3.Lerp(arrowPointer.position, targetPos + Vector3.up * 1.2f, Time.deltaTime * 12f);
                }
                else
                {
                    Vector3 normDir = direction.normalized;
                    Vector3 orbitWorldPos = playerTransform.position + (normDir * arrowOrbitRadius) + (Vector3.up * arrowHeightOffset);
                    arrowPointer.position = orbitWorldPos;

                    Quaternion lookRot = Quaternion.LookRotation(normDir, Vector3.up) * Quaternion.Euler(arrowRotationOffset);
                    arrowPointer.rotation = Quaternion.Slerp(arrowPointer.rotation, lookRot, Time.deltaTime * 20f);
                }
            }

            yield return null;
        }
    }

    private Vector3 GetActiveTargetWorldPosition()
    {
        if (currentStep == TutorialStep.Produce && targetFactoryArea != null)
        {
            bool playerHasIngredient = true;
            if (playerInventory != null && targetFactoryArea.requiredIngredients.Count > 0)
            {
                ItemType neededType = targetFactoryArea.requiredIngredients[0].itemType;
                playerHasIngredient = playerInventory.HasItem(neededType);
            }

            if (!playerHasIngredient && targetCropArea != null)
            {
                return GetCropAreaCenter(targetCropArea);
            }

            Transform facInput = GetFactoryTargetTransform(targetFactoryArea);
            return facInput != null ? facInput.position : targetFactoryArea.transform.position;
        }

        if (useCustomTargetPosition) return customTargetPosition;

        if (currentTarget != null)
        {
            if (currentTarget.TryGetComponent(out Collider col))
                return col.bounds.center;
            return currentTarget.position;
        }

        return Vector3.zero;
    }

    public void OnItemCollected()
    {
        if (currentStep == TutorialStep.Collect)
        {
            collectedCount++;
            int clamped = Mathf.Min(collectedCount, targetCollectAmount);
            string cropName = targetCropArea != null ? targetCropArea.cachedItemType.ToString().ToUpperInvariant() + "S" : "CROPS";

            UpdateInstructionTextSubtle($"WALK THROUGH THE FIELD - RIPE CROPS JUMP\nINTO YOUR BACKPACK! ({cropName} {clamped}/{targetCollectAmount})");

            if (collectedCount >= targetCollectAmount)
            {
                Transform stockSpot = GetStockTargetTransform(targetStockArea);
                TransitionToStep(TutorialStep.Sell, stockSpot, "NOW STAND ON THE \"SELL HERE\" PAD.\nYOUR CROPS GO ON THE STAND AND EARN CASH!");
            }
        }
        else if (currentStep == TutorialStep.Produce)
        {
            UpdateInstructionTextSubtle("GOT THEM! NOW BRING THEM TO THE SHOP'S\nPAD - IT TURNS THEM INTO NEW GOODS.");
        }
    }

    public void OnItemSold()
    {
        if (currentStep != TutorialStep.Sell) return;
        soldCount++;

        if (soldCount >= 1)
        {
            if (targetFactoryArea != null)
            {
                Transform facSpot = GetFactoryTargetTransform(targetFactoryArea);
                TransitionToStep(TutorialStep.Produce, facSpot, "SHOPS MAKE NEW GOODS FROM YOUR CROPS.\nCHECK THE RECIPE, THEN STAND ON ITS PAD.");
            }
            else
            {
                CompleteTutorial(true, true);
            }
        }
    }

    public void OnItemProduced()
    {
        if (currentStep != TutorialStep.Produce) return;
        producedCount++;

        if (producedCount >= 1)
        {
            CompleteTutorial(true, true);
        }
    }

    public void OnAreaUnlocked()
    {
        if (currentStep != TutorialStep.UnlockArea) return;

        if (targetAiBuyArea == null)
        {
            targetAiBuyArea = FindObjectOfType<AiBuyArea>();
        }

        if (targetAiBuyArea != null && targetAiBuyArea.gameObject.activeInHierarchy)
        {
            TransitionToStep(TutorialStep.BuyAI, GetInteractableCenter(targetAiBuyArea.transform), "AREA UNLOCKED! NOW HIRE A HELPER -\nTHEY HARVEST AND STOCK CROPS FOR YOU.");
        }
        else
        {
            CompleteTutorial(true, true);
        }
    }

    public void OnAiPurchased()
    {
        if (currentStep != TutorialStep.BuyAI) return;
        CompleteTutorial(true, true);
    }

    public void OnSystemUpgraded()
    {
        if (currentStep != TutorialStep.Upgrade) return;
        CompleteTutorial(true, true);
    }

    private void CompleteTutorial(bool playFx, bool showCompletionMessage)
    {
        StartCoroutine(CompleteTutorialRoutine(playFx, showCompletionMessage));
    }

    private IEnumerator CompleteTutorialRoutine(bool playFx, bool showCompletionMessage)
    {
        currentStep = TutorialStep.Completed;
        HideUiPointer();
        SetBannerTop(false);
        isInitialized = false;

        if (arrowCoroutine != null) StopCoroutine(arrowCoroutine);

        if (arrowPointer != null)
        {
            arrowPointer.DOKill();
            arrowPointer.gameObject.SetActive(false);
        }

        PlayerPrefs.SetInt($"TutorialCompleted_Lvl{currentLevelIndex}", 1);
        PlayerPrefs.Save();

        if (playFx && SoundManager.Instance != null && SoundManager.Instance.levelUpClip != null)
        {
            SoundManager.Instance.PlaySFX(SoundManager.Instance.levelUpClip);
        }

        if (showCompletionMessage)
        {
            SetInstructionText(currentLevelIndex == FreeFarmManager.LevelIndex
                ? "THE FARM IS ALL YOURS NOW. MAKE IT GROW\nAND KEEP EVERY CUSTOMER SMILING!"
                : "YOU'VE GOT IT! FINISH THE OBJECTIVES\nON THE RIGHT TO COMPLETE THE LEVEL.");
            yield return new WaitForSeconds(2.8f);
        }

        if (instructionTextObject != null)
        {
            instructionTextObject.transform.DOKill();
            instructionTextObject.transform.DOScale(Vector3.zero, 0.35f).SetEase(Ease.InBack).OnComplete(() =>
            {
                instructionTextObject.SetActive(false);
            });
        }
    }

    /// <summary>
    /// Hides the arrow and banner at once when the level ends, without marking the tutorial as done.
    /// Also lets the next level start its own tutorial (InitializeAutoTutorial skips while initialized).
    /// </summary>
    public void HideForLevelComplete()
    {
        StopAllCoroutines();
        HideUiPointer();
        SetBannerTop(false);
        arrowCoroutine = null;
        currentStep = TutorialStep.None;
        isInitialized = false;

        if (arrowPointer != null)
        {
            arrowPointer.DOKill();
            arrowPointer.gameObject.SetActive(false);
        }

        if (instructionTextObject != null)
        {
            instructionTextObject.transform.DOKill();
            instructionTextObject.transform.localScale = originalTextScale;
            instructionTextObject.SetActive(false);
        }
    }

    // ======================= Level 4 (Free Farm) tutorial =======================

    private RectTransform uiPointer;
    private Coroutine uiPointerRoutine;
    private bool bannerAtTop;
    private Vector2 bannerHomeAnchorMin, bannerHomeAnchorMax, bannerHomePivot, bannerHomePos;

    private static BuildController.Mode BuildMode => BuildController.Instance != null ? BuildController.Instance.CurrentMode : BuildController.Mode.Off;

    /// <summary>
    /// Grandpa walks the player through the Free Farm once: the build shop, picking and placing,
    /// editing and selling, closing the shop, buying land, and keeping customers happy.
    /// Every step waits for the player to actually do it (or times out on the "look" steps).
    /// </summary>
    private IEnumerator FreeFarmTutorialRoutine()
    {
        currentStep = TutorialStep.Welcome;
        string farm = FreeFarmManager.DisplayName;
        if (arrowPointer != null) arrowPointer.gameObject.SetActive(false);

        // 1. Open the build shop.
        if (BuildMode == BuildController.Mode.Off)
        {
            SetInstructionText("WELCOME TO " + farm + "! THIS LAND IS YOURS TO SHAPE.\nTAP <color=#7EC300>BUILD</color> TO OPEN THE BUILD SHOP.");
            PointAtUi("BuildButton", true);
            while (BuildMode == BuildController.Mode.Off) yield return null;
        }

        // 2. Pick something from the tray.
        SetBannerTop(true);
        SetInstructionText("EVERYTHING IS SORTED IN TABS: CROPS, STOCKS, SHOPS,\nHELPERS, UPGRADES, PERKS... TAP AN ITEM TO PICK IT.");
        PointAtUi("BuildTray/Tab_CROPS", true);
        float t = 0f;
        while (BuildMode != BuildController.Mode.Place && BuildMode != BuildController.Mode.Off) { t += Time.unscaledDeltaTime; yield return null; }
        if (BuildMode == BuildController.Mode.Off) { yield return FreeFarmTutorialTail(); yield break; }

        // 3. Place it.
        int placedBefore = PlacedCount();
        SetInstructionText("DRAG TO MOVE IT: <color=#7EC300>GREEN</color> FITS, <color=#E0533A>RED</color> IS BLOCKED.\nTURN ROTATES IT, THEN PRESS BUILD.");
        PointAtUi("BuildActions/Confirm", true);
        while (PlacedCount() <= placedBefore && BuildMode != BuildController.Mode.Off)
        {
            // They went back to the tray: point there again until they pick something.
            if (BuildMode == BuildController.Mode.Browse) PointAtUi("BuildTray/Tab_CROPS", true);
            else if (BuildMode == BuildController.Mode.Place) PointAtUi("BuildActions/Confirm", true);
            yield return null;
        }
        if (PlacedCount() > placedBefore) PlayTutorialFx();

        // 4. Edit and sell.
        if (BuildMode != BuildController.Mode.Off)
        {
            HideUiPointer();
            SetInstructionText("NICE ONE! TAP ANYTHING YOU BUILT TO <color=#4FA3E0>MOVE</color> IT,\nOR <color=#E0533A>REMOVE</color> IT AND GET SOME CASH BACK.");
            t = 0f;
            while (t < 7f && BuildMode != BuildController.Mode.Selected && BuildMode != BuildController.Mode.Off) { t += Time.unscaledDeltaTime; yield return null; }
            if (BuildMode == BuildController.Mode.Selected)
            {
                t = 0f;
                while (t < 6f && BuildMode == BuildController.Mode.Selected) { t += Time.unscaledDeltaTime; yield return null; }
            }
        }

        // 5. Close the shop.
        if (BuildMode != BuildController.Mode.Off)
        {
            SetInstructionText("ALL DONE FOR NOW? CLOSE THE SHOP\nAND GO BACK TO FARMING.");
            while (BuildMode != BuildController.Mode.Off)
            {
                PointAtUi(BuildMode == BuildController.Mode.Browse ? "BuildTray/Done" : "BuildActions/Cancel", true);
                yield return null;
            }
        }

        yield return FreeFarmTutorialTail();
    }

    private IEnumerator FreeFarmTutorialTail()
    {
        HideUiPointer();
        SetBannerTop(false);
        yield return new WaitForSeconds(0.4f);

        // 6. Buy land.
        LandPad pad = NearestLandPad();
        if (pad != null)
        {
            bool bought = false;
            System.Action<int> onBought = _ => bought = true;
            if (FreeFarmManager.Instance != null) FreeFarmManager.Instance.LandBought += onBought;
            TransitionToStep(TutorialStep.Welcome, pad.transform, "NEED MORE ROOM? STAND ON A <color=#FFC93C>BUY LAND</color> PAD\nAND YOUR FARM GROWS INTO THE NEW FIELD.");
            float t = 0f;
            while (!bought && t < 14f) { t += Time.deltaTime; yield return null; }
            if (FreeFarmManager.Instance != null) FreeFarmManager.Instance.LandBought -= onBought;
            if (bought) PlayTutorialFx();
            if (arrowCoroutine != null) StopCoroutine(arrowCoroutine);
            if (arrowPointer != null) { arrowPointer.DOKill(); arrowPointer.gameObject.SetActive(false); }
        }

        // 7. Happy customers.
        currentStep = TutorialStep.Welcome;
        SetInstructionText("HAPPY CUSTOMERS PAY MORE AND COME MORE OFTEN.\nSERVE THEM FAST AND WATCH THE <color=#FFC93C>HAPPINESS</color> METER!");
        PointAtUi("HappinessPanel", false);
        yield return new WaitForSeconds(6f);
        SetInstructionText("WAITING TOO LONG MAKES THEM GRUMPY. GRUMPY\nCUSTOMERS PAY LESS. <color=#FFC93C>PERKS</color> IN THE SHOP CHEER THEM UP!");
        yield return new WaitForSeconds(6f);
        HideUiPointer();
        CompleteTutorial(true, true);
    }

    private static int PlacedCount()
    {
        int n = 0;
        if (FreeFarmManager.Instance != null) foreach (var _ in FreeFarmManager.Instance.PlacedObjects) n++;
        return n;
    }

    private LandPad NearestLandPad()
    {
        LandPad best = null; float bd = float.MaxValue;
        Vector3 from = playerTransform != null ? playerTransform.position : Vector3.zero;
        foreach (LandPad p in FindObjectsOfType<LandPad>())
        {
            if (!p.gameObject.activeInHierarchy) continue;
            float d = (p.transform.position - from).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }

    private void PlayTutorialFx()
    {
        if (SoundManager.Instance != null && SoundManager.Instance.levelUpClip != null) SoundManager.Instance.PlaySFX(SoundManager.Instance.levelUpClip, 0.6f);
    }

    /// <summary>Moves the banner to the top of the screen while the build shop covers the bottom.</summary>
    private void SetBannerTop(bool top)
    {
        if (instructionTextObject == null || bannerAtTop == top) return;
        RectTransform b = instructionTextObject.GetComponent<RectTransform>();
        if (b == null) return;
        if (top)
        {
            bannerHomeAnchorMin = b.anchorMin; bannerHomeAnchorMax = b.anchorMax; bannerHomePivot = b.pivot; bannerHomePos = b.anchoredPosition;
            b.anchorMin = b.anchorMax = new Vector2(0.5f, 1f);
            b.pivot = new Vector2(0.5f, 1f);
            b.anchoredPosition = new Vector2(40f, -185f);
        }
        else
        {
            b.anchorMin = bannerHomeAnchorMin; b.anchorMax = bannerHomeAnchorMax; b.pivot = bannerHomePivot; b.anchoredPosition = bannerHomePos;
        }
        bannerAtTop = top;
    }

    private string pointerTarget;

    /// <summary>A bouncing arrow that points at a HUD element, found by its path under the HUD canvas.</summary>
    private void PointAtUi(string path, bool fromAbove)
    {
        if (pointerTarget == path && uiPointer != null && uiPointer.gameObject.activeSelf) return;
        RectTransform canvas = UiManager.Instance != null ? (RectTransform)UiManager.Instance.transform : null;
        if (canvas == null) return;
        Transform target = canvas.Find(path);
        if (target == null)
        {
            // Not a direct path: look for the last name anywhere under its first part.
            string[] parts = path.Split('/');
            Transform scope = parts.Length > 1 ? canvas.Find(parts[0]) : canvas;
            if (scope != null)
                foreach (Transform t in scope.GetComponentsInChildren<Transform>(true))
                    if (t.name == parts[parts.Length - 1]) { target = t; break; }
        }
        if (target == null) { HideUiPointer(); return; }
        pointerTarget = path;
        if (uiPointer == null)
        {
            UiSkin skin = UiSkin.Get();
            var go = new GameObject("TutorialPointer", typeof(RectTransform));
            go.layer = 5;
            uiPointer = (RectTransform)go.transform;
            uiPointer.SetParent(canvas, false);
            uiPointer.sizeDelta = new Vector2(96f, 96f);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = skin != null ? skin.iconPlay : null;
            img.color = new Color32(255, 201, 60, 255);
            img.raycastTarget = false;
            img.preserveAspect = true;
            var sh = go.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = new Color(0.23f, 0.13f, 0.07f, 0.8f);
            sh.effectDistance = new Vector2(3f, -4f);
        }
        uiPointer.gameObject.SetActive(true);
        uiPointer.SetAsLastSibling();
        if (uiPointerRoutine != null) StopCoroutine(uiPointerRoutine);
        uiPointerRoutine = StartCoroutine(UiPointerRoutine((RectTransform)target, fromAbove));
    }

    private IEnumerator UiPointerRoutine(RectTransform target, bool fromAbove)
    {
        uiPointer.localScale = Vector3.zero;
        uiPointer.DOKill();
        uiPointer.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        uiPointer.localRotation = Quaternion.Euler(0f, 0f, fromAbove ? -90f : 180f);
        RectTransform canvas = (RectTransform)uiPointer.parent;
        Camera uiCam = null;
        Canvas c = canvas.GetComponent<Canvas>();
        if (c != null && c.renderMode != RenderMode.ScreenSpaceOverlay) uiCam = c.worldCamera;
        while (target != null && uiPointer != null)
        {
            if (!target.gameObject.activeInHierarchy) { uiPointer.gameObject.SetActive(false); yield return null; continue; }
            uiPointer.gameObject.SetActive(true);
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 anchorWorld = fromAbove ? (corners[1] + corners[2]) * 0.5f : (corners[0] + corners[1]) * 0.5f;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, anchorWorld);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, uiCam, out Vector2 local);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 22f;
            Vector2 off = fromAbove ? new Vector2(0f, 60f + bob) : new Vector2(-60f - bob, 0f);
            uiPointer.anchorMin = uiPointer.anchorMax = new Vector2(0.5f, 0.5f);
            uiPointer.anchoredPosition = local + off;
            yield return null;
        }
    }

    private void HideUiPointer()
    {
        pointerTarget = null;
        if (uiPointerRoutine != null) { StopCoroutine(uiPointerRoutine); uiPointerRoutine = null; }
        if (uiPointer != null) { uiPointer.DOKill(); uiPointer.gameObject.SetActive(false); }
    }

    /// <summary>NEW GAME reloads Level 1 (maybe while it was already loaded): start its tutorial over.</summary>
    public void RestartForNewGame()
    {
        for (int i = 0; i < 8; i++) PlayerPrefs.DeleteKey($"TutorialCompleted_Lvl{i}");
        PlayerPrefs.Save();
        HideForLevelComplete();
        currentLevelIndex = -1;
        InitializeAutoTutorial();
    }

    /// <summary>Cutscenes hide the banner and arrow without touching the tutorial's progress.</summary>
    public void SetBannerHidden(bool hidden)
    {
        bannerHidden = hidden;
        if (instructionTextObject != null && currentStep != TutorialStep.None && currentStep != TutorialStep.Completed)
            instructionTextObject.SetActive(!hidden);
        if (arrowPointer != null && currentStep != TutorialStep.None && currentStep != TutorialStep.Completed && currentStep != TutorialStep.Welcome)
            arrowPointer.gameObject.SetActive(!hidden);
    }

    private void AttachGrandpaIcon()
    {
        StoryAssets story = StoryAssets.Get();
        if (story == null || story.portrait == null || instructionTextObject == null) return;
        RectTransform banner = instructionTextObject.GetComponent<RectTransform>();
        if (banner == null) return;

        // Grandpa's round badge sits on the banner's left end; the text makes room for it.
        float size = 176f;
        grandpaIcon = StoryUi.Medallion(banner, size, out grandpaFace);
        grandpaIcon.name = "GrandpaIcon";
        grandpaIcon.anchorMin = grandpaIcon.anchorMax = new Vector2(0f, 0.5f);
        grandpaIcon.pivot = new Vector2(0.5f, 0.5f);
        grandpaIcon.anchoredPosition = new Vector2(18f, 10f);
        grandpaIcon.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        grandpaIcon.SetAsLastSibling();
        var layout = banner.GetComponent<UnityEngine.UI.HorizontalOrVerticalLayoutGroup>();
        if (layout != null) layout.padding.left = Mathf.Max(layout.padding.left, Mathf.RoundToInt(size * 0.5f + 34f));
    }

    private void GrandpaTalks()
    {
        if (grandpaIcon == null) return;
        grandpaIcon.DOKill(true);
        grandpaIcon.localScale = Vector3.one;
        grandpaIcon.DOPunchScale(Vector3.one * 0.1f, 0.4f, 4, 0.6f).SetDelay(0.15f);
        if (grandpaFace != null)
        {
            grandpaFace.DOKill(true);
            Vector2 home = grandpaFace.anchoredPosition;
            grandpaFace.DOAnchorPosY(home.y + 6f, 0.12f).SetLoops(6, LoopType.Yoyo).SetEase(Ease.InOutSine).SetDelay(0.15f)
                .OnComplete(() => grandpaFace.anchoredPosition = home);
        }
        StoryAssets story = StoryAssets.Get();
        if (story != null && story.voiceBlip != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(story.voiceBlip, 0.4f);
    }

    private void SetInstructionText(string text)
    {
        if (instructionTextObject == null) return;

        instructionTextObject.SetActive(!bannerHidden);
        GrandpaTalks();

        if (cachedTextComponent != null)
        {
            cachedTextComponent.text = text;
        }

        instructionTextObject.transform.DOKill();
        instructionTextObject.transform.localScale = Vector3.zero;

        Sequence textSeq = DOTween.Sequence();
        textSeq.Append(instructionTextObject.transform.DOScale(originalTextScale * 1.15f, 0.35f).SetEase(Ease.OutBack));
        textSeq.Append(instructionTextObject.transform.DOScale(originalTextScale, 0.15f).SetEase(Ease.InSine));

        instructionTextObject.transform.DOScale(originalTextScale * 1.05f, 0.9f)
            .SetLoops(-1, LoopType.Yoyo)
            .SetEase(Ease.InOutSine)
            .SetDelay(0.5f);
    }

    private void UpdateInstructionTextSubtle(string text)
    {
        if (instructionTextObject == null || cachedTextComponent == null) return;
        cachedTextComponent.text = text;
        instructionTextObject.transform.DOKill();
        instructionTextObject.transform.localScale = originalTextScale;
        instructionTextObject.transform.DOPunchScale(originalTextScale * 0.12f, 0.25f, 5, 1f);
    }
}
