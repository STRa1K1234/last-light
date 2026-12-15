using System;
using System.Collections.Generic;
using System.Text;
using LastLight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Полноэкранные страницы (меню, вступление, брифинг, конец ночи, рассвет, подготовка, финал),
    /// карточка итога судна и модальные окна (подтверждение, пауза, правила).
    /// </summary>
    public class Screens : MonoBehaviour
    {
        public struct Art
        {
            public Texture2D Title, SeaNight, SeaNightB, Dawn;
        }

        Art art;

        // Страницы
        RectTransform pageRoot, pageStage, pageContent;
        RawImage pageBg;
        RawImage pageShade, pageGrain;
        Fader pageFader;
        CanvasGroup contentGroup;
        float bgTime, bgZoom = 1.06f;

        // Карточка итога
        RectTransform cardRoot, cardContent;
        Fader cardFader;

        // Модальное окно
        RectTransform modalRoot, modalContent;
        Fader modalFader;
        Action modalCancel;

        int token;
        Texture2D shadeLeft, shadeFlat, grain;
        readonly Dictionary<Vector2Int, Texture2D> papers = new Dictionary<Vector2Int, Texture2D>();

        public bool PageVisible => pageFader.Visible;
        public bool CardVisible => cardFader.Visible;
        public bool ModalOpen => modalFader.Visible;

        public static Screens Create(RectTransform canvas, RectTransform stage, Art art)
        {
            var go = UI.Node("Screens", canvas).Stretch();
            var s = go.gameObject.AddComponent<Screens>();
            s.art = art;
            s.Build(canvas, stage);
            return s;
        }

        void Build(RectTransform canvas, RectTransform stage)
        {
            shadeLeft = ProcTex.Make(256, 4, (x, y) =>
            {
                float u = x / 255f;
                float a = Mathf.Lerp(0.92f, 0.15f, Mathf.SmoothStep(0.15f, 0.85f, u));
                return new Color(0.01f, 0.015f, 0.02f, a);
            });
            shadeFlat = ProcTex.Make(4, 4, (x, y) => new Color(0.01f, 0.015f, 0.02f, 1f));
            grain = ProcTex.Grain(256, 9);

            // Карточка — поверх рабочего места, внутри сцены 1920×1080.
            cardRoot = UI.Node("ResultCard", stage).Stretch();
            var cdim = cardRoot.gameObject.AddComponent<Image>();
            cdim.sprite = Theme.White;
            cdim.color = new Color(0, 0, 0, 0.38f);
            cdim.raycastTarget = true;
            cardContent = UI.Node("Content", cardRoot).At(284, 170, 640, 372);
            cardFader = Fader.On(cardRoot);

            // Страницы — на весь холст.
            pageRoot = UI.Node("Pages", transform).Stretch();
            var block = pageRoot.gameObject.AddComponent<Image>();
            block.sprite = Theme.White;
            block.color = Theme.Ink;
            block.raycastTarget = true;
            pageBg = UI.Raw(pageRoot, "Bg", null, Color.white);
            pageBg.rectTransform.anchorMin = pageBg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            var fit = pageBg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1344f / 768f;
            pageShade = UI.Raw(pageRoot, "Shade", shadeLeft, Color.white);
            pageShade.rectTransform.Stretch();
            var vig = UI.Raw(pageRoot, "Vignette", ProcTex.Vignette(256, 0.85f), Color.white);
            vig.rectTransform.Stretch();
            pageGrain = UI.Raw(pageRoot, "Grain", grain, new Color(1, 1, 1, 0.06f));
            pageGrain.rectTransform.Stretch();
            pageStage = UI.Node("Stage", pageRoot).Center(1920, 1080);
            pageContent = UI.Node("Content", pageStage).Stretch();
            contentGroup = UI.Group(pageContent);
            pageFader = Fader.On(pageRoot);
            pageFader.Speed = 2.5f;

            // Модальные окна — выше всего.
            modalRoot = UI.Overlay(transform, "Modal", 0.66f);
            modalContent = UI.Node("Content", modalRoot).Stretch();
            modalFader = Fader.On(modalRoot);
            modalFader.Speed = 8f;
        }

        void Update()
        {
            float dt = UI.Dt;
            bgTime += dt;
            float z = Mathf.Lerp(1f, bgZoom, 0.5f - 0.5f * Mathf.Cos(bgTime * 0.035f));
            pageBg.rectTransform.localScale = new Vector3(z, z, 1);
            pageGrain.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, 4f, 2.3f);
            contentGroup.alpha = Mathf.MoveTowards(contentGroup.alpha, 1f, dt * 1.8f);
        }

        // ───────────────────────── общие детали ─────────────────────────

        static TextMeshProUGUI T(Transform p, float x, float y, float w, float h, string text, TMP_FontAsset font, float size,
            Color color, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var t = UI.Text(p, "T", text, font, size, color, align);
            t.rectTransform.At(x, y, w, h);
            return t;
        }

        UIButton B(Transform p, string label, BtnStyle style, float x, float y, float w, float h, Action a, float fs = 26)
        {
            int my = token;
            var b = UI.Button(p, label, style, () => { if (my == token) a?.Invoke(); }, fs);
            b.GetComponent<RectTransform>().At(x, y, w, h);
            return b;
        }

        RawImage PaperPanel(Transform p, float x, float y, float w, float h, int seed)
        {
            var key = new Vector2Int((int)w, (int)h + seed * 10000);
            if (!papers.TryGetValue(key, out var tex))
            {
                tex = ProcTex.Paper(Mathf.Max(64, (int)(w / 2)), Mathf.Max(64, (int)(h / 2)), seed, Theme.Paper, 0.45f);
                papers[key] = tex;
            }
            var shadow = UI.Image(p, "Shadow", new Color(0, 0, 0, 0.45f), Theme.Soft);
            shadow.rectTransform.At(x - 18, y - 10, w + 36, h + 40);
            var img = UI.Raw(p, "Paper", tex, Color.white);
            img.rectTransform.At(x, y, w, h);
            return img;
        }

        Image DarkPanel(Transform p, float x, float y, float w, float h)
        {
            var bg = UI.Image(p, "Panel", new Color(0.035f, 0.045f, 0.055f, 1f), Theme.Round, true);
            bg.rectTransform.At(x, y, w, h);
            var fr = UI.Image(bg.transform, "Frame", Theme.A(Theme.Edge, 1f), Theme.RoundOutline, true);
            fr.rectTransform.Stretch();
            return bg;
        }

        void BeginPage(Texture2D bg, Color tint, bool leftShade, float shadeAlpha = 1f)
        {
            token++;
            for (int i = pageContent.childCount - 1; i >= 0; i--) Destroy(pageContent.GetChild(i).gameObject);
            contentGroup.alpha = 0;
            pageBg.texture = bg;
            pageBg.color = bg != null ? tint : Color.clear;
            pageShade.texture = leftShade ? shadeLeft : shadeFlat;
            pageShade.color = new Color(1, 1, 1, shadeAlpha);
            bgTime = 0;
            if (!pageFader.Visible) pageFader.Show();
            SoundBank.I?.Ui(Sfx.Paper, 0.6f);
        }

        public void HidePage()
        {
            token++;
            if (pageFader.Visible) pageFader.Hide();
        }

        // ───────────────────────── страницы ─────────────────────────

        public void ShowMenu(bool canContinue, string continueNote, Action onNew, Action onContinue, Action onHelp, Action onQuit)
        {
            BeginPage(art.Title, Color.white, true, 0.95f);
            var c = pageContent;
            var t = T(c, 150, 230, 1100, 140, "ПОСЛЕДНИЙ СВЕТ", Theme.SerifBold, 104, Theme.Beam);
            t.characterSpacing = 3;
            T(c, 156, 372, 1000, 44, "Last Light · камерный хоррор о маяке", Theme.SerifItalic, 30, Theme.Dim);
            var rule = UI.Image(c, "Rule", Theme.A(Theme.Amber, 0.5f));
            rule.rectTransform.At(156, 436, 120, 2);

            float y = 490;
            B(c, "Новая игра", BtnStyle.Primary, 156, y, 400, 62, onNew, 28);
            y += 78;
            if (canContinue)
            {
                B(c, "Продолжить", BtnStyle.Normal, 156, y, 400, 62, onContinue, 28);
                T(c, 576, y, 400, 62, continueNote ?? "", Theme.Mono, 17, Theme.Dim, TextAlignmentOptions.MidlineLeft);
                y += 78;
            }
            B(c, "Как играть", BtnStyle.Normal, 156, y, 400, 62, onHelp, 28);
            y += 78;
            B(c, "Настройки", BtnStyle.Normal, 156, y, 400, 62, () => ShowSettings(null), 28);
            y += 78;
            B(c, "Выход", BtnStyle.Ghost, 156, y, 400, 62, onQuit, 26);

            T(c, 156, 990, 1200, 30, "16+ · Мышь: всё управление · Esc: пауза · Проект курса «Разработка игр на Unity»",
                Theme.Mono, 15, Theme.Faint);
        }

        public void ShowIntro(string title, string text, Action onNext)
        {
            BeginPage(art.SeaNightB, new Color(0.55f, 0.6f, 0.66f), false, 0.72f);
            var c = pageContent;
            T(c, 460, 150, 1000, 40, "ЗАПИСЬ В ВАХТЕННОМ ЖУРНАЛЕ", Theme.Mono, 17, Theme.AmberDim, TextAlignmentOptions.Center).characterSpacing = 5;
            T(c, 460, 196, 1000, 80, title, Theme.SerifBold, 54, Theme.Beam, TextAlignmentOptions.Center);
            var s = ScrollText.Create(c, "Intro", Theme.Serif, 30, Theme.Text);
            s.View.At(460, 300, 1000, 540);
            s.Follow = true;
            s.TypeSpeed = 75;
            s.Text.lineSpacing = 12;
            s.SetText(text, true);
            s.ResetReveal();
            UIButton btn = null;
            btn = B(c, "Заступить на вахту", BtnStyle.Primary, 760, 880, 400, 64, () =>
            {
                if (s.Typing) { s.RevealAll(); return; }
                onNext?.Invoke();
            }, 28);
        }

        public void ShowBriefing(NightData n, List<string> callbacks, bool firstNight, Action onStart)
        {
            BeginPage(art.SeaNight, new Color(0.62f, 0.68f, 0.74f), true, 0.9f);
            var c = pageContent;
            T(c, 150, 150, 800, 36, $"НОЧЬ {n.number} ИЗ {Rules.Nights}", Theme.Mono, 20, Theme.Amber).characterSpacing = 6;
            T(c, 150, 190, 860, 90, n.title, Theme.SerifBold, 68, Theme.Beam);

            var sb = new StringBuilder();
            if (callbacks != null && callbacks.Count > 0)
            {
                sb.Append($"<color={Theme.Rgb(Theme.Dim)}><size=20>ВЧЕРА</size></color>\n");
                foreach (var cb in callbacks) sb.Append(cb).Append("\n\n");
            }
            sb.Append($"<color={Theme.Rgb(Theme.Dim)}><size=20>СООБЩЕНИЕ ПОРТА</size></color>\n");
            sb.Append(n.warning);
            if (firstNight)
                sb.Append($"\n\n<i><color={Theme.Rgb(Theme.Cold)}>Первой выйдет на связь «Чайка». С ней можно не спешить: таймера нет, пульт подскажет, что делать.</color></i>");
            var s = ScrollText.Create(c, "Brief", Theme.Serif, 27, Theme.Text);
            s.View.At(150, 310, 860, 560);
            s.Follow = false;
            s.Text.lineSpacing = 8;
            s.SetText(sb.ToString(), true);

            PaperPanel(c, 1110, 150, 640, 760, 31 + n.number);
            T(c, 1150, 186, 560, 36, "ПАМЯТКА СМОТРИТЕЛЯ", Theme.Mono, 20, Theme.PaperDim).characterSpacing = 4;
            T(c, 1150, 236, 560, 30, "Код сигнальной лампы на эту ночь", Theme.SerifItalic, 22, Theme.PaperDim);
            T(c, 1150, 268, 560, 86, n.lampCode, Theme.SerifBold, 72, Theme.PaperInk);
            T(c, 1150, 356, 330, 40, "Прошлый код, больше не действует:", Theme.Serif, 22, Theme.PaperRed,
                TextAlignmentOptions.MidlineLeft);
            T(c, 1490, 352, 220, 46, $"<s>{n.oldLampCode}</s>", Theme.SerifBold, 38, Theme.PaperRed,
                TextAlignmentOptions.MidlineLeft);
            var signs = new StringBuilder();
            signs.Append("<b>Признаки подражателя</b>\n");
            foreach (var sg in n.signs) signs.Append("— ").Append(sg).Append('\n');
            var ss = ScrollText.Create(c, "Signs", Theme.Serif, 22, Theme.PaperInk);
            ss.View.At(1150, 412, 570, 470);
            ss.Follow = false;
            ss.Text.lineSpacing = 6;
            ss.SetText(signs.ToString(), true);

            B(c, "Заступить на смену", BtnStyle.Primary, 150, 920, 440, 66, onStart, 28);
            T(c, 610, 920, 480, 66, "Памятка всегда открыта в журнале", Theme.SerifItalic, 21, Theme.Dim, TextAlignmentOptions.MidlineLeft);
        }

        public void ShowNightEnd(NightManager m, Action onNext)
        {
            BeginPage(art.SeaNightB, new Color(0.4f, 0.45f, 0.52f), false, 0.78f);
            var c = pageContent;
            var n = m.Night;
            T(c, 460, 230, 1000, 40, $"НОЧЬ {n.number}", Theme.Mono, 20, Theme.Amber, TextAlignmentOptions.Center).characterSpacing = 6;
            T(c, 460, 276, 1000, 80, "Эфир затих", Theme.SerifBold, 64, Theme.Beam, TextAlignmentOptions.Center);
            T(c, 460, 370, 1000, 70, "Туман лёг на рифы. До рассвета никто больше не выйдет на связь — остаётся ждать, что принесёт утро.",
                Theme.SerifItalic, 25, Theme.Dim, TextAlignmentOptions.Center);
            float y = 480;
            foreach (var v in n.vessels)
            {
                var rec = m.Journal.Has(v.id) ? m.Journal.Get(v.id) : null;
                string outcome = OutcomeShort(rec);
                T(c, 560, y, 380, 44, $"«{v.callsign}»", Theme.SerifBold, 28, Theme.Text, TextAlignmentOptions.MidlineRight);
                T(c, 970, y, 420, 44, outcome, Theme.Serif, 26, OutcomeColor(rec), TextAlignmentOptions.MidlineLeft);
                y += 52;
            }
            B(c, "Встретить рассвет", BtnStyle.Primary, 760, 800, 400, 64, onNext, 28);
        }

        public static string OutcomeShort(VesselRecord r)
        {
            if (r == null) return "нет связи";
            switch (r.Outcome)
            {
                case VesselOutcome.Arrived: return "вошло в гавань";
                case VesselOutcome.Refused: return "получило отказ";
                case VesselOutcome.Fog: return "пропало в тумане";
                case VesselOutcome.Lost: return "не дошло";
                default: return "—";
            }
        }

        static Color OutcomeColor(VesselRecord r)
        {
            if (r == null) return Theme.Dim;
            switch (r.Outcome)
            {
                case VesselOutcome.Arrived: return Theme.Amber;
                case VesselOutcome.Lost: return Theme.Danger;
                default: return Theme.Dim;
            }
        }

        public void ShowDawn(DawnReport r, Action onNext)
        {
            bool fallen = r.harborAfter <= 0;
            BeginPage(art.Dawn, fallen ? new Color(0.62f, 0.4f, 0.36f) : new Color(0.62f, 0.66f, 0.7f), true, 1f);
            var c = pageContent;
            T(c, 150, 130, 900, 36, $"РАССВЕТ ПОСЛЕ НОЧИ {r.night}", Theme.Mono, 20, Theme.Amber).characterSpacing = 6;
            T(c, 150, 170, 900, 80, "Отчёт порта", Theme.SerifBold, 64, Theme.Beam);

            var sb = new StringBuilder();
            foreach (var line in r.lines) sb.Append(line).Append("\n\n");
            if (r.incidents > 0)
                sb.Append($"<color={Theme.Rgb(Theme.Danger)}>Инциденты в гавани: {r.incidents}. Ущерб: −{Mathf.RoundToInt(r.damage)}.</color>\n\n");
            if (fallen)
                sb.Append($"<b><color={Theme.Rgb(Theme.Danger)}>Гавань больше не держится.</color></b>");
            var s = ScrollText.Create(c, "Report", Theme.Serif, 26, Theme.Text);
            s.View.At(150, 280, 880, 560);
            s.Follow = false;
            s.Text.lineSpacing = 6;
            s.SetText(sb.ToString().TrimEnd(), true);

            PaperPanel(c, 1130, 130, 620, r.nextWarning != null ? 780 : 420, 77 + r.night);
            T(c, 1170, 166, 540, 34, "СВОДКА", Theme.Mono, 20, Theme.PaperDim).characterSpacing = 4;
            var st = new StringBuilder();
            st.Append($"Суда в гавани: <b>{r.rescuedVessels}</b>\n");
            st.Append($"Из них с людьми: <b>{r.rescuedPeople}</b>\n");
            st.Append($"Не дошли или не допущены: <b>{r.lostVessels}</b>\n");
            st.Append($"Гавань: <b>{Mathf.RoundToInt(r.harborAfter)}</b> / 100\n");
            st.Append($"Топливо: <b>{Mathf.RoundToInt(r.fuelAfter)}</b> / 100");
            T(c, 1170, 212, 540, 220, st.ToString(), Theme.Serif, 25, Theme.PaperInk).lineSpacing = 10;
            if (r.nextWarning != null)
            {
                var rule = UI.Image(c, "Rule", Theme.A(Theme.PaperDim, 0.5f));
                rule.rectTransform.At(1170, 470, 540, 2);
                T(c, 1170, 490, 540, 34, "НОВОЕ ПРЕДУПРЕЖДЕНИЕ", Theme.Mono, 20, Theme.PaperRed).characterSpacing = 4;
                var w = ScrollText.Create(c, "Warn", Theme.Serif, 23, Theme.PaperInk);
                w.View.At(1166, 530, 556, 360);
                w.Follow = false;
                w.SetText(r.nextWarning, true);
            }
            B(c, "Дальше", BtnStyle.Primary, 150, 920, 360, 66, onNext, 28);
        }

        public void ShowPrep(ResourceState res, int nextNight, Action<PrepChoice> onChoose)
        {
            BeginPage(art.Dawn, new Color(0.55f, 0.6f, 0.66f), false, 0.8f);
            var c = pageContent;
            T(c, 360, 170, 1200, 36, $"ДО НОЧИ {nextNight}", Theme.Mono, 20, Theme.Amber, TextAlignmentOptions.Center).characterSpacing = 6;
            T(c, 360, 212, 1200, 80, "Одно дело до темноты", Theme.SerifBold, 62, Theme.Beam, TextAlignmentOptions.Center);
            T(c, 360, 300, 1200, 40, "Рук хватит только на что-то одно. Выбор нельзя отменить.", Theme.SerifItalic, 25, Theme.Dim, TextAlignmentOptions.Center);

            float fuelAfter = Mathf.Min(Rules.MaxFuel, res.Fuel + Rules.RefuelAmount);
            float harborAfter = Mathf.Min(Rules.MaxHarbor, res.Harbor + Rules.FortifyAmount);
            Card(c, 380, 390, "Заправить маяк", $"+{Rules.RefuelAmount} топлива",
                $"Топливо: {Mathf.RoundToInt(res.Fuel)} → <b>{Mathf.RoundToInt(fuelAfter)}</b>",
                "Хватит на осмотры и долгие проводки.", Theme.Amber, () => onChoose(PrepChoice.Refuel));
            Card(c, 990, 390, "Укрепить гавань", $"+{Rules.FortifyAmount} к прочности",
                $"Гавань: {Mathf.RoundToInt(res.Harbor)} → <b>{Mathf.RoundToInt(harborAfter)}</b>",
                "Баррикады и дежурства на причалах переживут одну ошибку.", Theme.Cold, () => onChoose(PrepChoice.Fortify));
        }

        void Card(Transform c, float x, float y, string title, string gain, string change, string note, Color accent, Action pick)
        {
            var b = B(c, "", BtnStyle.Normal, x, y, 550, 380, pick);
            var rt = b.transform;
            T(rt, 40, 40, 470, 60, title, Theme.SerifBold, 42, Theme.Beam);
            T(rt, 40, 110, 470, 40, gain, Theme.Mono, 26, accent);
            T(rt, 40, 170, 470, 40, change, Theme.Serif, 28, Theme.Text);
            T(rt, 40, 230, 470, 90, note, Theme.SerifItalic, 23, Theme.Dim);
        }

        public void ShowEnding(EndingResult e, Action onMenu)
        {
            Texture2D tex; Color tint;
            switch (e.kind)
            {
                case EndingKind.Evacuation: tex = art.Dawn; tint = new Color(1f, 0.92f, 0.8f); break;
                case EndingKind.TooLittleLight: tex = art.SeaNight; tint = new Color(0.72f, 0.78f, 0.88f); break;
                case EndingKind.EmptyHarbor: tex = art.Dawn; tint = new Color(0.36f, 0.38f, 0.4f); break;
                default: tex = art.Title; tint = new Color(0.85f, 0.42f, 0.36f); break;
            }
            BeginPage(tex, tint, false, 0.8f);
            var c = pageContent;
            T(c, 360, 120, 1200, 36, "ФИНАЛ", Theme.Mono, 20, Theme.Amber, TextAlignmentOptions.Center).characterSpacing = 8;
            T(c, 360, 162, 1200, 100, e.title, Theme.SerifBold, 80, Theme.Beam, TextAlignmentOptions.Center);

            var sb = new StringBuilder();
            sb.Append(e.text);
            if (!string.IsNullOrEmpty(e.echoLine))
                sb.Append($"\n\n<i><color={Theme.Rgb(Theme.Cold)}>{e.echoLine}</color></i>");
            if (!string.IsNullOrEmpty(e.incidentsLine))
                sb.Append("\n\n").Append(e.incidentsLine);
            var s = ScrollText.Create(c, "Text", Theme.Serif, 28, Theme.Text);
            s.View.At(410, 290, 1100, 500);
            s.Follow = true;
            s.TypeSpeed = 60;
            s.Text.alignment = TextAlignmentOptions.Top;
            s.Text.lineSpacing = 8;
            s.SetText(sb.ToString(), true);
            s.ResetReveal();

            string stats = $"В гавани {e.rescuedVessels} из 6 своих судов  ·  с людьми {e.rescuedPeople}  ·  " +
                           $"не дошли или не допущены {e.lostVessels}  ·  инциденты {e.incidents}  ·  гавань {Mathf.RoundToInt(e.harbor)}";
            T(c, 260, 820, 1400, 40, stats, Theme.Mono, 18, Theme.Dim, TextAlignmentOptions.Center);
            B(c, "В главное меню", BtnStyle.Primary, 760, 900, 400, 64, () =>
            {
                if (s.Typing) { s.RevealAll(); return; }
                onMenu?.Invoke();
            }, 28);
        }

        // ───────────────────────── карточка итога ─────────────────────────

        public void ShowResult(VesselData v, VesselRecord rec, int contactNumber, bool lastOfNight, Action onNext)
        {
            token++;
            for (int i = cardContent.childCount - 1; i >= 0; i--) Destroy(cardContent.GetChild(i).gameObject);
            var c = cardContent;
            DarkPanel(c, 0, 0, 640, 372);
            T(c, 32, 26, 576, 30, $"КОНТАКТ {contactNumber} / {Rules.VesselsPerNight} · ИТОГ", Theme.Mono, 17, Theme.Dim).characterSpacing = 3;
            T(c, 32, 60, 576, 56, $"«{v.callsign}»", Theme.SerifBold, 44, Theme.Beam);
            string head, body;
            Color hc;
            switch (rec.Outcome)
            {
                case VesselOutcome.Arrived:
                    head = "Судно вошло в гавань.";
                    body = $"Заявленный груз: {LowerFirst(v.cargoText)}\nЧто оно привезло на самом деле, станет ясно на рассвете.";
                    hc = Theme.Amber; break;
                case VesselOutcome.Refused:
                    head = "Луч остался погашен.";
                    body = "Огни судна медленно уходят обратно в туман. Решение записано в журнал.";
                    hc = Theme.Text; break;
                case VesselOutcome.Fog:
                    head = "Сигнал утонул в тумане.";
                    body = "Решение не было принято вовремя. Судно больше не выходит на связь — это засчитано как отказ.";
                    hc = Theme.Dim; break;
                default:
                    head = rec.guideResult == GuideResult.TimedOut ? "Судно не успело дойти." : "Судно потеряло свет.";
                    body = rec.guideResult == GuideResult.TimedOut
                        ? "Отведённое на проводку время вышло. Огни растворились у рифов."
                        : "Пять секунд темноты — и огни ушли на камни.";
                    hc = Theme.Danger; break;
            }
            T(c, 32, 128, 576, 40, head, Theme.Serif, 28, hc);
            T(c, 32, 176, 576, 110, body, Theme.Serif, 22, Theme.Dim).lineSpacing = 4;
            B(cardContent, lastOfNight ? "Закончить ночь" : "Ждать следующий сигнал", BtnStyle.Primary, 32, 292, 576, 56, onNext, 24);
            cardFader.Show();
        }

        public void HideResult()
        {
            if (cardFader.Visible) cardFader.Hide();
        }

        static string LowerFirst(string s) =>
            string.IsNullOrEmpty(s) ? "—" : char.ToLowerInvariant(s[0]) + s.Substring(1);

        // ───────────────────────── модальные окна ─────────────────────────

        void BeginModal(Action onCancel)
        {
            token++;
            for (int i = modalContent.childCount - 1; i >= 0; i--) Destroy(modalContent.GetChild(i).gameObject);
            modalCancel = onCancel;
            modalFader.Show();
        }

        public void CloseModal()
        {
            token++;
            modalCancel = null;
            if (modalFader.Visible) modalFader.Hide();
        }

        /// <summary>Esc в модальном окне.</summary>
        public void CancelModal()
        {
            var a = modalCancel;
            CloseModal();
            a?.Invoke();
        }

        public void Confirm(string title, string body, string ok, BtnStyle style, Action onOk, Action onCancel = null)
        {
            BeginModal(onCancel);
            var p = UI.Node("Dialog", modalContent).Center(700, 340);
            DarkPanel(p, 0, 0, 700, 340);
            T(p, 40, 34, 620, 50, title, Theme.SerifBold, 36, Theme.Beam);
            T(p, 40, 96, 620, 140, body, Theme.Serif, 23, Theme.Text).lineSpacing = 4;
            B(p, ok, style, 40, 254, 300, 58, () => { CloseModal(); onOk?.Invoke(); }, 24);
            B(p, "Отмена", BtnStyle.Ghost, 360, 254, 300, 58, () => { CloseModal(); onCancel?.Invoke(); }, 24);
            SoundBank.I?.Ui(Sfx.Confirm, 0.6f);
        }

        public void ShowPause(Action onResume, Action onHelp, Action onMenu, Action onQuit)
        {
            BeginModal(onResume);
            var p = UI.Node("Pause", modalContent).Center(560, 636);
            DarkPanel(p, 0, 0, 560, 636);
            T(p, 0, 40, 560, 64, "Пауза", Theme.SerifBold, 54, Theme.Beam, TextAlignmentOptions.Center);
            T(p, 40, 110, 480, 60, "Таймеры, суда и расход топлива остановлены.", Theme.SerifItalic, 22, Theme.Dim, TextAlignmentOptions.Center);
            float y = 196;
            B(p, "Продолжить", BtnStyle.Primary, 80, y, 400, 60, () => { CloseModal(); onResume?.Invoke(); }, 26); y += 76;
            B(p, "Как играть", BtnStyle.Normal, 80, y, 400, 60, () => { CloseModal(); onHelp?.Invoke(); }, 26); y += 76;
            B(p, "Настройки", BtnStyle.Normal, 80, y, 400, 60,
                () => ShowSettings(() => ShowPause(onResume, onHelp, onMenu, onQuit)), 26); y += 76;
            B(p, "В главное меню", BtnStyle.Normal, 80, y, 400, 60, () => { CloseModal(); onMenu?.Invoke(); }, 26); y += 76;
            B(p, "Выйти из игры", BtnStyle.Ghost, 80, y, 400, 60, () => { CloseModal(); onQuit?.Invoke(); }, 24);
        }

        /// <summary>Окно настроек. onClose вызывается после «Готово» или Esc.</summary>
        public void ShowSettings(Action onClose)
        {
            BeginModal(onClose);
            var p = UI.Node("Settings", modalContent).Center(900, 600);
            DarkPanel(p, 0, 0, 900, 600);
            T(p, 48, 36, 804, 60, "Настройки", Theme.SerifBold, 48, Theme.Beam);
            float y = 128;
            Row(p, y, "Громкость", Settings.VolumeNames, Settings.Volume,
                v => { Settings.SetVolume(v); SoundBank.I?.Ui(Sfx.BeepShort, 0.8f); }, onClose);
            y += 92;
            Row(p, y, "Экран", new[] { "Полный экран", "В окне" }, Settings.Fullscreen ? 0 : 1,
                v => Settings.SetFullscreen(v == 0), onClose);
            y += 92;
            Row(p, y, "Скорость текста", Settings.TextNames, Settings.TextSpeed, Settings.SetTextSpeed, onClose);
            y += 92;
            Row(p, y, "Отклик луча", Settings.BeamNames, Settings.Beam, Settings.SetBeam, onClose);
            T(p, 48, y + 70, 804, 40, "«Плавно» — луч догоняет мышь с инерцией, «Резко» — почти сразу.",
                Theme.SerifItalic, 19, Theme.Faint);
            B(p, "Готово", BtnStyle.Primary, 250, 512, 400, 60, () => { CloseModal(); onClose?.Invoke(); }, 26);
        }

        void Row(Transform p, float y, string label, string[] names, int current, Action<int> set, Action onClose)
        {
            T(p, 48, y, 280, 60, label, Theme.Serif, 26, Theme.Text, TextAlignmentOptions.MidlineLeft);
            float x = 330, w = 522f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int v = i;
                B(p, names[i], i == current ? BtnStyle.Primary : BtnStyle.Ghost, x + i * w, y + 4, w - 8, 52, () =>
                {
                    if (v == current) return;
                    set(v);
                    ShowSettings(onClose);
                }, 20);
            }
        }

        public void ShowHelp(Action onClose)
        {
            BeginModal(onClose);
            var p = UI.Node("Help", modalContent).Center(1180, 860);
            DarkPanel(p, 0, 0, 1180, 860);
            T(p, 48, 36, 1084, 60, "Как играть", Theme.SerifBold, 48, Theme.Beam);
            var s = ScrollText.Create(p, "Rules", Theme.Serif, 23, Theme.Text);
            s.View.At(48, 110, 1090, 640);
            s.Follow = false;
            s.Text.lineSpacing = 4;
            s.SetText(HelpText, true);
            B(p, "Понятно", BtnStyle.Primary, 390, 772, 400, 60, () => { CloseModal(); onClose?.Invoke(); }, 26);
        }

        static string H(string s) => $"<color={Theme.Rgb(Theme.Amber)}><b>{s}</b></color>";

        static readonly string HelpText =
            H("Смена") + "\nТри ночи, по три судна за ночь. Суда выходят на связь по очереди. Каждое нужно либо провести лучом к гавани, либо оставить в тумане. Часть голосов в эфире — подражатели: они копируют экипажи и ищут путь на берег.\n\n" +
            H("Контакт") + "\nНажми «Радио» или отметку на схеме, затем «Принять сигнал». С этого момента идут 150 секунд на решение — время не останавливается, пока ты читаешь журнал. Если не решить, судно теряется в тумане (это отказ).\n\n" +
            H("Вопросы") + "\nТри темы: маршрут, экипаж, происшествие. Каждую можно открыть один раз. Если найдено противоречие, появится уточняющий вопрос — задать можно только один на судно.\n\n" +
            H("Проверки") + "\nДве на судно, один способ нельзя повторить, попытка тратится сразу.\n— Реестр (10 с): позывной, маршрут, дата последнего выхода.\n— Сигнальная лампа (10 с): судно отвечает серией; сверь её с кодом ночи в памятке.\n— Осмотр (5 с, −5 топлива): огни, флаг, отражение.\n\n" +
            H("Журнал") + "\nКарточка судна собирает ответы и результаты проверок. Отметка «доверяю/подозреваю» — только для тебя. Памятка содержит код лампы и признаки подражателей; она обновляется перед каждой ночью.\n\n" +
            H("Проводка") + "\nНужно не меньше 20 топлива. Мышь поворачивает луч, удержание левой кнопки включает свет (2 топлива в секунду). Держи судно в луче 10 секунд. Пять секунд подряд в темноте или 30 секунд на всю проводку — и судно потеряно.\n\n" +
            H("Груз и гавань") + "\nЛюди — +1 к спасённым, топливо — +30, материалы — +15 к гавани. Подражатель ничего не привозит, а на рассвете бьёт по гавани на 40. Если гавань упадёт до нуля, игра окончена. Перед второй и третьей ночью выбери: заправить маяк (+50) или укрепить гавань (+20).\n\n" +
            H("Финал") + "\nПосле третьего рассвета: четыре своих судна в гавани и больше — эвакуация. Меньше — слишком мало света.\n\n" +
            H("Управление") + "\nЛевая кнопка мыши — всё. Колесо — прокрутка журнала и эфира. Esc — пауза.";
    }
}
