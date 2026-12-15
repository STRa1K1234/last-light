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
    /// Радиоконсоль: экран-лог (фосфор, печать по символам) и пульт — приём сигнала, три темы,
    /// уточняющий вопрос, три проверки с прогрессом, решение. Состояние кнопок берётся из ядра каждый кадр.
    /// </summary>
    public class RadioPanel : MonoBehaviour
    {
        public event Action RadioPressed, AcceptPressed, GuidePressed, RefusePressed;
        public event Action<CheckType> CheckStarted;

        NightManager m;
        ContactSession shown;
        int consumed;
        readonly List<string> entries = new List<string>();

        ScrollText log;
        TextMeshProUGUI header, timer, hint, checksLabel, checkStatus, decisionNote;
        UIButton main;
        readonly Dictionary<TopicKind, UIButton> topics = new Dictionary<TopicKind, UIButton>();
        readonly Dictionary<CheckType, UIButton> checks = new Dictionary<CheckType, UIButton>();
        readonly List<UIButton> followButtons = new List<UIButton>();
        List<FollowUpData> followShown = new List<FollowUpData>();
        UIButton guide, refuse;
        UIBar checkBar;
        RectTransform followRow;
        Image screenGlow;
        float flicker, timerPulse;

        public static RadioPanel Create(RectTransform stage)
        {
            var root = UI.Node("Radio", stage).At(24, 652, 1160, 404);
            var p = root.gameObject.AddComponent<RadioPanel>();
            p.Build(root);
            return p;
        }

        void Build(RectTransform root)
        {
            var metal = ProcTex.Metal(512, 192, 5, Theme.Hex("161B1F"));
            var bg = UI.Raw(root, "Body", metal, Color.white);
            bg.rectTransform.Stretch();
            var frame = UI.Image(root, "Frame", Theme.A(Theme.Edge, 0.9f), Theme.RoundOutline, true);
            frame.rectTransform.Stretch();

            // ---- экран ----
            var screen = UI.Node("Screen", root).At(16, 16, 700, 372);
            UI.Image(screen, "Bezel", Theme.Hex("050606"), Theme.Round, true).rectTransform.Stretch(-6, -6, -6, -6);
            UI.Image(screen, "Glass", Theme.Hex("0B0D0B"), Theme.Round, true).rectTransform.Stretch();
            screenGlow = UI.Image(screen, "Glow", Theme.A(Theme.Phosphor, 0.05f), Theme.Soft);
            screenGlow.rectTransform.Stretch(-40, -40, -40, -40);

            header = UI.Text(screen, "Header", "", Theme.Mono, 17, Theme.AmberDim);
            header.rectTransform.At(16, 10, 520, 24);
            header.textWrappingMode = TextWrappingModes.NoWrap;
            timer = UI.Text(screen, "Timer", "", Theme.Mono, 17, Theme.AmberDim, TextAlignmentOptions.TopRight);
            timer.rectTransform.At(440, 10, 244, 24);
            UI.Image(screen, "Rule", Theme.A(Theme.Phosphor, 0.18f)).rectTransform.At(16, 38, 668, 1);

            log = ScrollText.Create(screen, "Log", Theme.Mono, 20, Theme.Phosphor);
            log.View.At(10, 44, 680, 318);
            log.TypeSpeed = 95;
            log.Text.lineSpacing = 4;

            var scan = UI.Raw(screen, "Scan", ProcTex.Scanlines(), Color.white);
            scan.rectTransform.Stretch();
            scan.uvRect = new Rect(0, 0, 700 / 4f, 372 / 4f);
            var vig = UI.Raw(screen, "Vignette", ProcTex.Vignette(128, 0.8f), new Color(0, 0, 0, 0.75f));
            vig.rectTransform.Stretch();

            // ---- пульт ----
            const float x0 = 736, w = 408;
            main = UI.Button(root, "Радио", BtnStyle.Primary, OnMain, 26);
            main.GetComponent<RectTransform>().At(x0, 16, w, 58);

            Label(root, "РАЗГОВОР", x0, 86);
            float tw = (w - 16) / 3f;
            int i = 0;
            foreach (TopicKind k in new[] { TopicKind.Route, TopicKind.Crew, TopicKind.Incident })
            {
                var kind = k;
                var b = UI.Button(root, TopicName(k), BtnStyle.Normal, () => OnTopic(kind), 21);
                b.GetComponent<RectTransform>().At(x0 + i * (tw + 8), 108, tw, 46);
                topics[k] = b;
                i++;
            }

            followRow = UI.Node("FollowRow", root).At(x0, 160, w, 46);
            for (int f = 0; f < 2; f++)
            {
                int idx = f;
                var b = UI.Button(followRow, "Уточнить", BtnStyle.Primary, () => OnFollow(idx), 17);
                followButtons.Add(b);
                b.SetVisible(false);
            }

            checksLabel = Label(root, "ПРОВЕРКИ", x0, 214);
            checkStatus = UI.Text(root, "CheckStatus", "", Theme.Mono, 15, Theme.Dim, TextAlignmentOptions.TopRight);
            checkStatus.rectTransform.At(x0 + 140, 214, w - 140, 20);
            checkStatus.textWrappingMode = TextWrappingModes.NoWrap;
            i = 0;
            foreach (CheckType c in new[] { CheckType.Registry, CheckType.Lamp, CheckType.Inspection })
            {
                var type = c;
                var b = UI.Button(root, CheckName(c), BtnStyle.Normal, () => OnCheck(type), 19);
                b.GetComponent<RectTransform>().At(x0 + i * (tw + 8), 236, tw, 54);
                checks[c] = b;
                i++;
            }
            checkBar = UIBar.Create(root, Theme.Amber, Theme.Hex("0C0F11"), false);
            checkBar.GetComponent<RectTransform>().At(x0, 298, w, 6);
            checkBar.Smooth = false;

            guide = UI.Button(root, "Провести", BtnStyle.Primary, () => GuidePressed?.Invoke(), 24);
            guide.GetComponent<RectTransform>().At(x0, 318, (w - 10) / 2, 58);
            refuse = UI.Button(root, "Отказать", BtnStyle.Danger, () => RefusePressed?.Invoke(), 24);
            refuse.GetComponent<RectTransform>().At(x0 + (w + 10) / 2, 318, (w - 10) / 2, 58);
            decisionNote = UI.Text(root, "DecisionNote", "", Theme.Mono, 14, Theme.Dim, TextAlignmentOptions.Top);
            decisionNote.rectTransform.At(x0, 380, w, 20);
            decisionNote.textWrappingMode = TextWrappingModes.NoWrap;

            hint = UI.Text(root, "Idle", "", Theme.Mono, 15, Theme.Faint);
            hint.gameObject.SetActive(false);
            Clear("Эфир пуст. Только шум прибоя.");
        }

        static TextMeshProUGUI Label(Transform root, string text, float x, float y)
        {
            var t = UI.Text(root, "Label " + text, text, Theme.Mono, 15, Theme.Faint);
            t.rectTransform.At(x, y, 200, 20);
            t.characterSpacing = 6;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public static string TopicName(TopicKind k) =>
            k == TopicKind.Route ? "Маршрут" : k == TopicKind.Crew ? "Экипаж" : "Происшествие";

        public static string CheckName(CheckType c) =>
            c == CheckType.Registry ? "Реестр\n<size=70%><color=#8C918D>10 с</color></size>"
            : c == CheckType.Lamp ? "Лампа\n<size=70%><color=#8C918D>10 с</color></size>"
            : "Осмотр\n<size=70%><color=#8C918D>5 с · −5 топл.</color></size>";

        public static string CheckShort(CheckType c) =>
            c == CheckType.Registry ? "Реестр" : c == CheckType.Lamp ? "Лампа" : "Осмотр";

        public static string CheckTitle(CheckType c) =>
            c == CheckType.Registry ? "Реестр" : c == CheckType.Lamp ? "Сигнальная лампа" : "Осмотр";

        public void Bind(NightManager manager)
        {
            m = manager;
            shown = null;
            Clear("Эфир пуст. Только шум прибоя.");
        }

        /// <summary>Пустой эфир между контактами.</summary>
        public void Clear(string idle)
        {
            shown = null;
            consumed = 0;
            entries.Clear();
            entries.Add($"<color={Theme.Rgb(Theme.Faint)}><i>{idle}</i></color>");
            log.ResetReveal();
            Render(true);
        }

        /// <summary>Вставить реплику хоррор-события после строки, которая его вызвала.</summary>
        public void OnHorror(HorrorEventData h)
        {
            Sync();
            if (string.IsNullOrEmpty(h.text)) return;
            if (h.kind == HorrorKind.Static)
                entries.Add($"<color={Theme.Rgb(Theme.Faint)}><i>[помехи] <mspace=0.62em>{Glitch(h.text)}</mspace></i></color>");
            else
                entries.Add($"<color={Theme.Rgb(Theme.Cold)}><i>{h.text}</i></color>");
            Render(false);
            flicker = 1;
        }

        static string Glitch(string s)
        {
            var sb = new StringBuilder();
            var rnd = new System.Random(s.Length * 31);
            foreach (char c in s)
            {
                if (c != ' ' && rnd.NextDouble() < 0.06) sb.Append("<alpha=#55>").Append(c).Append("<alpha=#FF>");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        void Sync()
        {
            var c = m?.Contact;
            if (c == null) return;
            if (c != shown)
            {
                shown = c;
                consumed = 0;
                entries.Clear();
                log.ResetReveal();
            }
            while (consumed < c.Log.Count) entries.Add(Format(c.Vessel, c.Log[consumed++]));
        }

        static string Format(VesselData v, RadioLine line)
        {
            switch (line.speaker)
            {
                case Speaker.Static:
                    return $"<color={Theme.Rgb(Theme.Faint)}><i>~ {line.text}</i></color>";
                case Speaker.Keeper:
                    return $"<color={Theme.Rgb(Theme.Cold)}>ТЫ: {line.text}</color>";
                case Speaker.System:
                    return $"<color={Theme.Rgb(Theme.Text)}>» {line.text}</color>";
                default:
                    return $"<color={Theme.Rgb(Theme.Amber)}>{v.callsign.ToUpperInvariant()}:</color> {line.text}";
            }
        }

        void Render(bool reset)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0) sb.Append("\n<size=40%>\n</size>");
                sb.Append(entries[i]);
            }
            log.SetText(sb.ToString(), reset);
        }

        // ---------- действия ----------

        void OnMain()
        {
            if (m == null) return;
            if (m.Phase == Phase.AwaitContact) RadioPressed?.Invoke();
            else if (m.Phase == Phase.Contact && m.Contact.State == ContactState.Hailing) AcceptPressed?.Invoke();
        }

        void OnTopic(TopicKind k)
        {
            if (m?.Contact == null || m.Contact.OpenTopic(k) == null) return;
            SoundBank.I?.Play(Sfx.Squelch, 0.5f);
        }

        void OnFollow(int idx)
        {
            if (m?.Contact == null || idx >= followShown.Count) return;
            if (m.Contact.AskFollowUp(followShown[idx])) SoundBank.I?.Play(Sfx.Squelch, 0.5f);
        }

        void OnCheck(CheckType c)
        {
            if (m?.Contact == null || !m.Contact.StartCheck(c)) return;
            CheckStarted?.Invoke(c);
        }

        // ---------- кадр ----------

        void Update()
        {
            if (m == null) return;
            int before = entries.Count;
            if (m.Contact != null && (m.Contact != shown || consumed < m.Contact.Log.Count))
            {
                bool fresh = m.Contact != shown;
                Sync();
                Render(fresh);
            }
            else if (before != entries.Count) Render(false);

            var c = (m.Phase == Phase.Contact || m.Phase == Phase.Guiding || m.Phase == Phase.VesselResult) ? m.Contact : null;
            bool active = c != null && c.State == ContactState.Active && m.Phase == Phase.Contact;

            // главная кнопка
            if (m.Phase == Phase.AwaitContact)
            {
                main.SetText("Радио");
                main.SetInteractable(true);
                main.Pulse = true;
            }
            else if (c != null && c.State == ContactState.Hailing)
            {
                main.SetText("Принять сигнал");
                main.SetInteractable(true);
                main.Pulse = true;
            }
            else
            {
                main.SetText(c == null ? "Радио" : c.State == ContactState.Active ? "На связи" : "Связь окончена");
                main.SetInteractable(false);
                main.Pulse = false;
            }

            // темы
            foreach (var kv in topics)
            {
                bool open = c != null && c.IsTopicOpen(kv.Key);
                kv.Value.SetInteractable(active && c.CanOpenTopic(kv.Key));
                kv.Value.SetText(open ? "<alpha=#88>" + TopicName(kv.Key) : TopicName(kv.Key));
            }

            // уточнения
            var fu = active ? c.AvailableFollowUps() : new List<FollowUpData>();
            if (!SameList(fu, followShown))
            {
                followShown = fu;
                float bw = fu.Count > 1 ? (408 - 8) / 2f : 408;
                for (int i = 0; i < followButtons.Count; i++)
                {
                    bool on = i < fu.Count;
                    followButtons[i].SetVisible(on);
                    if (!on) continue;
                    followButtons[i].GetComponent<RectTransform>().At(i * (bw + 8), 0, bw, 46);
                    followButtons[i].SetText("Уточнить: " + Short(fu[i].question, fu.Count > 1 ? 34 : 60));
                    followButtons[i].Pulse = true;
                }
                if (fu.Count > 0) SoundBank.I?.Play(Sfx.Chime, 0.35f);
            }
            foreach (var b in followButtons) b.SetInteractable(active && !c.Record.AskedFollowUp);

            // проверки
            foreach (var kv in checks)
            {
                bool canStart = active && c.CanStartCheck(kv.Key);
                kv.Value.SetInteractable(canStart);
                bool done = c != null && c.Record.checks.Contains(kv.Key);
                if (done) kv.Value.SetText(CheckShort(kv.Key) + (c.RunningCheck == kv.Key ? "\n<size=70%>идёт…</size>" : "\n<size=70%>проведено</size>"));
                else kv.Value.SetText(CheckName(kv.Key));
            }
            if (c != null && c.RunningCheck.HasValue)
            {
                checkBar.Target = 1 - c.CheckRemaining / Mathf.Max(0.01f, c.CheckDuration);
                checkStatus.text = $"{CheckTitle(c.RunningCheck.Value).ToUpperInvariant()} · {Mathf.CeilToInt(c.CheckRemaining)} с";
                checkStatus.color = Theme.Amber;
            }
            else
            {
                checkBar.Target = 0;
                checkStatus.color = Theme.Dim;
                if (c == null) checkStatus.text = "";
                else if (active && c.ChecksLeft > 0 && !c.Resources.CanAfford(CheckType.Inspection) && !c.Record.checks.Contains(CheckType.Inspection))
                    checkStatus.text = $"осталось {c.ChecksLeft} · на осмотр нет топлива";
                else checkStatus.text = c.ChecksLeft > 0 ? $"осталось {c.ChecksLeft} из {Rules.ChecksPerContact}" : "попытки исчерпаны";
            }
            SoundBank.I?.SetLoop(Loop.Teletype, c != null && c.RunningCheck == CheckType.Registry && m.Phase == Phase.Contact ? 0.35f : 0f);

            // решение
            guide.SetInteractable(active && c.CanGuide);
            refuse.SetInteractable(active && c.CanDecide);
            guide.SetText($"Провести <size=70%><color=#8C918D>· −{Rules.GuideMinFuel}</color></size>");
            if (active && c.RunningCheck.HasValue) decisionNote.text = "дождись результата проверки";
            else if (active && !c.Resources.CanStartGuide) decisionNote.text = $"для проводки нужно {Rules.GuideMinFuel} топлива";
            else if (active) decisionNote.text = "решение необратимо";
            else decisionNote.text = "";

            // шапка и таймер
            if (c != null)
            {
                header.text = $"2182 кГц · КОНТАКТ {m.ContactNumber}/{m.Night.vessels.Count} · «{c.Vessel.callsign.ToUpperInvariant()}»";
                if (c.State == ContactState.Hailing) { timer.text = "ВХОДЯЩИЙ"; timer.color = Theme.Amber; }
                else if (c.State == ContactState.Active && !c.HasTimer) { timer.text = "БЕЗ ТАЙМЕРА"; timer.color = Theme.AmberDim; }
                else if (c.State == ContactState.Active)
                {
                    int s = Mathf.CeilToInt(c.TimeLeft);
                    timer.text = $"РЕШЕНИЕ {s / 60}:{s % 60:00}";
                    bool low = c.TimeLeft < 30;
                    timerPulse += UI.Dt * (low ? 6 : 0);
                    timer.color = low ? Color.Lerp(Theme.Danger, Theme.Amber, Mathf.Sin(timerPulse) * 0.5f + 0.5f) : Theme.Amber;
                }
                else { timer.text = "РЕШЕНИЕ ПРИНЯТО"; timer.color = Theme.AmberDim; }
            }
            else
            {
                header.text = m.Phase == Phase.AwaitContact ? "2182 кГц · ВХОДЯЩИЙ СИГНАЛ" : "2182 кГц · ДЕЖУРНЫЙ ПРИЁМ";
                timer.text = "";
            }

            flicker = Mathf.MoveTowards(flicker, 0, UI.Dt * 2.5f);
            float glow = 0.05f + 0.03f * Mathf.Sin(Time.unscaledTime * 1.3f) + flicker * 0.25f * UnityEngine.Random.value;
            screenGlow.color = Theme.A(Theme.Phosphor, glow);
            log.Text.alpha = 1 - flicker * 0.35f * UnityEngine.Random.value;
        }

        static bool SameList(List<FollowUpData> a, List<FollowUpData> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.TrimEnd('?', '.', ' ');
            return s.Length <= max ? s + "?" : s.Substring(0, max - 1).TrimEnd() + "…?";
        }
    }
}
