using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Rendering
{
    public static class WormPalette
    {
        public const int Variants = 32;
        public const int BodySteps = 8;

        private const float HeadBrightness = 1.12f;
        private const float TailBrightness = 0.7f;

        public static Texture2D Create(WormSwarmSettings settings)
        {
            Texture2D texture = new(Variants, BodySteps, TextureFormat.RGBA32, false, false)
            {
                name = "WormSwarmPalette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            Color[] palette = settings.palette != null && settings.palette.Length > 0
                ? settings.palette
                : new[] { new Color(0.3f, 0.05f, 0.07f) };
            System.Random random = new(settings.seed);
            Color[] pixels = new Color[Variants * BodySteps];

            for (int x = 0; x < Variants; x++)
            {
                Color baseColor = palette[x % palette.Length];
                float brightness = 1f + ((float)random.NextDouble() * 2f - 1f) * settings.colorVariation;

                for (int y = 0; y < BodySteps; y++)
                {
                    float along = y / (BodySteps - 1f);
                    float gradient = Mathf.Lerp(HeadBrightness, TailBrightness, along);
                    Color color = baseColor * (brightness * gradient);
                    color.a = 1f;
                    pixels[y * Variants + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
