using UnityEngine;
using UnityEngine.UI;

/// <summary>Small UI pieces shared by the cutscenes and the tutorial.</summary>
public static class StoryUi
{
    private static readonly Color Wood = new Color32(90, 56, 32, 255);
    private static readonly Color Plate = new Color32(255, 236, 190, 255);
    private static readonly Color PlateLow = new Color32(196, 226, 140, 255);

    /// <summary>
    /// Grandpa's round portrait badge: wood rim, gold ring, a sunny cream plate with grass at the
    /// bottom, and his head peeking over it. Returns the badge root (pivot centre, size x size).
    /// The returned "Face" child can be animated for talking.
    /// </summary>
    public static RectTransform Medallion(Transform parent, float size, out RectTransform face)
    {
        StoryAssets a = StoryAssets.Get();
        RectTransform root = NewRect("GrandpaBadge", parent);
        root.sizeDelta = new Vector2(size, size);

        Image shadow = Img(root, "Shadow", a != null ? a.disc : null, new Color(0.16f, 0.09f, 0.04f, 0.35f));
        Fill(shadow.rectTransform, 1f, new Vector2(0f, -size * 0.035f));
        Image rim = Img(root, "Rim", a != null ? a.disc : null, Wood);
        Fill(rim.rectTransform, 1f, Vector2.zero);
        Image gold = Img(root, "Gold", a != null ? a.ring : null, UiSkin.Gold);
        Fill(gold.rectTransform, 0.9f, Vector2.zero);

        Image plate = Img(root, "Plate", a != null ? a.disc : null, Plate);
        Fill(plate.rectTransform, 0.8f, Vector2.zero);
        plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        Image grass = Img(plate.rectTransform, "Grass", a != null ? a.disc : null, PlateLow);
        grass.rectTransform.anchorMin = grass.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        grass.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        grass.rectTransform.sizeDelta = new Vector2(size * 1.4f, size * 0.7f);
        grass.rectTransform.anchoredPosition = new Vector2(0f, -size * 0.12f);

        Image portrait = Img(plate.rectTransform, "Face", a != null ? a.portrait : null, Color.white);
        portrait.preserveAspect = true;
        face = portrait.rectTransform;
        face.anchorMin = face.anchorMax = new Vector2(0.5f, 0.5f);
        face.pivot = new Vector2(0.5f, 0.15f);
        face.sizeDelta = new Vector2(size * 0.98f, size * 0.98f);
        face.anchoredPosition = new Vector2(0f, -size * 0.45f);
        return root;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Fill(RectTransform rt, float scale, Vector2 offset)
    {
        rt.anchorMin = new Vector2(0.5f - scale * 0.5f, 0.5f - scale * 0.5f);
        rt.anchorMax = new Vector2(0.5f + scale * 0.5f, 0.5f + scale * 0.5f);
        rt.offsetMin = offset;
        rt.offsetMax = offset;
    }
}
