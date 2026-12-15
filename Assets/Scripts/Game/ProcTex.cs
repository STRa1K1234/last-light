using System;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Процедурные текстуры: спрайты интерфейса, туман, зерно, бумага, луч, помехи.</summary>
    public static class ProcTex
    {
        // ---------- шум ----------

        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Wrap(int v, int p) => ((v % p) + p) % p;

        /// <summary>Периодический value-noise: период <paramref name="period"/> клеток.</summary>
        public static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int ax = Wrap(x0, period), bx = Wrap(x0 + 1, period);
            int ay = Wrap(y0, period), by = Wrap(y0 + 1, period);
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Тайлящийся fbm, u,v в 0..1.</summary>
        public static float Fbm(float u, float v, int freq, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                int p = freq << o;
                sum += Value(u * p, v * p, p, seed + o * 17) * amp;
                norm += amp;
                amp *= gain;
            }
            return sum / norm;
        }

        // ---------- базовое ----------

        public static Texture2D Make(int w, int h, Func<int, int, Color> f, bool repeat = false, bool mip = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mip);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f(x, y);
            tex.SetPixels32(px);
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(mip, false);
            return tex;
        }

        public static Sprite ToSprite(Texture2D t, Vector4 border = default) =>
            Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);

        public static Sprite SolidSprite() => ToSprite(Make(4, 4, (x, y) => Color.white));

        public static Sprite RoundedSprite(int size, int radius, bool outline)
        {
            var t = Make(size, size, (x, y) =>
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius), cy = Mathf.Clamp(py, radius, size - radius);
                float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                float edge = radius - d; // >0 внутри
                float a = Mathf.Clamp01(edge + 0.5f);
                if (outline) a *= 1f - Mathf.Clamp01(edge - 1.5f);
                return new Color(1, 1, 1, a);
            });
            return ToSprite(t, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        public static Sprite CircleSprite(int size) => ToSprite(Make(size, size, (x, y) =>
        {
            float r = size * 0.5f;
            float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
            return new Color(1, 1, 1, Mathf.Clamp01(r - d - 0.5f));
        }));

        public static Sprite GlowSprite(int size, float power) => ToSprite(Make(size, size, (x, y) =>
        {
            float r = size * 0.5f;
            float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
            float a = Mathf.Pow(Mathf.Clamp01(1 - d), power);
            return new Color(1, 1, 1, a);
        }));

        // ---------- атмосфера ----------

        public static Texture2D Fog(int size, int seed) => Make(size, size, (x, y) =>
        {
            float u = (float)x / size, v = (float)y / size;
            float n = Fbm(u, v, 3, 5, seed);
            float wisps = Fbm(u * 1f, v, 6, 3, seed + 101);
            float a = Mathf.Clamp01((n - 0.38f) * 2.2f) * (0.6f + 0.4f * wisps);
            // Мягкие края полосы по вертикали — без резких границ слоя.
            float env = Mathf.SmoothStep(0f, 1f, v / 0.3f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.3f);
            return new Color(1, 1, 1, a * env);
        }, true);

        public static Texture2D Grain(int size, int seed) => Make(size, size, (x, y) =>
        {
            float g = Hash(x, y, seed);
            return new Color(g, g, g, Mathf.Abs(g - 0.5f) * 0.9f);
        }, true);

        public static Texture2D Vignette(int size, float strength) => Make(size, size, (x, y) =>
        {
            float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
            float d = Mathf.Sqrt(u * u * 0.85f + v * v);
            float a = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01((d - 0.35f) / 1.0f), 1.6f) * strength);
            return new Color(0, 0, 0, a);
        });

        public static Texture2D VerticalGradient(int h, Color bottom, Color top) =>
            Make(4, h, (x, y) => Color.Lerp(bottom, top, (float)y / (h - 1)));

        public static Texture2D Scanlines() => Make(4, 4, (x, y) => new Color(0, 0, 0, y % 2 == 0 ? 0.28f : 0f), true);

        public static Texture2D Static(int w, int h, int seed) => Make(w, h, (x, y) =>
        {
            float row = Hash(0, y, seed + 7);
            float g = Hash(x, y, seed) * (0.5f + row * 0.8f);
            if (row > 0.93f) g = 0.85f + Hash(x / 6, y, seed + 3) * 0.15f;
            return new Color(g, g, g, 1);
        }, true);

        /// <summary>Конус луча: начало в нижнем центре, мягкие края, затухание с расстоянием.</summary>
        public static Texture2D Cone(int w, int h, float coreDeg, float edgeDeg) => Make(w, h, (x, y) =>
        {
            float px = (x + 0.5f - w * 0.5f) / h * 1f, py = (y + 0.5f) / h;
            float ang = Mathf.Atan2(Mathf.Abs(px), py) * Mathf.Rad2Deg;
            float side = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(coreDeg, edgeDeg, ang));
            float len = Mathf.Pow(1f - py, 0.7f) * Mathf.SmoothStep(0, 1, py / 0.04f);
            float core = Mathf.Exp(-ang * ang / (coreDeg * coreDeg * 0.35f)) * 0.35f;
            float a = Mathf.Clamp01((side * 0.75f + core) * len);
            return new Color(1, 1, 1, a);
        });

        // ---------- бумага ----------

        public static Texture2D Paper(int w, int h, int seed, Color baseColor, float edgeDarken = 0.35f) => Make(w, h, (x, y) =>
        {
            float u = (float)x / w, v = (float)y / h;
            float blot = Fbm(u, v, 4, 5, seed);
            float fine = Hash(x, y, seed + 9);
            float fiber = Fbm(u * 0.25f, v, 32, 2, seed + 21);
            float ex = Mathf.Min(u, 1 - u), ey = Mathf.Min(v, 1 - v);
            float edge = Mathf.Clamp01(1f - Mathf.Min(ex * 7f, ey * 7f));
            float shade = 1f - (blot - 0.5f) * 0.16f - (fine - 0.5f) * 0.045f - (fiber - 0.5f) * 0.05f - edge * edge * edgeDarken;
            float stain = Mathf.Clamp01((Fbm(u, v, 2, 4, seed + 77) - 0.68f) * 5f) * 0.12f;
            var c = baseColor * shade;
            c = Color.Lerp(c, new Color(0.55f, 0.42f, 0.25f), stain);
            c.a = 1;
            return c;
        });

        /// <summary>Тёмный металл пульта: горизонтальная шлифовка.</summary>
        public static Texture2D Metal(int w, int h, int seed, Color baseColor) => Make(w, h, (x, y) =>
        {
            float u = (float)x / w, v = (float)y / h;
            float brush = Fbm(u * 0.05f, v, 64, 2, seed) - 0.5f;
            float spots = Fbm(u, v, 3, 4, seed + 5) - 0.5f;
            float fine = Hash(x, y, seed) - 0.5f;
            float s = 1f + brush * 0.25f + spots * 0.2f + fine * 0.06f;
            var c = baseColor * s;
            c.a = 1;
            return c;
        });

        /// <summary>Тёмная человеческая фигура (силуэт в окне).</summary>
        public static Texture2D Figure(int w, int h, int seed) => Make(w, h, (x, y) =>
        {
            float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h;
            float head = Mathf.Sqrt(u * u * 1.0f + (v - 0.86f) * (v - 0.86f) * 0.55f) - 0.085f;
            float neck = Mathf.Abs(u) - 0.045f + Mathf.Max(0, Mathf.Abs(v - 0.77f) - 0.03f) * 10f;
            float shoulderW = Mathf.Lerp(0.2f, 0.24f, Mathf.InverseLerp(0.74f, 0.55f, v));
            float bodyW = v > 0.55f ? shoulderW : Mathf.Lerp(0.13f, shoulderW, v / 0.55f);
            float body = v < 0.75f ? Mathf.Abs(u + Mathf.Sin(v * 9 + seed) * 0.01f) - bodyW : 1f;
            float top = v > 0.72f && v < 0.75f ? Mathf.Abs(u) - Mathf.Lerp(0.2f, 0.06f, (v - 0.72f) / 0.03f) : 1f;
            float d = Mathf.Min(Mathf.Min(head, neck), Mathf.Min(body, top));
            float a = Mathf.Clamp01(-d * w * 0.5f);
            a *= Mathf.Clamp01(v * 3.5f); // ноги растворяются в тумане
            return new Color(0.02f, 0.025f, 0.03f, a);
        });
    }
}
