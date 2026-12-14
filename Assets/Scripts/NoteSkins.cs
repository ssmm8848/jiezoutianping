using UnityEngine;

internal static class NoteSkins
{
    private const string Key = "GB_NoteSkin";
    internal static readonly string[] Names = { "光栅", "棱晶", "双翼", "能量环" };
    private static readonly Sprite[] Sprites = new Sprite[Names.Length];
    internal static int Selected
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Names.Length - 1);
        set
        {
            PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, Names.Length - 1));
            PlayerPrefs.Save();
        }
    }

    internal static Sprite SpriteFor(int skin)
    {
        if (Sprites[skin] != null)
            return Sprites[skin];

        const int width = 128;
        const int height = 64;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "Gravity Beat " + Names[skin],
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width * 2f - 1f;
                float v = (y + 0.5f) / height * 2f - 1f;
                float d = Shape(skin, u, v);
                float alpha = Mathf.Clamp01(0.5f - d * 31f);
                float rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-d * 13f));
                float shine = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.55f, 0.55f, v));
                float ridge = 1f - Mathf.Clamp01(Mathf.Abs(v - 0.11f) * 15f);
                float brightness = Mathf.Clamp01(0.46f + shine * 0.35f + rim * 0.38f + ridge * 0.16f);
                pixels[y * width + x] = new Color(brightness, brightness, brightness, alpha);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height),
            new Vector2(0.5f, 0.5f), width, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        Sprites[skin] = sprite;
        return sprite;
    }

    private static float Shape(int skin, float x, float y)
    {
        float u = Mathf.Abs(x);
        float v = Mathf.Abs(y);
        switch (skin)
        {
            case 1: // Faceted diamond
                return Mathf.Max(u * 0.95f + v * 0.77f - 0.87f, v - 0.77f);
            case 2: // Two swept wings linked by a thin bridge
                float wing = Mathf.Max(u + Mathf.Abs(y - u * 0.42f) * 0.72f - 0.94f,
                    Mathf.Max(0.11f - u, Mathf.Abs(y - u * 0.42f) - 0.43f));
                return Mathf.Min(wing, Mathf.Max(u - 0.32f, v - 0.115f));
            case 3: // Open luminous ring
                float ring = Mathf.Sqrt(x * x + y * y * 1.28f);
                return Mathf.Abs(ring - 0.74f) - 0.15f;
            default: // Bevels at both ends of the bar
                return Mathf.Max(Mathf.Max(u - 0.94f, v - 0.60f), u + v * 0.42f - 1.04f);
        }
    }
}
