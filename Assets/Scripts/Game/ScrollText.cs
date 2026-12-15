using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Прокручиваемый текст: маска, колесо мыши при наведении, опциональная «печать» по символам
    /// и автопрокрутка к последнему видимому символу.
    /// </summary>
    public class ScrollText : MonoBehaviour
    {
        public RectTransform View { get; private set; }
        public TextMeshProUGUI Text { get; private set; }

        /// <summary>Скорость печати, символов в секунду. 0 — текст виден сразу.</summary>
        public float TypeSpeed;
        public bool Follow = true;
        public float Padding = 6;

        float revealed;
        int total;
        float scroll, scrollTarget;
        bool userScrolled;
        float contentHeight;
        int lastChars = -1;

        /// <summary>Скорость с учётом настроек; 0 — сразу.</summary>
        float Speed => TypeSpeed * Settings.TextFactor;

        public bool Typing => Speed > 0 && revealed < total;

        public static ScrollText Create(Transform parent, string name, TMP_FontAsset font, float size, Color color)
        {
            var view = UI.Node(name, parent);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.sprite = Theme.White;
            hit.color = new Color(0, 0, 0, 0);
            hit.raycastTarget = true;
            var s = view.gameObject.AddComponent<ScrollText>();
            s.View = view;
            s.Text = UI.Text(view, "Text", "", font, size, color);
            var rt = s.Text.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, 0);
            rt.offsetMax = new Vector2(0, 0);
            return s;
        }

        /// <summary>Заменить текст. keepReveal — не печатать заново уже показанную часть.</summary>
        public void SetText(string text, bool resetScroll = false)
        {
            if (Text.text == text) return;
            Text.text = text;
            var rt = Text.rectTransform;
            float w = View.rect.width - 2 * Padding;
            rt.offsetMin = new Vector2(Padding, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-Padding, rt.offsetMax.y);
            Text.ForceMeshUpdate();
            total = Text.textInfo.characterCount;
            contentHeight = Text.GetPreferredValues(text, w, 0).y + Padding * 2;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, contentHeight);
            if (Speed <= 0) revealed = total;
            revealed = Mathf.Min(revealed, total);
            if (resetScroll) { scroll = scrollTarget = 0; userScrolled = false; }
            else userScrolled = false;
            lastChars = -1;
        }

        public void ResetReveal() { revealed = 0; scroll = scrollTarget = 0; userScrolled = false; }

        public void RevealAll() => revealed = total;

        void Update()
        {
            float dt = UI.Dt;
            if (Speed > 0 && revealed < total)
            {
                float backlog = total - revealed;
                float speed = Speed * (backlog > 400 ? 4f : backlog > 160 ? 2f : 1f);
                revealed = Mathf.Min(total, revealed + speed * dt);
            }
            int shown = Speed > 0 ? Mathf.FloorToInt(revealed) : 99999;
            if (shown != lastChars)
            {
                Text.maxVisibleCharacters = shown;
                lastChars = shown;
            }

            float viewH = View.rect.height;
            float maxScroll = Mathf.Max(0, contentHeight - viewH);

            var mouse = Mouse.current;
            if (mouse != null && RectTransformUtility.RectangleContainsScreenPoint(View, mouse.position.ReadValue(), null))
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    scrollTarget = Mathf.Clamp(scrollTarget - Mathf.Sign(wheel) * 60f, 0, maxScroll);
                    userScrolled = true;
                }
                if (mouse.leftButton.wasPressedThisFrame && Typing) RevealAll();
            }

            if (Follow && !userScrolled && total > 0)
            {
                int idx = Mathf.Clamp((Speed > 0 ? Mathf.FloorToInt(revealed) : total) - 1, 0, total - 1);
                var info = Text.textInfo;
                if (idx < info.characterInfo.Length)
                {
                    float bottom = -info.characterInfo[idx].descender + Padding * 2;
                    float target = Mathf.Max(0, bottom - viewH);
                    scrollTarget = Mathf.Clamp(Mathf.Max(scrollTarget, target), 0, maxScroll);
                }
            }
            scrollTarget = Mathf.Clamp(scrollTarget, 0, maxScroll);
            scroll = Mathf.Lerp(scroll, scrollTarget, 1 - Mathf.Exp(-dt * 12f));
            var rt = Text.rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, scroll - Padding);
        }
    }
}
