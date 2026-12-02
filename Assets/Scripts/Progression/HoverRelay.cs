using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Forwards mouse hover enter/exit of a UI element (used for the perk info tooltip).</summary>
public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action Enter;
    public Action Exit;

    public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
    public void OnPointerExit(PointerEventData eventData) => Exit?.Invoke();
    private void OnDisable() => Exit?.Invoke();
}
