using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Tiny helpers to build skinned uGUI from code (keeps the scene file untouched).</summary>
public static class UiKit
{
    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(this RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool sliced = true, bool raycast = false)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sliced && sprite.border != Vector4.zero)
        {
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.5f;
        }
        else img.preserveAspect = !sliced;
        return img;
    }

    public static TMP_Text Text(Transform parent, string name, string text, float size, Color color, bool outline = false,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        UiSkin skin = UiSkin.Get();
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (skin != null && skin.font != null)
        {
            t.font = skin.font;
            t.fontSharedMaterial = outline && skin.outlineMaterial != null ? skin.outlineMaterial : skin.font.material;
        }
        t.text = text;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Max(10f, size * 0.8f);
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = true;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
        return t;
    }

    public static Button Button(Transform parent, string name, Sprite sprite, Vector2 size, string label, float fontSize,
        Sprite icon, UnityAction onClick)
    {
        UiSkin skin = UiSkin.Get();
        Image img = Image(parent, name, sprite, Color.white, true, true);
        img.rectTransform.sizeDelta = size;
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        Sprite pressed = skin != null ? skin.PressedFor(sprite) : null;
        if (pressed != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            var ss = new SpriteState { pressedSprite = pressed, selectedSprite = sprite, highlightedSprite = sprite, disabledSprite = sprite };
            btn.spriteState = ss;
        }
        else
        {
            btn.transition = Selectable.Transition.ColorTint;
        }
        var nav = new Navigation { mode = Navigation.Mode.None };
        btn.navigation = nav;
        // The button woke up under a non-interactable HUD group (main menu) and got the
        // half-transparent "disabled" tint before switching to sprite swap: clear it.
        img.canvasRenderer.SetColor(Color.white);

        float pad = size.y * 0.12f;
        bool hasLabel = !string.IsNullOrEmpty(label);
        Image ic = null;
        if (icon != null)
        {
            float s = hasLabel ? size.y * 0.58f : size.y * 0.66f;
            ic = Image(img.transform, "Icon", icon, Color.white, false);
            if (hasLabel) ic.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(pad + 6f, size.y * 0.05f), new Vector2(s, s));
            else ic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, size.y * 0.05f), new Vector2(s, s));
        }
        if (hasLabel)
        {
            TMP_Text t = Text(img.transform, "Label", label, fontSize, UiSkin.Cream, true);
            t.enableWordWrapping = false; // one line; long labels shrink a little instead of wrapping
            float left = icon != null ? pad + size.y * 0.58f + 10f : pad;
            t.rectTransform.Stretch(left, pad, pad * 0.6f, pad * 1.1f);
            // Icon + text are centered together on the button face instead of icon-left / text-right.
            if (ic != null) ButtonContentLayout.Attach(img.rectTransform, ic.rectTransform, t, pad + 4f);
        }

        if (onClick != null) btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(() => { if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound(); });
        btn.gameObject.AddComponent<PressFeedback>();
        return btn;
    }

    public static void SetLabel(Button b, string text)
    {
        Transform l = b.transform.Find("Label");
        if (l != null && l.TryGetComponent(out TMP_Text t)) t.text = text;
    }

    public static void SetSprite(Button b, Sprite sprite)
    {
        UiSkin skin = UiSkin.Get();
        var img = (Image)b.targetGraphic;
        if (img.sprite == sprite) return;
        img.sprite = sprite;
        Sprite pressed = skin != null ? skin.PressedFor(sprite) : null;
        if (pressed != null)
        {
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { pressedSprite = pressed, selectedSprite = sprite, highlightedSprite = sprite, disabledSprite = sprite };
        }
        img.canvasRenderer.SetColor(Color.white);
    }
}
