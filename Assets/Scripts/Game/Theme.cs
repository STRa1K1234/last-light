using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace LastLight.Game
{
    /// <summary>Палитра, шрифты и общие спрайты. Всё создаётся один раз при старте.</summary>
    public static class Theme
    {
        public static readonly Color Ink = Hex("07090B");
        public static readonly Color Panel = Hex("12171B");
        public static readonly Color PanelHi = Hex("1B2228");
        public static readonly Color Edge = Hex("2E3A42");
        public static readonly Color Text = Hex("DCD6C8");
        public static readonly Color Dim = Hex("8C918D");
        public static readonly Color Faint = Hex("5A605E");
        public static readonly Color Amber = Hex("F0B45C");
        public static readonly Color AmberDim = Hex("7A5A2E");
        public static readonly Color Phosphor = Hex("E9B15F");
        public static readonly Color Beam = Hex("FFE6A8");
        public static readonly Color Danger = Hex("D4553F");
        public static readonly Color Good = Hex("93C08C");
        public static readonly Color Cold = Hex("9DBCCB");
        public static readonly Color Paper = Hex("E7DDC7");
        public static readonly Color PaperInk = Hex("2A241D");
        public static readonly Color PaperDim = Hex("6F6455");
        public static readonly Color PaperRed = Hex("8E2F22");

        public static TMP_FontAsset Serif, SerifBold, SerifItalic, Mono;

        public static Sprite Round, RoundOutline, Circle, Glow, White, Soft;

        static bool ready;

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static string Rgb(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        public static void Init(Font serif, Font bold, Font italic, Font mono, Material tmpMaterialHint)
        {
            if (ready) return;
            ready = true;

            Serif = MakeFont(serif);
            SerifBold = MakeFont(bold);
            SerifItalic = MakeFont(italic);
            Mono = MakeFont(mono);

            // <b> и <i> в тексте берут настоящие начертания PT Serif.
            if (Serif != null)
            {
                var table = Serif.fontWeightTable;
                table[4].italicTypeface = SerifItalic;
                table[7].regularTypeface = SerifBold;
                Serif.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (Mono != null) Serif.fallbackFontAssetTable.Add(Mono);
            }
            if (Mono != null && Serif != null)
            {
                Mono.fallbackFontAssetTable = new List<TMP_FontAsset> { Serif };
                var t = Mono.fontWeightTable;
                t[4].italicTypeface = SerifItalic;
            }
            foreach (var f in new[] { SerifBold, SerifItalic })
                if (f != null && Mono != null) f.fallbackFontAssetTable = new List<TMP_FontAsset> { Mono };

            const string chars =
                "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
                " .,:;!?…—–-«»()[]/+×·%№\"'*";
            foreach (var f in new[] { Serif, SerifBold, SerifItalic, Mono })
                f?.TryAddCharacters(chars, out _);

            White = ProcTex.SolidSprite();
            Round = ProcTex.RoundedSprite(64, 10, false);
            RoundOutline = ProcTex.RoundedSprite(64, 10, true);
            Circle = ProcTex.CircleSprite(128);
            Glow = ProcTex.GlowSprite(128, 2.2f);
            Soft = ProcTex.GlowSprite(128, 1.0f);
        }

        static TMP_FontAsset MakeFont(Font font)
        {
            if (font == null) return null;
            var a = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            if (a != null) a.name = font.name + " SDF (runtime)";
            return a;
        }
    }
}
