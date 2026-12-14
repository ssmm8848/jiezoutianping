using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    public string songSelectSceneName = "SongSelectScene";
    public GameObject settingsPanel;

    private void Start()
    {
        CloseSettings();
        ApplyMainMenuStyle();
    }

    private void ApplyMainMenuStyle()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            return;
        }

        Transform background = RhythmUITheme.FindDeep(canvas.transform, "Background");
        RhythmUITheme.ApplyBackdrop(
            background != null ? background.GetComponent<Image>() : null,
            "GameplayPanorama",
            new Color32(150, 166, 192, 255)
        );

        Transform glow = RhythmUITheme.FindDeep(canvas.transform, "GlowCircle");
        Image glowImage = glow != null ? glow.GetComponent<Image>() : null;
        if (glowImage != null)
        {
            glowImage.color = new Color32(12, 173, 197, 34);
        }

        StyleMenuButton(canvas.transform, "StartButton", RhythmUITheme.Primary, new Color32(4, 26, 39, 255));
        StyleMenuButton(canvas.transform, "SettingsButton", RhythmUITheme.PanelRaised, RhythmUITheme.Text);
        StyleMenuButton(canvas.transform, "QuitButton", new Color32(82, 40, 55, 255), RhythmUITheme.Text);

        TMP_Text title = FindMenuText("TitleText");
        RhythmUITheme.StyleText(title, 70f, RhythmUITheme.Text, true);
        if (title != null)
        {
            title.characterSpacing = 2.5f;
        }

        TMP_Text subtitle = FindMenuText("SubtitleText");
        RhythmUITheme.StyleText(subtitle, 24f, new Color32(176, 205, 226, 255));
        RhythmUITheme.StyleText(FindMenuText("VersionText"), 14f, RhythmUITheme.MutedText);
    }

    private void StyleMenuButton(Transform root, string objectName, Color color, Color labelColor)
    {
        Transform buttonTransform = RhythmUITheme.FindDeep(root, objectName);
        Button button = buttonTransform != null ? buttonTransform.GetComponent<Button>() : null;
        RhythmUITheme.StyleButton(button, color, labelColor);

        if (button != null)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            RhythmUITheme.StyleText(label, 29f, labelColor, true);
            if (label != null)
            {
                label.alignment = TextAlignmentOptions.Center;
            }

            RectTransform rect = button.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 330f), 74f);
            }
        }
    }

    private Transform FindMenuObject(string objectName)
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        return canvas != null ? RhythmUITheme.FindDeep(canvas.transform, objectName) : null;
    }

    private TMP_Text FindMenuText(string objectName)
    {
        Transform target = FindMenuObject(objectName);
        return target != null ? target.GetComponent<TMP_Text>() : null;
    }

    public void StartGame() => SceneManager.LoadScene(songSelectSceneName);

    public void OpenSettings() => SceneManager.LoadScene("SettingsScene");

    public void CloseSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
