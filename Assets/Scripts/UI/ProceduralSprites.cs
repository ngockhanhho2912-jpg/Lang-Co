using UnityEngine;

namespace LangCo.UI
{
    /// <summary>Tạo texture/sprite bằng code (quầng sáng, chấm tròn, sương) để không cần thêm file ảnh.</summary>
    public static class ProceduralSprites
    {
        static Sprite softGlow, dot;
        static Texture2D fog;

        /// <summary>Quầng sáng tròn, mờ dần ra mép.</summary>
        public static Sprite SoftGlow => softGlow ? softGlow : softGlow = MakeRadial(256, 0f, 2.2f, "SoftGlow");

        /// <summary>Chấm tròn viền mềm.</summary>
        public static Sprite Dot => dot ? dot : dot = MakeRadial(64, 0.8f, 1f, "Dot");

        static Sprite MakeRadial(int size, float solidRadius, float falloffPower, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 ở tâm, 1 ở mép
                float a = d <= solidRadius ? 1f : Mathf.Clamp01(1f - (d - solidRadius) / (1f - solidRadius));
                a = Mathf.Pow(a, falloffPower);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Dải sương, lặp liền mạch theo chiều ngang, mờ ở mép trên và dưới.</summary>
        public static Texture2D Fog
        {
            get
            {
                if (fog) return fog;
                const int w = 512, h = 128;
                fog = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = "Fog",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (float)y / (h - 1);
                    float band = Mathf.Pow(Mathf.Sin(v * Mathf.PI), 1.6f);
                    for (int x = 0; x < w; x++)
                    {
                        float n = TileableFbm(x, y, w);
                        float a = Mathf.Clamp01((n - 0.35f) * 1.8f) * band;
                        px[y * w + x] = new Color(1f, 1f, 1f, a);
                    }
                }
                fog.SetPixels32(px);
                fog.Apply(false, true);
                return fog;
            }
        }

        static float TileableFbm(float x, float y, float period)
        {
            // Trộn 2 mẫu noise lệch nhau đúng 1 chu kỳ để texture lặp không bị đường nối.
            float k = x / period;
            return Fbm(x, y) * (1f - k) + Fbm(x - period, y) * k;
        }

        static float Fbm(float x, float y)
        {
            float sum = 0f, amp = 0.55f, freq = 1f / 96f;
            for (int i = 0; i < 4; i++)
            {
                sum += Mathf.PerlinNoise(x * freq + 13.7f + i * 31f, y * freq * 1.8f + 7.1f) * amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum;
        }
    }
}
