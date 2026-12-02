using TMPro;
using UnityEngine;

/// <summary>
/// The "cozy farm board game" look in one place (Lilita One, cream panels, wood title bars,
/// chunky buttons, flat icons) so runtime-built screens match the hand-made HUD.
/// Lives in Resources so the progression UI can be created without scene references.
/// </summary>
[CreateAssetMenu(fileName = "LF_UiSkin", menuName = "LittleFurmer/UI Skin")]
public class UiSkin : ScriptableObject
{
    public TMP_FontAsset font;
    public Material outlineMaterial;

    [Header("Panels")]
    public Sprite panel;
    public Sprite panelInner;
    public Sprite titleBar;
    public Sprite barBackground;
    public Sprite barFill;

    [Header("Buttons")]
    public Sprite buttonGreen;
    public Sprite buttonYellow;
    public Sprite buttonRed;
    public Sprite buttonGray;
    public Sprite buttonBlue;
    public Sprite buttonGreenSquare;
    public Sprite buttonRedSquare;
    public Sprite buttonBlueSquare;
    public Sprite buttonYellowSquare;

    [Header("Pressed buttons (same order)")]
    public Sprite buttonGreenPressed;
    public Sprite buttonYellowPressed;
    public Sprite buttonRedPressed;
    public Sprite buttonGrayPressed;
    public Sprite buttonBluePressed;
    public Sprite buttonGreenSquarePressed;
    public Sprite buttonRedSquarePressed;
    public Sprite buttonBlueSquarePressed;
    public Sprite buttonYellowSquarePressed;

    [Header("Icons")]
    public Sprite iconTrophy;
    public Sprite iconHammer;
    public Sprite iconLand;
    public Sprite iconHome;
    public Sprite iconRotate;
    public Sprite iconCheck;
    public Sprite iconCross;
    public Sprite iconMove;
    public Sprite iconCoin;
    public Sprite iconStar;
    public Sprite iconLock;
    public Sprite iconGift;
    public Sprite iconPlay;
    public Sprite iconSprout;
    public Sprite iconCrate;
    public Sprite iconShop;
    public Sprite iconUpgrade;
    public Sprite iconTree;
    public Sprite iconBarrel;
    public Sprite iconSmile;
    public Sprite iconMeh;
    public Sprite iconSad;
    public Sprite iconBench;
    public Sprite iconBadge;
    public Sprite iconFlyer;
    public Sprite iconSamples;
    public Sprite iconTreat;
    public Sprite iconMusic;
    public Sprite iconPerk;
    public Texture cashIcon;
    public Sprite iconCash;

    [Header("Sounds (played through the SFX mixer)")]
    public AudioClip sfxOpen;       // panel / build mode opens
    public AudioClip sfxClose;
    public AudioClip sfxTab;        // tabs, cards, selecting
    public AudioClip sfxPlace;      // something is built or moved
    public AudioClip sfxRotate;
    public AudioClip sfxRemove;     // removed, money back
    public AudioClip sfxInvalid;    // does not fit / not enough cash
    public AudioClip sfxClaim;      // challenge reward
    public AudioClip sfxChallenge;  // challenge completed
    public AudioClip sfxUnlock;     // Level 4 unlocked / entered
    public AudioClip sfxLand;       // land bought
    public AudioClip sfxSparkle;    // shine after something is built
    public AudioClip sfxTick;       // light tick: hover, tabs, cards

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (clip != null && SoundManager.Instance != null) SoundManager.Instance.PlaySFX(clip, volume);
    }

    public static readonly Color Cream = new Color32(255, 240, 214, 255);
    public static readonly Color Brown = new Color32(90, 56, 32, 255);
    public static readonly Color DarkBrown = new Color32(58, 34, 18, 255);
    public static readonly Color Gold = new Color32(255, 201, 60, 255);
    public static readonly Color Leaf = new Color32(126, 195, 0, 255);
    public static readonly Color Muted = new Color32(150, 116, 84, 255);

    public Sprite PressedFor(Sprite normal)
    {
        if (normal == null) return null;
        if (normal == buttonGreen) return buttonGreenPressed;
        if (normal == buttonYellow) return buttonYellowPressed;
        if (normal == buttonRed) return buttonRedPressed;
        if (normal == buttonGray) return buttonGrayPressed;
        if (normal == buttonBlue) return buttonBluePressed;
        if (normal == buttonGreenSquare) return buttonGreenSquarePressed;
        if (normal == buttonRedSquare) return buttonRedSquarePressed;
        if (normal == buttonBlueSquare) return buttonBlueSquarePressed;
        if (normal == buttonYellowSquare) return buttonYellowSquarePressed;
        return null;
    }

    private static UiSkin cached;
    public static UiSkin Get()
    {
        if (cached == null) cached = Resources.Load<UiSkin>("LF_UiSkin");
        return cached;
    }
}
