using UnityEngine;
using UnityEngine.UI;

// Small runtime UI helper: the project uses legacy uGUI Text (no TMP dependency),
// so every panel (shop, pause, victory) shares the same look.
public static class UIBuilder
{
    public static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.09f, 0.94f);
    public static readonly Color CardColor = new Color(0.13f, 0.14f, 0.17f, 0.98f);
    public static readonly Color GoldColor = new Color(1f, 0.84f, 0.32f, 1f);
    public static readonly Color TextColor = new Color(0.94f, 0.94f, 0.96f, 1f);
    public static readonly Color MutedColor = new Color(0.70f, 0.72f, 0.78f, 1f);
    public static readonly Color ButtonColor = new Color(0.22f, 0.24f, 0.30f, 1f);
    public static readonly Color ButtonDisabled = new Color(0.16f, 0.17f, 0.20f, 1f);
    public static readonly Color AccentColor = new Color(0.55f, 0.24f, 0.20f, 1f);

    static Font font;

    public static Font Font
    {
        get
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    public static RectTransform CreatePanel(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent != null ? parent.gameObject.layer : 0;
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return rt;
    }

    public static RectTransform CreateBox(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent != null ? parent.gameObject.layer : 0;
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Image img = go.GetComponent<Image>();
        img.color = color;
        return rt;
    }

    public static Text CreateText(Transform parent, string name, string content, int size, TextAnchor anchor, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.layer = parent != null ? parent.gameObject.layer : 0;
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Text text = go.GetComponent<Text>();
        text.font = Font;
        text.text = content;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    public static RectTransform CreateTextRect(Transform parent, string name, string content, int size, TextAnchor anchor, Color color)
    {
        Text text = CreateText(parent, name, content, size, anchor, color);
        return text.rectTransform;
    }

    public static Button CreateButton(Transform parent, string name, string label, Vector2 size, Color baseColor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = parent != null ? parent.gameObject.layer : 0;
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.color = baseColor;
        img.raycastTarget = true;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = img;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        button.colors = colors;

        Text text = CreateText(go.transform, "Label", label, 24, TextAnchor.MiddleCenter, TextColor);
        text.rectTransform.offsetMin = new Vector2(8f, 4f);
        text.rectTransform.offsetMax = new Vector2(-8f, -4f);

        return button;
    }

    public static GameObject EnsureEventSystem()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null) return UnityEngine.EventSystems.EventSystem.current.gameObject;

        var existing = Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
        if (existing != null) return existing.gameObject;

        GameObject go = new GameObject("EventSystem",
            typeof(UnityEngine.EventSystems.EventSystem),
            typeof(UnityEngine.EventSystems.StandaloneInputModule));
        return go;
    }
}
