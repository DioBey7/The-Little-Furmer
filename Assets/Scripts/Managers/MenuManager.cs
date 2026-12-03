using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;
using DG.Tweening;

public class MenuManager : MonoBehaviour
{
    public CanvasGroup mainMenuPanel;
    public CanvasGroup optionsPanel;
    [Tooltip("Optional full-screen dim shown behind the options panel.")]
    public CanvasGroup optionsBackdrop;
    public AudioMixer mainMixer;
    public Slider musicSlider;
    public Slider sfxSlider;
    public AudioSource bgmSource;

    private bool isGameActive = false;

    private void Awake()
    {
        DOTween.Init(true, true, LogBehaviour.ErrorsOnly);
    }

    private void Start()
    {
        Time.timeScale = 0f;

        if (mainMenuPanel != null)
        {
            mainMenuPanel.gameObject.SetActive(true);
            mainMenuPanel.alpha = 1f;
        }

        if (optionsPanel != null) optionsPanel.gameObject.SetActive(false);
        if (optionsBackdrop != null) optionsBackdrop.gameObject.SetActive(false);
        if (bgmSource != null && !bgmSource.isPlaying) bgmSource.Play();

        SetupAudioSliders();
        SetPlayerControl(false); // no walking from swipes behind the main menu
        ApplyMenuLayout();
        PlayMenuIntro();

        // Keep the farm visible behind the main menu but hide the in-game HUD until Play.
        if (hudGroup != null)
        {
            hudGroup.alpha = 0f;
            hudGroup.interactable = false;
            hudGroup.blocksRaycasts = false;
        }
    }

    [Tooltip("Optional CanvasGroup on the in-game HUD canvas; hidden while the main menu is up.")]
    public CanvasGroup hudGroup;

    [Tooltip("Optional orbiting camera shown behind the main menu.")]
    public MenuShowcase showcase;

    [Header("Main menu intro (optional)")]
    public RectTransform menuTitle;
    public RectTransform[] menuButtons;

    /// <summary>Horizontal anchor of the title and button column in landscape.</summary>
    public const float MenuColumnX = 0.69f;

    /// <summary>Size of the game title on the main menu (1 = as laid out in the scene).</summary>
    public const float TitleScale = 1.25f;

    /// <summary>
    /// One look for every main-menu button: same width, height and label size, stacked with the
    /// same gap, on a card that has the same margin on all four sides.
    /// </summary>
    public static void LayoutMenuButtons(RectTransform[] buttons)
    {
        if (buttons == null || buttons.Length == 0 || buttons[0] == null) return;
        const float W = 470f, H = 118f, Gap = 20f, Pad = 26f, Font = 52f;
        var column = (RectTransform)buttons[0].parent;
        var vlg = column.GetComponent<VerticalLayoutGroup>();
        if (vlg != null) { vlg.spacing = Gap; vlg.childAlignment = TextAnchor.MiddleCenter; }
        foreach (var b in buttons)
        {
            if (b == null) continue;
            b.sizeDelta = new Vector2(W, H);
            var le = b.GetComponent<LayoutElement>();
            if (le != null) { le.preferredWidth = W; le.preferredHeight = H; le.minHeight = H; }
            foreach (var t in b.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                t.enableAutoSizing = false; t.fontSize = Font; t.enableWordWrapping = false;
                t.alignment = TMPro.TextAlignmentOptions.Center;
            }
            var icon = b.Find("Icon") as RectTransform;
            if (icon != null) icon.sizeDelta = new Vector2(66f, 66f);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);

        if (column.Find("MenuCard") is RectTransform card)
        {
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var b in buttons)
            {
                if (b == null) continue;
                top = Mathf.Max(top, b.anchoredPosition.y + H * (1f - b.pivot.y));
                bottom = Mathf.Min(bottom, b.anchoredPosition.y - H * b.pivot.y);
            }
            card.anchoredPosition = new Vector2(card.anchoredPosition.x, (top + bottom) * 0.5f);
            card.sizeDelta = new Vector2(W + Pad * 2f, top - bottom + Pad * 2f);
        }
    }

    private void ApplyMenuLayout()
    {
        // The showcase camera keeps the farmer in the middle of the screen,
        // so the title sits above the farmer and the buttons below.
        // Landscape (itch.io): the farmer stands on the left third, the title and buttons form a
        // column on the right so nothing covers the character. Portrait keeps the centred stack.
        bool wide = Screen.width > Screen.height;
        float x = wide ? MenuColumnX : 0.5f;
        if (showcase != null) showcase.SideOffset = wide ? 1.45f : 0f;
        if (menuTitle != null)
        {
            menuTitle.anchorMin = menuTitle.anchorMax = new Vector2(x, wide ? 0.78f : 0.85f);
            menuTitle.anchoredPosition = Vector2.zero;
            menuTitle.localScale = Vector3.one * TitleScale;
        }
        if (menuButtons != null && menuButtons.Length > 0 && menuButtons[0] != null && menuButtons[0].parent is RectTransform column)
        {
            column.anchorMin = column.anchorMax = new Vector2(x, wide ? 0.34f : 0.24f);
            column.anchoredPosition = Vector2.zero;
            LayoutMenuButtons(menuButtons);
        }
    }

    private void PlayMenuIntro()
    {
        if (menuTitle != null)
        {
            Vector2 home = menuTitle.anchoredPosition;
            menuTitle.DOKill();
            menuTitle.anchoredPosition = home + new Vector2(0f, 260f);
            menuTitle.localScale = Vector3.one * (0.85f * TitleScale);
            DOTween.Sequence().SetUpdate(true).SetTarget(menuTitle)
                .Append(menuTitle.DOAnchorPos(home, 0.7f).SetEase(Ease.OutBounce))
                .Join(menuTitle.DOScale(TitleScale, 0.7f).SetEase(Ease.OutBack))
                .AppendCallback(() =>
                {
                    // Gentle idle bob so the menu doesn't feel frozen.
                    if (menuTitle != null)
                        menuTitle.DOAnchorPosY(home.y + 12f, 1.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
                });
        }

        if (menuButtons != null)
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                RectTransform b = menuButtons[i];
                if (b == null) continue;
                b.DOKill();
                b.localScale = Vector3.zero;
                b.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.45f + i * 0.12f).SetUpdate(true);
            }
        }
    }

    private void SetupAudioSliders()
    {
        float musicVol = PlayerPrefs.HasKey("MusicVol") ? PlayerPrefs.GetFloat("MusicVol") : 0.5f;
        if (musicSlider != null)
        {
            musicSlider.value = musicVol;
            SetMusicVolume(musicVol);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
        }

        float sfxVol = PlayerPrefs.HasKey("SFXVol") ? PlayerPrefs.GetFloat("SFXVol") : 1f;
        if (sfxSlider != null)
        {
            sfxSlider.value = sfxVol;
            SetSFXVolume(sfxVol);
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        }
    }

    public void PlayGame()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayUIClickSound();
            SoundManager.Instance.SwitchToGameMusic();
        }

        if (showcase != null) showcase.End();

        if (hudGroup != null)
        {
            hudGroup.DOKill();
            hudGroup.interactable = true;
            hudGroup.blocksRaycasts = true;
            hudGroup.DOFade(1f, 0.4f).SetDelay(0.2f).SetUpdate(true);
        }

        if (mainMenuPanel != null)
        {
            mainMenuPanel.DOFade(0f, 0.4f).SetUpdate(true).OnComplete(() =>
            {
                if (menuTitle != null) menuTitle.DOKill();
                mainMenuPanel.gameObject.SetActive(false);
                isGameActive = true;
                Time.timeScale = 1f;
                SetPlayerControl(true);
            });
        }
        else
        {
            isGameActive = true;
            Time.timeScale = 1f;
        }
    }

    public void ToggleInGameMenu()
    {
        if (!isGameActive) return;

        if (optionsPanel != null && optionsPanel.gameObject.activeSelf)
        {
            CloseOptions();
        }
        else
        {
            OpenOptions();
        }
    }

    public void OpenOptions()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();
        if (isGameActive) Time.timeScale = 0f;
        SetPlayerControl(false);
        SetMenuColumnVisible(false);

        if (optionsBackdrop != null)
        {
            optionsBackdrop.DOKill();
            optionsBackdrop.gameObject.SetActive(true);
            optionsBackdrop.alpha = 0f;
            optionsBackdrop.DOFade(1f, 0.25f).SetUpdate(true);
        }

        if (optionsPanel != null)
        {
            optionsPanel.DOKill();
            optionsPanel.transform.DOKill();
            optionsPanel.gameObject.SetActive(true);
            optionsPanel.alpha = 0f;
            optionsPanel.transform.localScale = Vector3.one * 0.8f;
            optionsPanel.DOFade(1f, 0.3f).SetUpdate(true);
            optionsPanel.transform.DOScale(Vector3.one, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        }
    }

    public void CloseOptions()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClickSound();

        if (optionsBackdrop != null)
        {
            optionsBackdrop.DOKill();
            optionsBackdrop.DOFade(0f, 0.2f).SetUpdate(true).OnComplete(() => optionsBackdrop.gameObject.SetActive(false));
        }

        if (optionsPanel != null)
        {
            optionsPanel.DOKill();
            optionsPanel.transform.DOKill();
            optionsPanel.DOFade(0f, 0.2f).SetUpdate(true);
            optionsPanel.transform.DOScale(Vector3.one * 0.8f, 0.2f).SetEase(Ease.InBack).SetUpdate(true).OnComplete(() =>
            {
                optionsPanel.gameObject.SetActive(false);
                SetMenuColumnVisible(true);
                if (isGameActive && (mainMenuPanel == null || !mainMenuPanel.gameObject.activeSelf))
                {
                    Time.timeScale = 1f;
                    SetPlayerControl(true);
                }
            });
        }
    }

    // Turns the player's touch/mouse steering on or off (menus open on top of the game).
    private void SetPlayerControl(bool enabled)
    {
        Character player = FindObjectOfType<Character>();
        if (player == null) return;
        player.enabled = enabled;
        UnityEngine.AI.NavMeshAgent agent = player.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (!enabled && agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.velocity = Vector3.zero;
        Animator anim = player.GetComponent<Animator>();
        if (!enabled && anim != null) anim.SetBool("IsMoving", false);
    }

    // The main menu buttons sit under the options card; hide them while it is open.
    private void SetMenuColumnVisible(bool visible)
    {
        if (menuButtons == null || menuButtons.Length == 0 || menuButtons[0] == null) return;
        Transform column = menuButtons[0].parent;
        if (column != null) column.gameObject.SetActive(visible);
        // The settings card sits where the title would show through behind it.
        if (menuTitle != null) menuTitle.gameObject.SetActive(visible);
    }

    private void SetMusicVolume(float sliderValue)
    {
        if (mainMixer != null)
        {
            float clampedValue = Mathf.Clamp(sliderValue, 0.0001f, 1f);
            mainMixer.SetFloat("Music", Mathf.Log10(clampedValue) * 20);
            PlayerPrefs.SetFloat("MusicVol", sliderValue);
        }
    }

    private void SetSFXVolume(float sliderValue)
    {
        if (mainMixer != null)
        {
            float clampedValue = Mathf.Clamp(sliderValue, 0.0001f, 1f);
            mainMixer.SetFloat("SFX", Mathf.Log10(clampedValue) * 20);
            PlayerPrefs.SetFloat("SFXVol", sliderValue);
        }
    }
}
