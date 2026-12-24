using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;

namespace dark.SatelliteInfil.UI;

static class UiHelpers
{
    public static GameObject Create(GameObject parent, string name)
    {
        var go = new GameObject(name, Il2CppType.Of<RectTransform>());
        go.layer = parent.layer;
        go.transform.SetParent(parent.transform, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = Vector2.zero;
        return go;
    }

    public static RectTransform GetRectTransform(this GameObject gameObject) =>
        (RectTransform)gameObject.transform;

    public static RectTransform GetRectTransform(this Component component) =>
        (RectTransform)component.transform;

    public static void Outline(TextMeshProUGUI text)
    {
        text.outlineWidth = 0.2f;
        text.outlineColor = Color.black;
    }
}
