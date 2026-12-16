using System;
using UnityEngine.EventSystems;

public sealed class PointerClickRelay : UnityEngine.MonoBehaviour, IPointerClickHandler
{
    public Action Clicked;

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke();
    }
}
