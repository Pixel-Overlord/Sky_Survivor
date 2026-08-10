using UnityEngine;

/*
 * The rock texture, generated rather than imported.
 *
 * Two maps built once at start up from Mathf.PerlinNoise: a mottled greyscale
 * for the albedo and a normal map derived from its gradient. The normal map is
 * what actually does the work - a tunnel mesh this coarse is all flat facets,
 * and it is the per pixel bumps that make them read as stone.
 *
 * Nothing here ships as an asset, which is the point: no downloads, no licences,
 * and the build stays small.
 */
public static class CaveTextures
{
    private const int Size = 256;

    private static Texture2D albedo;
    private static Texture2D normal;

    public static Texture2D Albedo
    {
        get
        {
            if (albedo == null)
                Generate();

            return albedo;
        }
    }

    public static Texture2D Normal
    {
        get
        {
            if (normal == null)
                Generate();

            return normal;
        }
    }

    private static void Generate()
    {
        float[] height = new float[Size * Size];

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
                height[y * Size + x] = Fbm(x, y);
        }

        albedo = Create("Cave Rock Albedo", TextureFormat.RGB24, true);
        normal = Create("Cave Rock Normal", TextureFormat.RGBA32, false);

        Color[] albedoPixels = new Color[Size * Size];
        Color[] normalPixels = new Color[Size * Size];

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;

                // Pushed towards the dark end: rock is not a mid grey, and a
                // shader tint can only ever lighten what it is given.
                float shade = Mathf.Lerp(0.25f, 1f, height[i] * height[i]);
                albedoPixels[i] = new Color(shade, shade, shade, 1f);

                // Central differences on the height field give the slope, which
                // is all a tangent space normal map is.
                float dx = height[Wrap(x + 1, y)] - height[Wrap(x - 1, y)];
                float dy = height[Wrap(x, y + 1)] - height[Wrap(x, y - 1)];

                Vector3 n = new Vector3(-dx * 8f, -dy * 8f, 1f).normalized;

                // UnpackScaleNormal multiplies red by alpha before decoding, so
                // alpha has to be 1 for an uncompressed map written straight
                // into red and green. Blue is ignored - the shader rebuilds z.
                normalPixels[i] = new Color(
                    n.x * 0.5f + 0.5f,
                    n.y * 0.5f + 0.5f,
                    n.z * 0.5f + 0.5f,
                    1f);
            }
        }

        albedo.SetPixels(albedoPixels);
        albedo.Apply(true, true);

        normal.SetPixels(normalPixels);
        normal.Apply(true, true);
    }

    // Four octaves, each twice as fine and half as strong as the last.
    private static float Fbm(int x, int y)
    {
        float value = 0f;
        float amplitude = 0.5f;
        float frequency = 4f;

        for (int octave = 0; octave < 4; octave++)
        {
            value += amplitude * Mathf.PerlinNoise(
                x / (float)Size * frequency,
                y / (float)Size * frequency);

            amplitude *= 0.5f;
            frequency *= 2f;
        }

        return Mathf.Clamp01(value);
    }

    private static int Wrap(int x, int y)
    {
        return ((y + Size) % Size) * Size + ((x + Size) % Size);
    }

    private static Texture2D Create(string textureName, TextureFormat format, bool srgb)
    {
        Texture2D texture = new Texture2D(Size, Size, format, true, !srgb)
        {
            name = textureName,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4
        };

        return texture;
    }
}
