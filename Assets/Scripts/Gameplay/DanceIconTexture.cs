using UnityEngine;

namespace Dance.Gameplay
{
    public static class DanceIconTexture
    {
        public static Texture2D CreatePause()
        {
            return Create((x, y) =>
                (x >= 13 && x <= 17 && y >= 11 && y <= 36) ||
                (x >= 30 && x <= 34 && y >= 11 && y <= 36));
        }

        public static Texture2D CreatePlay()
        {
            return Create((x, y) =>
                x >= 16 && x <= 35 &&
                y >= 10 && y <= 37 &&
                y >= 1.45f * (x - 16) + 10 &&
                y <= -1.45f * (x - 16) + 37);
        }

        public static Texture2D CreateRotate()
        {
            const float centerX = 24.0f;
            const float centerY = 24.0f;
            const float radius = 15.0f;

            return Create((x, y) =>
            {
                float dx = x - centerX;
                float dy = y - centerY;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

                if (angle < 0.0f) angle += 360.0f;

                bool arc = Mathf.Abs(distance - radius) <= 2.0f &&
                           angle >= 35.0f && angle <= 325.0f;
                bool arrow = x >= 29 && x <= 39 && y >= 7 && y <= 21 &&
                             y >= -0.7f * (x - 29) + 9 &&
                             y <= 1.8f * (x - 29) + 5;
                return arc || arrow;
            });
        }

        public static Texture2D CreateExit()
        {
            return Create((x, y) =>
                (Mathf.Abs(y - x) <= 2.2f && x >= 12 && x <= 35 && y >= 12 && y <= 35) ||
                (Mathf.Abs(y - (47 - x)) <= 2.2f && x >= 12 && x <= 35 && y >= 12 && y <= 35));
        }

        private static Texture2D Create(System.Func<int, int, bool> pixel)
        {
            const int size = 48;
            Color accent = new Color(0.20f, 0.88f, 0.78f, 1.0f);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixel(x, y) ? accent : Color.clear;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.DontSave;
            return texture;
        }
    }
}
