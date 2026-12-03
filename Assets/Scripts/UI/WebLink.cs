using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Links that leave the game. The game ships as a free WebGL build on itch.io (no ads, no in-app
/// purchases), so "support" means the itch.io page, where players can tip any amount.
/// </summary>
public static class GameLinks
{
    /// <summary>
    /// Where TIP ON ITCH.IO / SUPPORT lead: Beyza's itch.io page (the game is set to Donate there).
    /// While it is empty the Support buttons stay hidden, so a build never shows a dead link.
    /// </summary>
    public static string ItchPage = "https://diobey7.itch.io/thelittlefurmer";

    public static bool HasItchPage => !string.IsNullOrEmpty(ItchPage) && ItchPage.StartsWith("https://");
}

/// <summary>
/// Opens a URL in a new browser tab from a button. Browsers only allow new tabs from inside a real
/// click, and Unity runs button clicks a frame later, outside that click. So on WebGL the press
/// (pointer down) arms a one-shot listener in the page and the release opens the tab inside the
/// browser's own click. Elsewhere it is a plain Application.OpenURL on click.
/// </summary>
[RequireComponent(typeof(Button))]
public class WebLink : MonoBehaviour, IPointerDownHandler
{
    public string url;
    public System.Action Opened;

#if UNITY_WEBGL && !UNITY_EDITOR
    private bool armed;
    [DllImport("__Internal")] private static extern void LF_OpenUrlOnRelease(string url);
    [DllImport("__Internal")] private static extern int LF_OpenUrlFallback();
#endif

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!string.IsNullOrEmpty(url) && GetComponent<Button>().interactable) { LF_OpenUrlOnRelease(url); armed = true; }
#endif
    }

    private void OnClick()
    {
        if (string.IsNullOrEmpty(url)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        // Usually the page already opened the tab on release. If the press was too quick for the
        // listener (or came from the keyboard), try directly.
        if (armed) LF_OpenUrlFallback();
        else Application.OpenURL(url);
        armed = false;
#else
        Application.OpenURL(url);
#endif
        Opened?.Invoke();
    }
}
