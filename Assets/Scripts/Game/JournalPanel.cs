using System.Text;
using LastLight.Core;
using TMPro;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>
    /// Бумажный журнал смотрителя: карточка текущего судна (ответы, проверки, груз, решение, отметка),
    /// памятка признаков, список судов, отчёты порта. Тип судна не раскрывается.
    /// </summary>
    public class JournalPanel : MonoBehaviour
    {
        public enum Tab { Card, Memo, Vessels, Reports }

        NightManager m;
        Tab tab = Tab.Card;
        readonly UIButton[] tabs = new UIButton[4];
        ScrollText body;
        UIButton trust, suspect;
        TextMeshProUGUI markLabel;
        RectTransform markRow;
        string signature;
        float memoFlash;
        public Tab Current => tab;

        static string Ink => Theme.Rgb(Theme.PaperInk);
        static string DimC => Theme.Rgb(Theme.PaperDim);
        static string Red => Theme.Rgb(Theme.PaperRed);

        public static JournalPanel Create(RectTransform stage)
        {
            var root = UI.Node("Journal", stage).At(1204, 422, 692, 634);
            var j = root.gameObject.AddComponent<JournalPanel>();
            j.Build(root);
            return j;
        }

        void Build(RectTransform root)
        {
            UI.Image(root, "Shadow", new Color(0, 0, 0, 0.55f), Theme.Soft).rectTransform.Stretch(-24, -18, -24, -30);
            var paper = UI.Raw(root, "Paper", ProcTex.Paper(512, 480, 71, Theme.Paper, 0.3f), Color.white);
            paper.rectTransform.Stretch();
            // поля и линейка
            UI.Image(root, "Margin", Theme.A(Theme.PaperRed, 0.35f)).rectTransform.At(54, 72, 2, 634 - 72 - 8);

            var title = UI.Text(root, "Title", "ЖУРНАЛ СМОТРИТЕЛЯ", Theme.SerifBold, 18, Theme.PaperDim);
            title.rectTransform.At(24, 14, 400, 24);
            title.characterSpacing = 8;
            title.textWrappingMode = TextWrappingModes.NoWrap;

            string[] names = { "Карточка", "Памятка", "Суда", "Отчёты" };
            float tw = 150;
            for (int i = 0; i < 4; i++)
            {
                var t = (Tab)i;
                tabs[i] = UI.Button(root, names[i], BtnStyle.Paper, () => Select(t), 19);
                tabs[i].GetComponent<RectTransform>().At(24 + i * (tw + 10), 40, tw, 30);
            }

            body = ScrollText.Create(root, "Body", Theme.Serif, 21, Theme.PaperInk);
            body.View.At(64, 80, 692 - 64 - 18, 634 - 80 - 70);
            body.Follow = false;
            body.Text.lineSpacing = -4;
            body.Text.paragraphSpacing = 6;

            markRow = UI.Node("MarkRow", root).At(24, 634 - 62, 644, 48);
            UI.Image(markRow, "Rule", Theme.A(Theme.PaperDim, 0.4f)).rectTransform.At(0, 0, 644, 1);
            markLabel = UI.Text(markRow, "Label", "Моя отметка:", Theme.SerifItalic, 19, Theme.PaperDim, TextAlignmentOptions.MidlineLeft);
            markLabel.rectTransform.At(8, 6, 200, 40);
            trust = UI.Button(markRow, "Доверяю", BtnStyle.Paper, () => Mark(TrustMark.Trust), 19);
            trust.GetComponent<RectTransform>().At(250, 8, 186, 36);
            suspect = UI.Button(markRow, "Подозреваю", BtnStyle.Paper, () => Mark(TrustMark.Suspect), 19);
            suspect.GetComponent<RectTransform>().At(446, 8, 186, 36);

            Select(Tab.Card);
        }

        public void Bind(NightManager manager)
        {
            m = manager;
            signature = null;
        }

        public void Select(Tab t)
        {
            if (tab != t) SoundBank.I?.Play(Sfx.Paper, 0.5f);
            tab = t;
            for (int i = 0; i < 4; i++) tabs[i].SetStyle(i == (int)t ? BtnStyle.PaperActive : BtnStyle.Paper);
            signature = null;
            body.SetText("", true);
        }

        /// <summary>Подсветить вкладку памятки (обновилась перед ночью).</summary>
        public void FlashMemo() => memoFlash = 3f;

        void Mark(TrustMark mark)
        {
            var rec = CardRecord();
            if (rec == null) return;
            rec.mark = rec.mark == mark ? TrustMark.None : mark;
            SoundBank.I?.Play(Sfx.Paper, 0.6f);
            signature = null;
        }

        VesselRecord CardRecord()
        {
            if (m == null) return null;
            if (m.Phase == Phase.Contact || m.Phase == Phase.Guiding || m.Phase == Phase.VesselResult)
                return m.Contact?.Record;
            return null;
        }

        void Update()
        {
            memoFlash = Mathf.MoveTowards(memoFlash, 0, UI.Dt);
            if (memoFlash > 0 && tab != Tab.Memo)
                tabs[1].SetStyle(Mathf.Repeat(memoFlash, 0.8f) < 0.4f ? BtnStyle.PaperActive : BtnStyle.Paper);
            else if (tab != Tab.Memo && tabs[1].Style != BtnStyle.Paper) tabs[1].SetStyle(BtnStyle.Paper);

            var rec = CardRecord();
            bool markable = tab == Tab.Card && rec != null && rec.decision == DecisionKind.None;
            markRow.gameObject.SetActive(tab == Tab.Card && rec != null);
            trust.SetInteractable(markable);
            suspect.SetInteractable(markable);
            if (rec != null)
            {
                trust.SetStyle(rec.mark == TrustMark.Trust ? BtnStyle.PaperActive : BtnStyle.Paper);
                suspect.SetStyle(rec.mark == TrustMark.Suspect ? BtnStyle.PaperActive : BtnStyle.Paper);
            }

            string sig = Signature();
            if (sig == signature) return;
            signature = sig;
            body.SetText(Build(), false);
        }

        string Signature()
        {
            if (m == null) return "none";
            var sb = new StringBuilder();
            sb.Append((int)tab).Append('|').Append((int)m.Phase).Append('|').Append(m.NightIndex).Append('|').Append(m.VesselIndex);
            var c = m.Contact;
            if (c != null)
                sb.Append('|').Append(c.Record.topics.Count).Append(c.Record.checks.Count).Append(c.RunningCheck.HasValue ? 1 : 0)
                  .Append(c.Record.followUpClue).Append((int)c.Record.mark).Append((int)c.Record.decision).Append((int)c.Record.guideResult)
                  .Append(c.State);
            sb.Append('|').Append(m.Reports.Count).Append('|').Append(m.Journal.records.Count);
            return sb.ToString();
        }

        string Build()
        {
            if (m == null) return "";
            switch (tab)
            {
                case Tab.Memo: return Memo();
                case Tab.Vessels: return Vessels();
                case Tab.Reports: return Reports();
                default: return Card();
            }
        }

        // ---------- вкладки ----------

        string Card()
        {
            var c = (m.Phase == Phase.Contact || m.Phase == Phase.Guiding || m.Phase == Phase.VesselResult) ? m.Contact : null;
            var sb = new StringBuilder();
            if (c == null)
            {
                if (m.Phase == Phase.AwaitContact && m.CurrentVessel != null)
                {
                    sb.Append($"<size=120%><b>Входящий сигнал</b></size>\n");
                    sb.Append($"<color={DimC}><i>Контакт {m.ContactNumber} из {m.Night.vessels.Count}. Открой радио, чтобы начать карточку.</i></color>");
                }
                else sb.Append($"<color={DimC}><i>Карточка заводится при приёме сигнала.</i></color>");
                return sb.ToString();
            }

            var v = c.Vessel;
            var r = c.Record;
            sb.Append($"<size=130%><b>«{v.callsign}»</b></size>  <color={DimC}><i>{v.vesselType}</i></color>\n");
            sb.Append($"<color={DimC}>Заявленный груз:</color> {v.cargoText}\n");
            if (c.State == ContactState.Hailing)
            {
                sb.Append($"\n<color={DimC}><i>Сигнал ещё не принят.</i></color>");
                return sb.ToString();
            }

            sb.Append($"\n<color={Red}><size=85%><b>РАЗГОВОР</b></size></color>\n");
            bool any = false;
            foreach (TopicKind k in new[] { TopicKind.Route, TopicKind.Crew, TopicKind.Incident })
            {
                if (!r.topics.Contains(k)) continue;
                var t = v.Topic(k);
                sb.Append($"<b>{RadioPanel.TopicName(k)}.</b> {t.answer}\n");
                any = true;
            }
            if (!string.IsNullOrEmpty(r.followUpClue))
            {
                foreach (var f in v.followUps)
                    if (f.triggerClueId == r.followUpClue)
                        sb.Append($"<b>Уточнение.</b> <i>{f.question}</i> — {f.answer}\n");
                any = true;
            }
            if (!any) sb.Append($"<color={DimC}><i>Вопросов ещё не было.</i></color>\n");

            sb.Append($"\n<color={Red}><size=85%><b>ПРОВЕРКИ</b></size></color>  <color={DimC}><size=85%>({r.checks.Count} из {Rules.ChecksPerContact})</size></color>\n");
            if (r.checks.Count == 0) sb.Append($"<color={DimC}><i>Не проводились.</i></color>\n");
            foreach (var type in r.checks)
            {
                if (c.RunningCheck == type) { sb.Append($"<b>{RadioPanel.CheckTitle(type)}.</b> <color={DimC}><i>идёт…</i></color>\n"); continue; }
                var d = v.Check(type);
                sb.Append($"<b>{RadioPanel.CheckTitle(type)}.</b> {StripPrefix(d.result)}\n");
            }

            if (r.decision != DecisionKind.None)
            {
                sb.Append($"\n<color={Red}><size=85%><b>РЕШЕНИЕ</b></size></color>\n");
                sb.Append(DecisionText(r)).Append('\n');
            }
            return sb.ToString();
        }

        static string StripPrefix(string s)
        {
            int i = s.IndexOf(':');
            return i > 0 && i < 20 ? s.Substring(i + 1).Trim() : s;
        }

        public static string DecisionText(VesselRecord r)
        {
            switch (r.Outcome)
            {
                case VesselOutcome.Arrived: return "Проведено лучом. Судно в гавани.";
                case VesselOutcome.Refused: return "Отказано.";
                case VesselOutcome.Fog: return "Сигнал потерян в тумане.";
                case VesselOutcome.Lost:
                    return r.guideResult == GuideResult.TimedOut ? "Проводка не успела — судно ушло в туман." : "Потеряно в темноте во время проводки.";
                default: return r.decision == DecisionKind.Guide ? "Идёт проводка." : "—";
            }
        }

        string Memo()
        {
            var n = m.Night;
            var sb = new StringBuilder();
            sb.Append($"<size=120%><b>Памятка · ночь {n.number}</b></size>\n");
            sb.Append($"<color={DimC}><i>{n.title}</i></color>\n\n");
            sb.Append($"<color={Red}><size=85%><b>КОД ЛАМПЫ ЭТОЙ СМЕНЫ</b></size></color>\n");
            sb.Append($"<size=150%><b>{n.lampCode}</b></size>\n");
            sb.Append($"<color={DimC}>Код прошлой смены <s>{n.oldLampCode}</s> — недействителен.</color>\n\n");
            sb.Append($"<color={Red}><size=85%><b>ПРИЗНАКИ ПОДРАЖАТЕЛЯ</b></size></color>\n");
            foreach (var s in n.signs) sb.Append("· ").Append(s).Append('\n');
            sb.Append($"\n<color={Red}><size=85%><b>ПРАВИЛА СМЕНЫ</b></size></color>\n");
            sb.Append($"· Две проверки на судно, каждый способ — один раз.\n");
            sb.Append($"· Реестр и лампа — по 10 с. Осмотр — 5 с и 5 топлива.\n");
            sb.Append($"· Проводка — от {Rules.GuideMinFuel} топлива; свет расходует {Rules.BeamFuelPerSecond} в секунду.\n");
            sb.Append($"· Нужно {Rules.GuideRequiredLight} с света; {Rules.GuideDarknessLimit} с темноты подряд — судно потеряно.\n");
            sb.Append($"· Каждый допущенный подражатель — −{Rules.MimicDamage} гавани на рассвете.\n");
            sb.Append($"\n<color={DimC}><i>{n.warning}</i></color>\n");
            return sb.ToString();
        }

        string Vessels()
        {
            var sb = new StringBuilder();
            sb.Append("<size=120%><b>Суда</b></size>\n");
            for (int ni = 0; ni <= m.NightIndex && ni < m.Data.nights.Count; ni++)
            {
                var n = m.Data.nights[ni];
                sb.Append($"\n<color={Red}><size=85%><b>НОЧЬ {n.number} · {n.title.ToUpperInvariant()}</b></size></color>\n");
                foreach (var v in n.vessels)
                {
                    if (!m.Journal.Has(v.id) || !m.Journal.Get(v.id).contacted)
                    {
                        if (ni == m.NightIndex) sb.Append($"<color={DimC}>· ещё не выходил на связь</color>\n");
                        continue;
                    }
                    var r = m.Journal.Get(v.id);
                    string mark = r.mark == TrustMark.Trust ? " <color=#3D6B3A>[доверяю]</color>"
                        : r.mark == TrustMark.Suspect ? $" <color={Red}>[подозреваю]</color>" : "";
                    sb.Append($"<b>«{v.callsign}»</b> <color={DimC}>— {v.vesselType}</color>{mark}\n");
                    sb.Append($"   <color={DimC}><i>{DecisionText(r)}</i></color>\n");
                }
            }
            return sb.ToString();
        }

        string Reports()
        {
            var sb = new StringBuilder();
            sb.Append("<size=120%><b>Отчёты порта</b></size>\n");
            if (m.Reports.Count == 0)
                sb.Append($"\n<color={DimC}><i>Первый отчёт придёт на рассвете.</i></color>\n");
            for (int i = m.Reports.Count - 1; i >= 0; i--)
            {
                var r = m.Reports[i];
                sb.Append($"\n<color={Red}><size=85%><b>РАССВЕТ ПОСЛЕ НОЧИ {r.night}</b></size></color>\n");
                foreach (var l in r.lines) sb.Append(l).Append('\n');
                sb.Append($"<color={DimC}>Судов в гавани: {r.rescuedVessels} · людей спасено: {r.rescuedPeople} · потеряно: {r.lostVessels}");
                if (r.incidents > 0) sb.Append($" · инцидентов: {r.incidents}, ущерб −{Mathf.RoundToInt(r.damage)}");
                sb.Append($" · гавань {Mathf.RoundToInt(r.harborAfter)}</color>\n");
            }
            return sb.ToString();
        }
    }
}
