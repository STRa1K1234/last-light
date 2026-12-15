using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastLight.Game
{
    public enum BtnStyle { Normal, Primary, Danger, Ghost, Paper, PaperActive }

    /// <summary>Сборка uGUI из кода: узлы, раскладка в пикселях эталонного экрана 1920×1080.</summary>
    public static class UI
    {
        public static event Action Clicked;
        public static event Action Hovered;

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Растянуть по родителю с отступами (лево, верх, право, низ).</summary>
        public static RectTransform Stretch(this RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>Прямоугольник от левого верхнего угла родителя.</summary>
        public static RectTransform At(this RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Прямоугольник по центру родителя со смещением.</summary>
        public static RectTransform Center(this RectTransform rt, float w, float h, float dx = 0, float dy = 0)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(dx, dy);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = false)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ?? Theme.White;
            img.color = color;
            img.raycastTarget = false;
            if (sliced) { img.type = UnityEngine.UI.Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            return img;
        }

        public static RawImage Raw(Transform parent, string name, Texture tex, Color color)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, TMP_FontAsset font, float size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text ?? "";
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            return t;
        }

        public static CanvasGroup Group(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            return g != null ? g : c.gameObject.AddComponent<CanvasGroup>();
        }

        public static UIButton Button(Transform parent, string label, BtnStyle style, Action onClick, float fontSize = 24)
        {
            var rt = Node("Btn " + label, parent);
            var b = rt.gameObject.AddComponent<UIButton>();
            b.Build(label, style, onClick, fontSize);
            return b;
        }

        internal static void FireClick() => Clicked?.Invoke();
        internal static void FireHover() => Hovered?.Invoke();

        /// <summary>Скрываемая плашка с затенением на весь экран.</summary>
        public static RectTransform Overlay(Transform parent, string name, float dim)
        {
            var rt = Node(name, parent).Stretch();
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Theme.White;
            img.color = new Color(0, 0, 0, dim);
            img.raycastTarget = true;
            return rt;
        }

        /// <summary>Тайм-шкала UI идёт и в паузе.</summary>
        public static float Dt => Mathf.Min(Time.unscaledDeltaTime, 0.1f);
    }

    /// <summary>Кнопка: фон, рамка, подпись, мягкая подсветка при наведении.</summary>
    public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Image Bg { get; private set; }
        public Image Frame { get; private set; }
        public TextMeshProUGUI Label { get; private set; }
        public bool Interactable { get; private set; } = true;
        public BtnStyle Style { get; private set; }

        Action onClick;
        bool hover;
        float hoverT, pulse;
        public bool Pulse;

        Color bgColor, frameColor, textColor, hoverBg, hoverFrame;

        public void Build(string label, BtnStyle style, Action click, float fontSize)
        {
            onClick = click;
            Bg = UI.Image(transform, "Bg", Color.white, Theme.Round, true);
            Bg.rectTransform.Stretch();
            Bg.raycastTarget = true;
            Frame = UI.Image(transform, "Frame", Color.white, Theme.RoundOutline, true);
            Frame.rectTransform.Stretch();
            var font = style == BtnStyle.Paper || style == BtnStyle.PaperActive ? Theme.Serif : Theme.Serif;
            Label = UI.Text(transform, "Label", label, font, fontSize, Color.white, TextAlignmentOptions.Center);
            Label.rectTransform.Stretch(12, 4, 12, 4);
            Label.textWrappingMode = TextWrappingModes.Normal;
            Label.enableAutoSizing = true;
            Label.fontSizeMax = fontSize;
            Label.fontSizeMin = Mathf.Max(12, fontSize * 0.6f);
            SetStyle(style);
        }

        public void SetStyle(BtnStyle style)
        {
            Style = style;
            switch (style)
            {
                case BtnStyle.Primary:
                    bgColor = Theme.Hex("2B2213"); frameColor = Theme.A(Theme.Amber, 0.85f); textColor = Theme.Amber;
                    hoverBg = Theme.Hex("4A3818"); hoverFrame = Theme.Beam; break;
                case BtnStyle.Danger:
                    bgColor = Theme.Hex("2A1614"); frameColor = Theme.A(Theme.Danger, 0.8f); textColor = Theme.Hex("E8A091");
                    hoverBg = Theme.Hex("45201B"); hoverFrame = Theme.Hex("F07A62"); break;
                case BtnStyle.Ghost:
                    bgColor = new Color(1, 1, 1, 0.0f); frameColor = new Color(1, 1, 1, 0.12f); textColor = Theme.Dim;
                    hoverBg = new Color(1, 1, 1, 0.06f); hoverFrame = new Color(1, 1, 1, 0.35f); break;
                case BtnStyle.Paper:
                    bgColor = new Color(0.16f, 0.12f, 0.08f, 0.05f); frameColor = Theme.A(Theme.PaperDim, 0.55f); textColor = Theme.PaperInk;
                    hoverBg = new Color(0.16f, 0.12f, 0.08f, 0.13f); hoverFrame = Theme.PaperInk; break;
                case BtnStyle.PaperActive:
                    bgColor = Theme.A(Theme.PaperInk, 0.88f); frameColor = Theme.PaperInk; textColor = Theme.Paper;
                    hoverBg = Theme.PaperInk; hoverFrame = Theme.PaperInk; break;
                default:
                    bgColor = Theme.Hex("161D22"); frameColor = Theme.Hex("3A4952"); textColor = Theme.Text;
                    hoverBg = Theme.Hex("223038"); hoverFrame = Theme.Hex("8FA7B3"); break;
            }
            Apply();
        }

        public void SetText(string text) => Label.text = text;

        public void SetInteractable(bool on)
        {
            Interactable = on;
            Apply();
        }

        public void SetVisible(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        void Apply()
        {
            float h = Interactable ? hoverT : 0;
            float p = Pulse && Interactable ? (Mathf.Sin(pulse * 3.2f) * 0.5f + 0.5f) : 0;
            var bg = Color.Lerp(bgColor, hoverBg, Mathf.Max(h, p * 0.8f));
            var fr = Color.Lerp(frameColor, hoverFrame, Mathf.Max(h, p));
            float k = Interactable ? 1f : 0.32f;
            Bg.color = new Color(bg.r, bg.g, bg.b, bg.a * (Interactable ? 1f : 0.6f));
            Frame.color = new Color(fr.r, fr.g, fr.b, fr.a * k);
            Label.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * (Interactable ? 1f : 0.38f));
        }

        void Update()
        {
            float target = hover ? 1 : 0;
            hoverT = Mathf.MoveTowards(hoverT, target, UI.Dt * 8f);
            if (Pulse) pulse += UI.Dt;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            if (Interactable) UI.FireHover();
        }

        public void OnPointerExit(PointerEventData e) => hover = false;

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable || e.button != PointerEventData.InputButton.Left) return;
            UI.FireClick();
            onClick?.Invoke();
        }

        void OnDisable()
        {
            hover = false;
            hoverT = 0;
        }
    }

    /// <summary>Полоса значения (топливо, гавань, прогресс).</summary>
    public class UIBar : MonoBehaviour
    {
        public Image Back, Fill;
        public TextMeshProUGUI Label;
        float shown = -1;
        public float Target;
        public bool Smooth = true;
        Color fillColor;
        float flash;

        public static UIBar Create(Transform parent, Color fill, Color back, bool label)
        {
            var rt = UI.Node("Bar", parent);
            var b = rt.gameObject.AddComponent<UIBar>();
            b.Back = UI.Image(rt, "Back", back, Theme.Round, true);
            b.Back.rectTransform.Stretch();
            b.Fill = UI.Image(rt, "Fill", fill, Theme.White);
            b.Fill.rectTransform.Stretch(2, 2, 2, 2);
            b.Fill.type = Image.Type.Filled;
            b.Fill.fillMethod = Image.FillMethod.Horizontal;
            b.fillColor = fill;
            if (label)
            {
                b.Label = UI.Text(rt, "Label", "", Theme.Mono, 18, Theme.Text, TextAlignmentOptions.Center);
                b.Label.rectTransform.Stretch(0, 0, 0, 0);
            }
            return b;
        }

        public void SetColor(Color c) => fillColor = c;

        public void Flash() => flash = 1f;

        void Update()
        {
            if (shown < 0 || !Smooth) shown = Target;
            else shown = Mathf.MoveTowards(shown, Target, UI.Dt * 0.9f);
            Fill.fillAmount = Mathf.Clamp01(shown);
            flash = Mathf.MoveTowards(flash, 0, UI.Dt * 1.5f);
            Fill.color = Color.Lerp(fillColor, Color.white, flash * 0.7f);
        }
    }

    /// <summary>Плавное появление/исчезновение группы.</summary>
    public class Fader : MonoBehaviour
    {
        public CanvasGroup Group;
        public float Speed = 4f;
        public bool Visible { get; private set; }
        float delay;

        public static Fader On(Component c, bool visible = false)
        {
            var f = c.gameObject.GetComponent<Fader>();
            if (f == null) f = c.gameObject.AddComponent<Fader>();
            f.Group = UI.Group(c);
            f.SetInstant(visible);
            return f;
        }

        public void Show(float after = 0)
        {
            delay = after;
            Visible = true;
            gameObject.SetActive(true);
            Group.blocksRaycasts = true;
            Group.interactable = true;
        }

        public void Hide()
        {
            Visible = false;
            delay = 0;
            Group.blocksRaycasts = false;
            Group.interactable = false;
        }

        public void SetInstant(bool visible)
        {
            Visible = visible;
            Group.alpha = visible ? 1 : 0;
            Group.blocksRaycasts = visible;
            Group.interactable = visible;
            gameObject.SetActive(visible);
        }

        void Update()
        {
            if (delay > 0) { delay -= UI.Dt; return; }
            float target = Visible ? 1 : 0;
            Group.alpha = Mathf.MoveTowards(Group.alpha, target, UI.Dt * Speed);
            if (!Visible && Group.alpha <= 0.001f) gameObject.SetActive(false);
        }
    }
}
