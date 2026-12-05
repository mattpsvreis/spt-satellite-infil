using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace dark.SatelliteInfil.UI;

public class ClickTrigger : MonoBehaviour, IPointerClickHandler
{
    private Action<PointerEventData> _click;

    public void Init(Action<PointerEventData> click) => _click = click;

    public void OnPointerClick(PointerEventData eventData) => _click?.Invoke(eventData);
}
