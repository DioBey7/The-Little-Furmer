using TMPro;
using UnityEngine;

/// <summary>
/// Centers a button's icon and label as one group: the icon sits right next to the text and the
/// pair is centered on the button face, whatever the label says (labels change at runtime, e.g.
/// "PLAY" / "3/12" / "STORY"). Only the horizontal position is set, so PressFeedback can still
/// sink the contents vertically while the button is held.
/// </summary>
[DisallowMultipleComponent]
public class ButtonContentLayout : MonoBehaviour
{
    public RectTransform icon;
    public TMP_Text label;
    [Tooltip("Space between the icon and the text.")]
    public float gap = 10f;
    [Tooltip("Free space kept on the left and right edge of the button.")]
    public float padding = 14f;

    private RectTransform rect;
    private string lastText;
    private float lastWidth = -1f;
    private bool lastIconOn;
    private float iconX, labelX, labelW;

    private void Awake() => rect = (RectTransform)transform;

    private void OnEnable() => lastWidth = -1f; // re-measure on show

    private void LateUpdate()
    {
        if (label == null) return;
        if (rect == null) rect = (RectTransform)transform;
        float w = rect.rect.width;
        bool iconOn = icon != null && icon.gameObject.activeSelf;
        if (label.text != lastText || Mathf.Abs(w - lastWidth) > 0.01f || iconOn != lastIconOn)
            Recalculate(w, iconOn);

        if (iconOn && Mathf.Abs(icon.anchoredPosition.x - iconX) > 0.01f)
            icon.anchoredPosition = new Vector2(iconX, icon.anchoredPosition.y);
        RectTransform lr = label.rectTransform;
        if (Mathf.Abs(lr.anchoredPosition.x - labelX) > 0.01f)
            lr.anchoredPosition = new Vector2(labelX, lr.anchoredPosition.y);
        if (Mathf.Abs(lr.sizeDelta.x - labelW) > 0.01f)
            lr.sizeDelta = new Vector2(labelW, lr.sizeDelta.y);
    }

    private void Recalculate(float width, bool iconOn)
    {
        lastText = label.text;
        lastWidth = width;
        lastIconOn = iconOn;

        float iconW = iconOn ? icon.rect.width : 0f;
        float g = iconOn ? gap : 0f;
        float maxLabel = Mathf.Max(10f, width - padding * 2f - iconW - g);
        // With auto-size on, TMP measures at the largest font size; a label that does not fit
        // takes all the room it has and auto-size shrinks it.
        float preferred = string.IsNullOrEmpty(label.text) ? 0f : label.GetPreferredValues(label.text, 9999f, 9999f).x + 4f;
        labelW = Mathf.Min(preferred, maxLabel);

        float total = iconW + g + labelW;
        float start = (width - total) * 0.5f;
        iconX = start;
        labelX = start + iconW + g;
    }

    /// <summary>Wires the layout on a button built by UiKit (Icon + Label children).</summary>
    public static ButtonContentLayout Attach(RectTransform button, RectTransform icon, TMP_Text label, float padding)
    {
        // Anchor both to the left edge so x is a plain offset from the button's left side.
        if (icon != null)
        {
            Vector2 p = icon.anchoredPosition;
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(0f, p.y);
        }
        RectTransform lr = label.rectTransform;
        float bottom = lr.offsetMin.y, top = -lr.offsetMax.y;
        lr.anchorMin = new Vector2(0f, 0f);
        lr.anchorMax = new Vector2(0f, 1f);
        lr.pivot = new Vector2(0f, 0.5f);
        lr.sizeDelta = new Vector2(0f, -(top + bottom));
        lr.anchoredPosition = new Vector2(0f, (bottom - top) * 0.5f);
        label.alignment = TextAlignmentOptions.Center;

        var l = button.gameObject.AddComponent<ButtonContentLayout>();
        l.icon = icon;
        l.label = label;
        l.padding = padding;
        l.rect = button;
        l.Recalculate(button.rect.width > 0f ? button.rect.width : button.sizeDelta.x, icon != null && icon.gameObject.activeSelf);
        l.LateUpdate();
        return l;
    }
}
