using UnityEngine;

internal sealed class FrameRateDisplay : MonoBehaviour
{
    private float elapsed;
    private int frames;
    private string value = "FPS  --";
    private GUIStyle style;

    private void Update()
    {
        if (!GamePreferences.ShowFps)
            return;

        frames++;
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < 0.35f)
            return;
        value = $"FPS  {Mathf.RoundToInt(frames / elapsed)}";
        frames = 0;
        elapsed = 0f;
    }

    private void OnGUI()
    {
        if (!GamePreferences.ShowFps || Event.current.type != EventType.Repaint)
            return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };
        }
        GUI.depth = -20;
        GUI.Box(new Rect(Screen.width - 104f, Screen.height - 37f, 90f, 24f), value, style);
    }
}
