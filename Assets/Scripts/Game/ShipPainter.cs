using System.Collections.Generic;
using LastLight.Core;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Готовый силуэт судна: текстура корпуса, отражение и точки крепления огней/флага/лампы.</summary>
    public class ShipArt
    {
        public Texture2D Hull;
        public Texture2D HullLit;          // тот же силуэт, освещённый лучом
        public Texture2D Reflection;
        public Texture2D Flag;
        public float Aspect;              // ширина / высота текстуры корпуса
        public float Waterline;           // v (снизу) ватерлинии в текстуре корпуса
        // Точки в нормированных координатах текстуры корпуса (u вправо, v вверх).
        public Vector2 Mast, Mast2, Port, Starboard, Stern, FlagPole, Lamp;
        public bool HasMast2;
        public readonly List<Rect> Windows = new List<Rect>();
    }

    /// <summary>
    /// Рисует силуэты судов в CPU-текстуру: полигоны со сглаживанием (4 подстроки на пиксель,
    /// точное покрытие по горизонтали), подсветка верхних кромок туманом, тусклые окна рубки.
    /// Нос судна смотрит вправо; судно повёрнуто к смотрителю на три четверти, поэтому видны оба бортовых огня.
    /// </summary>
    public static class ShipPainter
    {
        const int W = 512, H = 256;
        static readonly Dictionary<int, ShipArt> cache = new Dictionary<int, ShipArt>();

        public static ShipArt Paint(VesselLook look)
        {
            int key = (int)look.hull * 100000 + look.seed * 10 + (int)look.flag;
            if (cache.TryGetValue(key, out var hit)) return hit;

            var rnd = new System.Random(look.seed * 7919 + 17);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            var c = new Coverage(W, H);
            var art = new ShipArt { Aspect = (float)W / H };
            float wl = 0.30f; // ватерлиния
            art.Waterline = wl;

            switch (look.hull)
            {
                case HullType.Trawler: Trawler(c, art, wl, R); break;
                case HullType.Tanker: Tanker(c, art, wl, R); break;
                case HullType.Tug: Tug(c, art, wl, R); break;
                case HullType.Yacht: Yacht(c, art, wl, R); break;
                case HullType.Ferry: Ferry(c, art, wl, R); break;
                default: Launch(c, art, wl, R); break;
            }

            art.Hull = Colorize(c, art, look.seed, false);
            art.HullLit = Colorize(c, art, look.seed, true);
            art.Reflection = Reflect(c, wl, look.seed);
            art.Flag = PaintFlag(look.flag, look.seed);
            cache[key] = art;
            return art;
        }

        // ---------- типы корпусов (u: 0..1 слева направо, v: 0..1 снизу вверх) ----------

        delegate float Rng(float a, float b);

        static void HullShape(Coverage c, float wl, float stern, float bow, float deck, float sheer, float bowRake, float keel)
        {
            // Корпус: корма слева, нос справа, лёгкая седловатость палубы.
            var pts = new List<Vector2>
            {
                new Vector2(stern + 0.01f, wl - keel),
                new Vector2(bow - bowRake * 0.9f, wl - keel),
                new Vector2(bow, deck + sheer),
                new Vector2(bow - 0.02f, deck + sheer + 0.015f),
                new Vector2(Mathf.Lerp(stern, bow, 0.7f), deck + sheer * 0.25f),
                new Vector2(Mathf.Lerp(stern, bow, 0.35f), deck),
                new Vector2(stern, deck + sheer * 0.35f),
                new Vector2(stern - 0.012f, deck - 0.02f),
                new Vector2(stern - 0.005f, wl + 0.01f),
            };
            c.Poly(pts);
        }

        static void Trawler(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = R(0.08f, 0.12f), bow = R(0.86f, 0.9f), deck = wl + 0.11f;
            HullShape(c, wl, stern, bow, deck, 0.06f, 0.08f, 0.05f);
            // Рубка ближе к носу.
            float hx0 = R(0.52f, 0.58f), hx1 = hx0 + 0.16f, hy = deck + 0.17f;
            c.Rect(hx0, deck - 0.01f, hx1, hy);
            c.Poly(new[] { new Vector2(hx0 - 0.01f, hy), new Vector2(hx1 + 0.02f, hy), new Vector2(hx1, hy + 0.025f), new Vector2(hx0, hy + 0.025f) });
            // Мачта и грузовая стрела над кормой.
            float mx = hx0 + 0.07f;
            c.Line(mx, hy, mx, hy + 0.38f, 0.008f);
            c.Line(mx - 0.05f, hy + 0.24f, mx + 0.05f, hy + 0.24f, 0.005f);
            float gx = R(0.2f, 0.26f);
            c.Line(gx, deck, gx, deck + 0.34f, 0.007f);
            c.Line(gx, deck + 0.32f, stern + 0.02f, deck + 0.05f, 0.004f);
            c.Line(gx, deck + 0.3f, hx0 - 0.04f, deck + 0.02f, 0.003f);
            c.Line(mx, hy + 0.36f, gx, deck + 0.33f, 0.0025f);
            // Трал-рамы.
            c.Rect(stern + 0.02f, deck, stern + 0.05f, deck + 0.12f);
            AddWindows(a, hx0 + 0.015f, hy - 0.06f, hx1 - 0.015f, 3, 0.03f, 0.035f);
            a.Mast = new Vector2(mx, hy + 0.38f);
            a.Port = new Vector2(hx0 - 0.005f, hy - 0.02f);
            a.Starboard = new Vector2(hx1 + 0.005f, hy - 0.02f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.03f);
            a.FlagPole = new Vector2(gx, deck + 0.34f);
            a.Lamp = new Vector2(hx1 - 0.03f, hy + 0.05f);
            c.Rect(a.Lamp.x - 0.01f, hy + 0.02f, a.Lamp.x + 0.01f, hy + 0.045f);
        }

        static void Tanker(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = 0.04f, bow = 0.95f, deck = wl + 0.09f;
            HullShape(c, wl, stern, bow, deck, 0.035f, 0.06f, 0.06f);
            // Надстройка на корме, высокая.
            float sx0 = R(0.1f, 0.13f), sx1 = sx0 + 0.17f;
            c.Rect(sx0, deck - 0.01f, sx1, deck + 0.12f);
            c.Rect(sx0 + 0.01f, deck + 0.12f, sx1 - 0.015f, deck + 0.22f);
            c.Rect(sx0 - 0.015f, deck + 0.22f, sx1 + 0.01f, deck + 0.24f); // крылья мостика
            // Труба.
            c.Poly(new[] { new Vector2(sx0 + 0.02f, deck + 0.24f), new Vector2(sx0 + 0.06f, deck + 0.24f), new Vector2(sx0 + 0.065f, deck + 0.33f), new Vector2(sx0 + 0.015f, deck + 0.33f) });
            // Трубопровод и бочки по палубе.
            c.Rect(sx1, deck + 0.015f, 0.86f, deck + 0.03f);
            for (float x = sx1 + 0.06f; x < 0.84f; x += R(0.07f, 0.1f)) c.Rect(x, deck, x + 0.012f, deck + 0.05f);
            // Носовая мачта и мачта над мостиком.
            c.Line(0.86f, deck + 0.03f, 0.86f, deck + 0.2f, 0.006f);
            float mx = sx0 + 0.11f;
            c.Line(mx, deck + 0.24f, mx, deck + 0.46f, 0.007f);
            c.Line(mx - 0.035f, deck + 0.38f, mx + 0.035f, deck + 0.38f, 0.004f);
            AddWindows(a, sx0 + 0.015f, deck + 0.17f, sx1 - 0.02f, 4, 0.022f, 0.03f);
            a.Mast = new Vector2(mx, deck + 0.46f);
            a.Mast2 = new Vector2(0.86f, deck + 0.2f);
            a.HasMast2 = true;
            a.Port = new Vector2(sx0 - 0.015f, deck + 0.21f);
            a.Starboard = new Vector2(sx1 + 0.01f, deck + 0.21f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.02f);
            a.FlagPole = new Vector2(stern + 0.015f, deck + 0.14f);
            c.Line(stern + 0.015f, deck, stern + 0.015f, deck + 0.14f, 0.004f);
            a.Lamp = new Vector2(sx1 + 0.005f, deck + 0.25f);
        }

        static void Tug(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = 0.14f, bow = 0.86f, deck = wl + 0.12f;
            HullShape(c, wl, stern, bow, deck, 0.09f, 0.1f, 0.07f);
            // Кранцы-покрышки по борту.
            for (float x = stern + 0.06f; x < bow - 0.08f; x += 0.075f) c.Circle(x, deck - 0.035f, 0.018f);
            float hx0 = R(0.42f, 0.46f), hx1 = hx0 + 0.2f;
            c.Rect(hx0, deck, hx1, deck + 0.13f);
            c.Rect(hx0 + 0.03f, deck + 0.13f, hx1 - 0.01f, deck + 0.23f);
            c.Rect(hx0 + 0.02f, deck + 0.23f, hx1, deck + 0.25f);
            // Труба массивная.
            c.Poly(new[] { new Vector2(hx0 - 0.07f, deck), new Vector2(hx0, deck), new Vector2(hx0 - 0.005f, deck + 0.2f), new Vector2(hx0 - 0.065f, deck + 0.2f) });
            // Буксирная арка на корме.
            c.Line(stern + 0.06f, deck, stern + 0.09f, deck + 0.12f, 0.007f);
            c.Line(stern + 0.09f, deck + 0.12f, stern + 0.15f, deck + 0.12f, 0.007f);
            c.Line(stern + 0.15f, deck + 0.12f, stern + 0.17f, deck, 0.007f);
            float mx = hx0 + 0.12f;
            c.Line(mx, deck + 0.25f, mx, deck + 0.5f, 0.008f);
            c.Line(mx - 0.04f, deck + 0.41f, mx + 0.04f, deck + 0.41f, 0.004f);
            AddWindows(a, hx0 + 0.04f, deck + 0.17f, hx1 - 0.02f, 4, 0.024f, 0.035f);
            a.Mast = new Vector2(mx, deck + 0.5f);
            a.Mast2 = new Vector2(mx, deck + 0.44f); // два белых огня на мачте — буксир
            a.HasMast2 = true;
            a.Port = new Vector2(hx0 + 0.025f, deck + 0.24f);
            a.Starboard = new Vector2(hx1 + 0.003f, deck + 0.24f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.05f);
            a.FlagPole = new Vector2(hx0 - 0.035f, deck + 0.3f);
            c.Line(hx0 - 0.035f, deck + 0.2f, hx0 - 0.035f, deck + 0.3f, 0.004f);
            a.Lamp = new Vector2(hx1 - 0.03f, deck + 0.27f);
        }

        static void Yacht(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = 0.12f, bow = 0.9f, deck = wl + 0.07f;
            HullShape(c, wl, stern, bow, deck, 0.04f, 0.14f, 0.04f);
            c.Rect(0.4f, deck, 0.6f, deck + 0.07f);
            float mx = R(0.48f, 0.52f);
            c.Line(mx, deck, mx, deck + 0.62f, 0.006f);
            c.Line(mx, deck + 0.62f, bow - 0.02f, deck + 0.03f, 0.0025f);
            c.Line(mx, deck + 0.6f, stern + 0.02f, deck + 0.03f, 0.0025f);
            c.Line(mx, deck + 0.08f, stern + 0.1f, deck + 0.1f, 0.006f);
            AddWindows(a, 0.42f, deck + 0.02f, 0.58f, 3, 0.02f, 0.025f);
            a.Mast = new Vector2(mx, deck + 0.62f);
            a.Port = new Vector2(bow - 0.12f, deck + 0.04f);
            a.Starboard = new Vector2(bow - 0.06f, deck + 0.045f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.02f);
            a.FlagPole = new Vector2(stern + 0.02f, deck + 0.12f);
            c.Line(stern + 0.02f, deck, stern + 0.02f, deck + 0.12f, 0.004f);
            a.Lamp = new Vector2(0.58f, deck + 0.09f);
        }

        static void Ferry(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = 0.06f, bow = 0.93f, deck = wl + 0.1f;
            HullShape(c, wl, stern, bow, deck, 0.03f, 0.07f, 0.05f);
            // Длинная пассажирская надстройка в два яруса.
            float x0 = R(0.14f, 0.18f), x1 = R(0.72f, 0.76f);
            c.Rect(x0, deck - 0.01f, x1, deck + 0.11f);
            c.Rect(x0 + 0.08f, deck + 0.11f, x1 - 0.05f, deck + 0.2f);
            c.Poly(new[] { new Vector2(x1 - 0.05f, deck + 0.11f), new Vector2(x1 + 0.03f, deck + 0.11f), new Vector2(x1 - 0.05f, deck + 0.2f) });
            c.Rect(x0 + 0.06f, deck + 0.2f, x1 - 0.03f, deck + 0.215f);
            // Труба и мачта.
            float fx = x0 + 0.2f;
            c.Poly(new[] { new Vector2(fx, deck + 0.21f), new Vector2(fx + 0.05f, deck + 0.21f), new Vector2(fx + 0.04f, deck + 0.3f), new Vector2(fx - 0.01f, deck + 0.3f) });
            float mx = x1 - 0.1f;
            c.Line(mx, deck + 0.21f, mx, deck + 0.44f, 0.006f);
            c.Line(mx - 0.03f, deck + 0.36f, mx + 0.03f, deck + 0.36f, 0.004f);
            // Леера.
            c.Line(x1, deck + 0.13f, bow - 0.05f, deck + 0.055f, 0.0025f);
            AddWindows(a, x0 + 0.02f, deck + 0.03f, x1 - 0.03f, 9, 0.02f, 0.035f);
            AddWindows(a, x0 + 0.1f, deck + 0.135f, x1 - 0.1f, 6, 0.018f, 0.03f);
            a.Mast = new Vector2(mx, deck + 0.44f);
            a.Port = new Vector2(x0 + 0.075f, deck + 0.18f);
            a.Starboard = new Vector2(x1 - 0.045f, deck + 0.185f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.02f);
            a.FlagPole = new Vector2(stern + 0.02f, deck + 0.16f);
            c.Line(stern + 0.02f, deck, stern + 0.02f, deck + 0.16f, 0.004f);
            a.Lamp = new Vector2(x1 - 0.08f, deck + 0.225f);
        }

        static void Launch(Coverage c, ShipArt a, float wl, Rng R)
        {
            float stern = 0.2f, bow = 0.82f, deck = wl + 0.08f;
            HullShape(c, wl, stern, bow, deck, 0.06f, 0.12f, 0.04f);
            float hx0 = R(0.4f, 0.46f), hx1 = hx0 + 0.15f;
            c.Poly(new[] { new Vector2(hx0, deck), new Vector2(hx1 + 0.03f, deck), new Vector2(hx1, deck + 0.13f), new Vector2(hx0, deck + 0.13f) });
            c.Rect(hx0 - 0.01f, deck + 0.13f, hx1 + 0.005f, deck + 0.145f);
            float mx = hx0 + 0.04f;
            c.Line(mx, deck + 0.145f, mx, deck + 0.36f, 0.006f);
            c.Line(mx - 0.03f, deck + 0.3f, mx + 0.03f, deck + 0.3f, 0.004f);
            c.Line(mx + 0.03f, deck + 0.3f, mx + 0.03f, deck + 0.33f, 0.003f); // антенна
            AddWindows(a, hx0 + 0.015f, deck + 0.07f, hx1, 3, 0.022f, 0.035f);
            a.Mast = new Vector2(mx, deck + 0.36f);
            a.Port = new Vector2(hx0 - 0.008f, deck + 0.125f);
            a.Starboard = new Vector2(hx1 + 0.01f, deck + 0.125f);
            a.Stern = new Vector2(stern + 0.005f, deck + 0.03f);
            a.FlagPole = new Vector2(stern + 0.03f, deck + 0.17f);
            c.Line(stern + 0.03f, deck, stern + 0.03f, deck + 0.17f, 0.0045f);
            a.Lamp = new Vector2(hx1 - 0.02f, deck + 0.16f);
            c.Rect(a.Lamp.x - 0.012f, deck + 0.145f, a.Lamp.x + 0.012f, deck + 0.158f);
        }

        static void AddWindows(ShipArt a, float x0, float y, float x1, int count, float w, float h)
        {
            float step = (x1 - x0) / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float x = x0 + step * (i + 0.5f) - w * 0.5f;
                a.Windows.Add(new Rect(x, y, w, h));
            }
        }

        // ---------- окраска ----------

        static Texture2D Colorize(Coverage c, ShipArt art, int seed, bool litVersion)
        {
            var px = new Color32[W * H];
            var body = litVersion ? new Color(0.42f, 0.44f, 0.43f) : new Color(0.035f, 0.045f, 0.055f);
            var rim = litVersion ? new Color(0.45f, 0.4f, 0.3f) : new Color(0.55f, 0.62f, 0.66f);
            var lit = new System.Random(seed);
            var winLit = new bool[art.Windows.Count];
            for (int i = 0; i < winLit.Length; i++) winLit[i] = lit.NextDouble() < 0.55;

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float a = c.A(x, y);
                    if (a <= 0) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
                    // Подсветка верхних кромок (свет тумана сверху) и лёгкая — левых.
                    float above = c.A(x, y + 2), above2 = c.A(x, y + 5);
                    float edge = Mathf.Clamp01(a - above) * 0.55f + Mathf.Clamp01(a - above2) * 0.18f;
                    float side = Mathf.Clamp01(a - c.A(x - 2, y)) * 0.12f;
                    float v = (float)y / H;
                    float u = (float)x / W;
                    // Низ корпуса темнее, мелкая фактура обшивки.
                    float shade = 1f + (v - art.Waterline) * 0.6f + (ProcTex.Hash(x / 3, y, seed) - 0.5f) * (litVersion ? 0.25f : 0.12f);
                    if (litVersion) shade *= 0.9f + 0.1f * Mathf.Sin(y * 0.45f) * Mathf.Sin(y * 0.45f); // швы обшивки
                    var col = body * shade + rim * (edge + side);

                    for (int i = 0; i < art.Windows.Count; i++)
                    {
                        var r = art.Windows[i];
                        if (u >= r.xMin && u <= r.xMax && v >= r.yMin && v <= r.yMax)
                        {
                            float wy = (v - r.yMin) / r.height;
                            col = winLit[i]
                                ? Color.Lerp(new Color(0.55f, 0.38f, 0.16f), new Color(0.85f, 0.62f, 0.3f), wy) * 0.65f
                                : new Color(0.06f, 0.075f, 0.09f);
                            break;
                        }
                    }
                    col.a = a;
                    px[y * W + x] = col;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 2;
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>Отражение: перевёрнутый корпус ниже ватерлинии, рябь по горизонтали, затухание вглубь.</summary>
        static Texture2D Reflect(Coverage c, float wl, int seed)
        {
            int rh = H / 2;
            var px = new Color32[W * rh];
            int wlPx = Mathf.RoundToInt(wl * H);
            for (int y = 0; y < rh; y++)
            {
                // y = 0 — дно текстуры (глубже), y = rh-1 — у ватерлинии.
                int depth = rh - 1 - y;
                float fade = Mathf.Pow(1f - (float)depth / rh, 1.6f);
                float wave = Mathf.Sin(depth * 0.55f + seed) * (1.5f + depth * 0.05f) + Mathf.Sin(depth * 1.7f) * 0.8f;
                bool gap = ProcTex.Hash(0, depth / 2, seed + 5) > 0.82f;
                for (int x = 0; x < W; x++)
                {
                    int sx = Mathf.Clamp(Mathf.RoundToInt(x + wave), 0, W - 1);
                    int sy = wlPx + depth;
                    float a = sy < H ? c.A(sx, sy) : 0;
                    a *= fade * (gap ? 0.35f : 1f) * 0.55f;
                    px[y * W + x] = new Color(0.22f, 0.28f, 0.32f, a);
                }
            }
            var tex = new Texture2D(W, rh, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Флаг порта: тёмно-синее поле с белым силуэтом маяка. Рваный — с дырами и бахромой.</summary>
        public static Texture2D PaintFlag(FlagState state, int seed)
        {
            const int fw = 96, fh = 64;
            return ProcTex.Make(fw, fh, (x, y) =>
            {
                float u = (x + 0.5f) / fw, v = (y + 0.5f) / fh;
                if (state == FlagState.None) return new Color(0, 0, 0, 0);
                Color col;
                if (state == FlagState.Foreign)
                    col = u + v * 0.6f > 0.8f ? new Color(0.45f, 0.12f, 0.08f) : new Color(0.55f, 0.45f, 0.15f);
                else
                {
                    col = new Color(0.08f, 0.16f, 0.32f);
                    // Белый маяк: башня-трапеция и фонарь.
                    float cx = 0.36f;
                    float half = Mathf.Lerp(0.07f, 0.045f, Mathf.InverseLerp(0.18f, 0.68f, v));
                    bool tower = v > 0.18f && v < 0.68f && Mathf.Abs(u - cx) < half;
                    bool lamp = v > 0.7f && v < 0.8f && Mathf.Abs(u - cx) < 0.04f;
                    bool roof = v >= 0.8f && v < 0.86f && Mathf.Abs(u - cx) < (0.86f - v) * 0.9f;
                    bool rays = v > 0.7f && v < 0.8f && Mathf.Abs(u - cx) > 0.07f && Mathf.Abs(u - cx) < 0.3f
                                && Mathf.Abs((v - 0.75f) - (u - cx) * 0.12f) < 0.012f;
                    if (tower || lamp || roof || rays) col = new Color(0.86f, 0.85f, 0.8f);
                }
                float a = 1f;
                if (state == FlagState.Torn)
                {
                    // Свободный край изодран, в полотне дыры.
                    float fray = 0.55f + ProcTex.Fbm(v, 0.3f, 6, 3, seed) * 0.5f;
                    if (u > fray) a = 0;
                    if (ProcTex.Fbm(u, v, 5, 3, seed + 9) > 0.62f) a = 0;
                    if (u > fray - 0.08f && ProcTex.Hash(x, y / 3, seed) > 0.5f) a *= 0.4f;
                    col *= 0.7f;
                }
                // Ткань: складки.
                float fold = 0.85f + Mathf.Sin(u * 18f + v * 3f) * 0.08f;
                col *= fold;
                col.a = a;
                return col;
            });
        }

        // ---------- растеризатор покрытия ----------

        /// <summary>Буфер покрытия с аналитическим сглаживанием по горизонтали и 4 подстроками по вертикали.</summary>
        class Coverage
        {
            readonly int w, h;
            readonly float[] a;
            const int Sub = 4;

            public Coverage(int w, int h)
            {
                this.w = w;
                this.h = h;
                a = new float[w * h];
            }

            public float A(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return 0;
                return a[y * w + x];
            }

            public void Rect(float x0, float y0, float x1, float y1) =>
                Poly(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) });

            public void Circle(float cx, float cy, float r)
            {
                var pts = new Vector2[20];
                float ry = r * w / h; // круг в пикселях, а не в нормированных координатах
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i * Mathf.PI * 2 / pts.Length;
                    pts[i] = new Vector2(cx + Mathf.Cos(t) * r, cy + Mathf.Sin(t) * ry);
                }
                Poly(pts);
            }

            public void Line(float x0, float y0, float x1, float y1, float thick)
            {
                var d = new Vector2((x1 - x0) * w, (y1 - y0) * h);
                if (d.sqrMagnitude < 1e-6f) return;
                var n = new Vector2(-d.y, d.x).normalized * (thick * w * 0.5f);
                var nn = new Vector2(n.x / w, n.y / h);
                Poly(new[] { new Vector2(x0, y0) + nn, new Vector2(x1, y1) + nn, new Vector2(x1, y1) - nn, new Vector2(x0, y0) - nn });
            }

            public void Poly(IList<Vector2> norm)
            {
                int n = norm.Count;
                var p = new Vector2[n];
                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    p[i] = new Vector2(norm[i].x * w, norm[i].y * h);
                    minY = Mathf.Min(minY, p[i].y);
                    maxY = Mathf.Max(maxY, p[i].y);
                }
                int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(maxY));
                var xs = new List<float>(8);
                var row = new float[w];
                for (int y = y0; y <= y1; y++)
                {
                    System.Array.Clear(row, 0, w);
                    bool any = false;
                    for (int s = 0; s < Sub; s++)
                    {
                        float sy = y + (s + 0.5f) / Sub;
                        xs.Clear();
                        for (int i = 0, j = n - 1; i < n; j = i++)
                        {
                            var a0 = p[j];
                            var a1 = p[i];
                            if ((a0.y <= sy && a1.y > sy) || (a1.y <= sy && a0.y > sy))
                                xs.Add(a0.x + (sy - a0.y) / (a1.y - a0.y) * (a1.x - a0.x));
                        }
                        xs.Sort();
                        for (int k = 0; k + 1 < xs.Count; k += 2)
                        {
                            Span(row, xs[k], xs[k + 1], 1f / Sub);
                            any = true;
                        }
                    }
                    if (!any) continue;
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                        if (row[x] > 0)
                        {
                            float v = a[o + x];
                            a[o + x] = v + row[x] * (1 - v); // объединение без пересвета
                        }
                }
            }

            void Span(float[] row, float xa, float xb, float weight)
            {
                xa = Mathf.Clamp(xa, 0, w);
                xb = Mathf.Clamp(xb, 0, w);
                if (xb <= xa) return;
                int ia = Mathf.FloorToInt(xa), ib = Mathf.FloorToInt(xb);
                if (ia == ib)
                {
                    if (ia < w) row[ia] = Mathf.Min(1, row[ia] + (xb - xa) * weight);
                    return;
                }
                row[ia] = Mathf.Min(1, row[ia] + (ia + 1 - xa) * weight);
                for (int x = ia + 1; x < ib && x < w; x++) row[x] = Mathf.Min(1, row[x] + weight);
                if (ib < w) row[ib] = Mathf.Min(1, row[ib] + (xb - ib) * weight);
            }
        }
    }
}
