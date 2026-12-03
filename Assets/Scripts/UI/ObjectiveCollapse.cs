using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Objectives card as a small carousel: it shows one goal at a time so it never covers the farm.
// Swipe the card left or right (or tap the arrows in its title bar) to page through every goal
// of the level; the title shows which one you are on and dots underneath show how many there are.
public class ObjectiveCollapse : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Image header;
    public TMP_Text headerText;
    public RectTransform rows;

    [Tooltip("How far (canvas units) a swipe must travel to change page.")]
    public float swipeDistance = 50f;

    private int page;
    private bool allDoneShown, hadGoals;
    private int lastCount = -1;
    private float rowsHomeX;
    private bool dragging, sliding;
    private float dragX;
    private RectTransform dots;
    private Button prevButton, nextButton;
    private static readonly Color DotOn = new Color(0.36f, 0.22f, 0.13f, 1f);
    private static readonly Color DotOff = new Color(0.36f, 0.22f, 0.13f, 0.35f);

    private void Awake()
    {
        if (rows == null) return;
        rowsHomeX = rows.anchoredPosition.x;
        // The rows sit outside the title bar, so they need their own (invisible) touch target.
        if (rows.GetComponent<Graphic>() == null) rows.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
        var relay = rows.GetComponent<ObjectiveCollapseRelay>(); if (relay == null) relay = rows.gameObject.AddComponent<ObjectiveCollapseRelay>();
        relay.owner = this;
        if (header != null) header.raycastTarget = true;
        BuildArrows();
        BuildDots();
    }

    // ---------- swiping (on the title bar or the goal itself)
    public void OnBeginDrag(PointerEventData e) { if (sliding || Count() < 2) return; dragging = true; dragX = 0f; }
    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragX += e.delta.x / CanvasScale();
        rows.anchoredPosition = new Vector2(rowsHomeX + Mathf.Clamp(dragX, -160f, 160f), rows.anchoredPosition.y);
    }
    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        if (Mathf.Abs(dragX) >= swipeDistance) Go(dragX < 0 ? 1 : -1);
        else rows.DOAnchorPosX(rowsHomeX, 0.15f).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    public void Next() => Go(1);
    public void Prev() => Go(-1);

    private void Go(int dir)
    {
        int n = Count(); if (n < 2 || sliding) return;
        sliding = true;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
        float w = Mathf.Max(120f, rows.rect.width);
        rows.DOKill();
        DOTween.Sequence().SetUpdate(true).SetTarget(rows)
            .Append(rows.DOAnchorPosX(rowsHomeX - dir * w, 0.12f).SetEase(Ease.InQuad))
            .AppendCallback(() =>
            {
                page = ((page + dir) % n + n) % n;
                Apply();
                rows.anchoredPosition = new Vector2(rowsHomeX + dir * w, rows.anchoredPosition.y);
            })
            .Append(rows.DOAnchorPosX(rowsHomeX, 0.16f).SetEase(Ease.OutQuad))
            .OnComplete(() => sliding = false)
            .OnKill(() => { sliding = false; if (rows != null) rows.anchoredPosition = new Vector2(rowsHomeX, rows.anchoredPosition.y); });
    }

    // ---------- keeping the card in step with the goal list
    private void Update()
    {
        if (rows == null) return;
        int n = Count();
        if (n != lastCount)
        {
            // New level (more goals than before): start at the first one. A finished goal: stay put.
            if (n > lastCount) { page = 0; allDoneShown = false; }
            if (n > 0) hadGoals = true;
            lastCount = n;
        }
        if (n > 0) page = Mathf.Clamp(page, 0, n - 1);
        Apply();
    }

    // One goal at a time leaves room for a taller card with bigger text.
    private static void Roomier(Transform row)
    {
        var le = row.GetComponent<LayoutElement>();
        if (le == null || le.preferredHeight >= 80f) return;
        le.preferredHeight = le.minHeight = 80f;
        foreach (var t in row.GetComponentsInChildren<TMP_Text>(true)) { t.fontSizeMax = 31f; t.fontSizeMin = 16f; t.lineSpacing = -10f; }
    }

    // Goals that are still on the list (a finished one shrinks away before it is removed).
    private int Count()
    {
        int n = 0;
        for (int i = 0; i < rows.childCount; i++) if (IsGoal(rows.GetChild(i))) n++;
        return n;
    }
    private static bool IsGoal(Transform t) => t.GetComponent<ObjectiveFinished>() == null;

    private void Apply()
    {
        int n = Count(), k = 0;
        // A goal that was just finished turns green and shrinks away: show it on its own while it does.
        Transform finishing = null;
        for (int i = 0; i < rows.childCount; i++)
        {
            var c = rows.GetChild(i);
            if (c.gameObject.activeSelf && !IsGoal(c)) { finishing = c; break; }
        }
        for (int i = 0; i < rows.childCount; i++)
        {
            var child = rows.GetChild(i);
            Roomier(child);
            if (!IsGoal(child)) { if (child != finishing && child.gameObject.activeSelf) child.gameObject.SetActive(false); continue; }
            bool show = finishing == null && k == page; k++;
            if (child.gameObject.activeSelf != show) child.gameObject.SetActive(show);
        }
        if (finishing != null) allDoneShown = false;
        if (headerText != null)
        {
            string t = finishing != null ? "GOAL DONE!"
                : n > 1 ? $"OBJECTIVE {page + 1}/{n}" : n == 1 ? "LAST OBJECTIVE" : hadGoals ? "ALL DONE!" : "OBJECTIVES";
            if (headerText.text != t) headerText.text = t;
            if (n == 0 && finishing == null && hadGoals && !allDoneShown)
            {
                allDoneShown = true;
                header.transform.DOKill(true);
                header.transform.DOPunchScale(Vector3.one * 0.15f, 0.45f, 6, 0.6f).SetUpdate(true);
            }
        }
        if (prevButton != null) { prevButton.gameObject.SetActive(n > 1); nextButton.gameObject.SetActive(n > 1); }
        UpdateDots(n);
    }

    // ---------- arrows and dots, made at runtime so the scene needs no changes
    private void BuildArrows()
    {
        if (header == null) return;
        prevButton = Arrow("Prev", "<", new Vector2(0f, 0.5f), new Vector2(22f, 0f), Prev);
        nextButton = Arrow("Next", ">", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), Next);
    }

    private Button Arrow(string name, string glyph, Vector2 anchor, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform; rt.SetParent(header.transform, false);
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(40f, 40f);
        go.GetComponent<Image>().color = new Color(0, 0, 0, 0);
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rt, false); label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        if (headerText != null) { label.font = headerText.font; label.fontSharedMaterial = headerText.fontSharedMaterial; label.color = headerText.color; }
        label.text = glyph; label.fontSize = 30; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        var b = go.GetComponent<Button>(); b.onClick.AddListener(onClick);
        return b;
    }

    private void BuildDots()
    {
        if (header == null) return;
        var go = new GameObject("GoalDots", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        var bg = go.GetComponent<Image>(); bg.color = new Color(1f, 0.96f, 0.86f, 0.95f); bg.sprite = null; bg.raycastTarget = false;
        var fit = go.GetComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        dots = (RectTransform)go.transform; dots.SetParent(header.transform, false);
        dots.anchorMin = dots.anchorMax = new Vector2(0.5f, 1f); dots.pivot = new Vector2(0.5f, 1f); dots.sizeDelta = new Vector2(200f, 10f);
        var h = go.GetComponent<HorizontalLayoutGroup>(); h.spacing = 8f; h.padding = new RectOffset(10, 10, 5, 5); h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false; h.childForceExpandWidth = h.childForceExpandHeight = false;
    }

    private void UpdateDots(int n)
    {
        if (dots == null) return;
        while (dots.childCount < n)
        {
            var d = new GameObject("Dot", typeof(RectTransform), typeof(Image)); var rt = (RectTransform)d.transform;
            rt.SetParent(dots, false); rt.sizeDelta = new Vector2(12f, 12f);
            var img = d.GetComponent<Image>(); img.sprite = DotSprite(); img.raycastTarget = false;
        }
        for (int i = 0; i < dots.childCount; i++)
        {
            var c = dots.GetChild(i); bool on = i < n;
            if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
            if (on) c.GetComponent<Image>().color = i == page ? DotOn : DotOff;
        }
        var pill = dots.GetComponent<Image>();
        if (pill.sprite == null && rows.childCount > 0) { var src = rows.GetChild(0).GetComponentInChildren<Image>(true); if (src != null && src.sprite != null) { pill.sprite = src.sprite; pill.type = Image.Type.Sliced; pill.color = Color.white; } }
        dots.gameObject.SetActive(n > 1);
        // sit just under the visible goal
        float below = (header.rectTransform.rect.height) + rows.rect.height + 8f;
        dots.anchoredPosition = new Vector2(0f, -below);
    }

    private static Sprite dotSprite;
    private static Sprite DotSprite()
    {
        if (dotSprite != null) return dotSprite;
        foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>()) if (s.name == "Knob") { dotSprite = s; break; }
        return dotSprite;
    }

    private float CanvasScale()
    {
        var c = GetComponentInParent<Canvas>(); return c != null ? Mathf.Max(0.01f, c.rootCanvas.scaleFactor) : 1f;
    }
}

// Marks a goal row that was just finished (it plays its "done" animation, then is destroyed).
public class ObjectiveFinished : MonoBehaviour { }

// Forwards swipes on the goal rows to the card.
public class ObjectiveCollapseRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public ObjectiveCollapse owner;
    public void OnBeginDrag(PointerEventData e) { if (owner != null) owner.OnBeginDrag(e); }
    public void OnDrag(PointerEventData e) { if (owner != null) owner.OnDrag(e); }
    public void OnEndDrag(PointerEventData e) { if (owner != null) owner.OnEndDrag(e); }
}
