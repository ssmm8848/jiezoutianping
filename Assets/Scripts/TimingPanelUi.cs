using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal static class TimingPanelUi
{
    internal static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size, params Type[] components)
    {
        var types = new Type[components.Length + 2];
        types[0] = typeof(RectTransform);
        types[1] = typeof(CanvasRenderer);
        Array.Copy(components, 0, types, 2, components.Length);
        var obj = new GameObject(name, types);
        obj.layer = parent.gameObject.layer;
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    internal static TMP_Text Label(Transform parent, string name, string value, Vector2 position, Vector2 size,
        TMP_FontAsset font, float fontSize, Color color, bool bold = false)
    {
        RectTransform rect = Rect(parent, name, position, size, typeof(TextMeshProUGUI));
        TMP_Text label = rect.GetComponent<TMP_Text>();
        if (font != null)
            label.font = font;
        label.text = value;
        label.alignment = TextAlignmentOptions.Center;
        RhythmUITheme.StyleText(label, fontSize, color, bold);
        return label;
    }

    internal static Image ImageAt(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        Image image = Rect(parent, name, position, size, typeof(Image)).GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static Button ButtonAt(Transform parent, string title, Vector2 position, Vector2 size, TMP_FontAsset font,
        UnityAction action, bool primary = false)
    {
        RectTransform rect = Rect(parent, title, position, size, typeof(Image), typeof(Button));
        Label(rect, "Label", title, Vector2.zero, size - new Vector2(12f, 6f), font, 19f, RhythmUITheme.Text, true);
        Button button = rect.GetComponent<Button>();
        RhythmUITheme.StyleButton(button, primary ? RhythmUITheme.Primary : RhythmUITheme.PanelRaised,
            primary ? RhythmUITheme.Ink : RhythmUITheme.Text);
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(action);
        return button;
    }
}
