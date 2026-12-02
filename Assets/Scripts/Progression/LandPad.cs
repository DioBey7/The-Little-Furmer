using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "For sale" pad on the edge of the Free Farm. Standing on it fills the ring, then pays for
/// the plot next to it bit by bit, the same way locked areas work in the story levels.
/// Stepping off before it is paid gives the money back.
/// </summary>
public class LandPad : MonoBehaviour, IInteractableArea
{
    public TMP_Text costText;
    public TMP_Text nameText;
    public Image fillImage;
    public Transform lockIcon;

    private int col, row, price, paid;
    private float fillTime, tickTimer, flashUntil;
    private bool filling = true, done;
    private const float FillDuration = 0.8f;
    private const float TickInterval = 0.04f;

    public void Setup(int c, int r, int cost)
    {
        col = c; row = r; price = cost; paid = 0;
        if (nameText != null) nameText.text = "<color=#FFEB3B>BUY</color> LAND"; // one line: the name plate is sized for one
        Refresh();
        if (fillImage != null) fillImage.fillAmount = 0f;
        if (lockIcon != null)
        {
            lockIcon.DOKill();
            lockIcon.DOLocalMoveY(lockIcon.localPosition.y + 6f, 1.1f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
    }

    private void OnDestroy()
    {
        if (lockIcon != null) lockIcon.DOKill();
        transform.DOKill();
    }

    private void Refresh()
    {
        if (costText == null || Time.unscaledTime < flashUntil) return;
        costText.color = Color.white;
        costText.text = "$" + UiManager.FormatMoney(price - paid);
    }

    public void OnPlayerEnter(ItemCollecting player)
    {
        filling = true; fillTime = 0f; tickTimer = 0f;
        transform.DOKill(true);
        transform.DOScale(transform.localScale * 1.08f, 0.15f).SetLoops(2, LoopType.Yoyo);
    }

    public void OnPlayerExit(ItemCollecting player)
    {
        if (done) return;
        if (paid > 0 && UiManager.Instance != null) UiManager.Instance.AddCash(paid);
        paid = 0;
        filling = true; fillTime = 0f;
        if (fillImage != null) fillImage.fillAmount = 0f;
        Refresh();
    }

    public void ProcessInteraction(float deltaTime, ItemCollecting player)
    {
        if (done || UiManager.Instance == null) return;

        if (filling)
        {
            fillTime += deltaTime;
            if (fillImage != null) fillImage.fillAmount = Mathf.Clamp01(fillTime / FillDuration);
            if (fillTime < FillDuration) return;
            filling = false;
            if (UiManager.Instance.CurrentCash <= 0) Flash();
            return;
        }

        tickTimer += deltaTime;
        if (tickTimer < TickInterval) return;
        tickTimer = 0f;

        int cash = UiManager.Instance.CurrentCash;
        if (cash <= 0) { if (Time.unscaledTime > flashUntil) Flash(); return; }

        int step = Mathf.Min(price - paid, Mathf.Min(cash, Mathf.Max(25, Mathf.CeilToInt(price / 25f))));
        UiManager.Instance.SpendCash(step);
        paid += step;
        if (lockIcon != null) lockIcon.DOPunchScale(Vector3.one * 0.12f, 0.1f);
        Refresh();

        if (paid >= price)
        {
            done = true;
            UiSkin.Play(UiSkin.Get() != null ? UiSkin.Get().sfxLand : null);
            if (FreeFarmManager.Instance != null) FreeFarmManager.Instance.BuyLand(col, row);
        }
    }

    private void Flash()
    {
        if (costText == null) return;
        flashUntil = Time.unscaledTime + 1f;
        costText.color = new Color(1f, 0.35f, 0.3f);
        costText.text = "<size=65%>NOT ENOUGH CASH</size>";
        costText.transform.DOKill(true);
        costText.transform.DOPunchScale(Vector3.one * 0.25f, 0.3f, 5, 1f);
        DOVirtual.DelayedCall(1.05f, Refresh);
    }
}
