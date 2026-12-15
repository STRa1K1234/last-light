using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using LastLight.Core;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>
    /// Автотур для проверки сборки: LastLight.exe -lltour &lt;папка&gt; [-llstrategy &lt;имя&gt;].
    /// Стратегии:
    ///   perfect — людей провести, подражателей отклонить (→ «Эвакуация»);
    ///   trust   — провести всех, на рассвете только заправка (→ «Гавань пала», Эхо допущено);
    ///   few     — ночь 1 как perfect, потом людям отказ, Эхо провести (→ «Слишком мало света»);
    ///   fog     — Чайка теряется в темноте, у Бакена кончается топливо, остальные тонут в тумане (→ «Пустая гавань»);
    ///   save    — пройти ночь 1 и выйти на брифинге ночи 2 (сохранение);
    ///   resume  — «Продолжить» из сохранения и доиграть как perfect;
    ///   screens — только ночь 1 с подробными скриншотами (для проверки разрешений).
    /// Пишет tour.log: строки «CHECK ok …» / «CHECK FAIL …» — встроенные проверки.
    /// </summary>
    public class AutoTour : MonoBehaviour
    {
        enum Act { Guide, Miss, Starve, Refuse, Fog }

        string dir;
        string strategy = "perfect";
        GameRoot root;
        readonly StringBuilder log = new StringBuilder();
        int shot, fails;

        public static bool Requested(out string folder)
        {
            folder = Arg("-lltour", "tour");
            return folder != null;
        }

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != name) continue;
                return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : fallback;
            }
            return null;
        }

        void Start()
        {
            Requested(out dir);
            dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(dir);
            strategy = (Arg("-llstrategy", "perfect") ?? "perfect").ToLowerInvariant();
            root = GetComponent<GameRoot>();
            StartCoroutine(Run());
        }

        NightManager M => root.Manager;
        bool Detailed(int night) => night == 0 && (strategy == "perfect" || strategy == "screens");

        void Log(string s)
        {
            log.AppendLine($"[{Time.realtimeSinceStartup,7:0.0}] {s}");
            File.WriteAllText(Path.Combine(dir, "tour.log"), log.ToString());
        }

        void Check(bool ok, string what)
        {
            if (!ok) fails++;
            Log((ok ? "CHECK ok   " : "CHECK FAIL ") + what);
        }

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            shot++;
            File.WriteAllBytes(Path.Combine(dir, $"{shot:00}_{name}.png"), tex.EncodeToPNG());
            Destroy(tex);
            Log("shot " + name);
        }

        IEnumerator Until(Func<bool> cond, float timeout = 60f)
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            if (t >= timeout) { fails++; Log("CHECK FAIL timeout waiting"); }
        }

        void Finish()
        {
            Log(fails == 0 ? "ALL CHECKS PASSED" : $"FAILED CHECKS: {fails}");
            Log("DONE");
            Application.Quit();
        }

        // ───────────────────────── сценарий ─────────────────────────

        IEnumerator Run()
        {
            Log($"screen {Screen.width}x{Screen.height} strategy {strategy}");
            yield return Wait(2.5f);
            yield return Shot("menu");

            if (strategy == "resume")
            {
                var save = SaveSystem.Load();
                Check(save != null, "save file exists before Continue");
                if (save == null) { Finish(); yield break; }
                root.ContinueGame();
                yield return Wait(2f);
                yield return Shot("continue_briefing");
                Check(M != null && M.Phase == Phase.Briefing, "Continue opens a briefing");
                Check(M.NightIndex == save.nightIndex, $"Continue restores night {save.nightIndex + 1}");
                Check(Mathf.Approximately(M.Resources.Fuel, save.resources.Fuel) && Mathf.Approximately(M.Resources.Harbor, save.resources.Harbor)
                      && M.Resources.RescuedVessels == save.resources.RescuedVessels,
                    $"Continue restores resources fuel {F(M.Resources.Fuel)} harbor {F(M.Resources.Harbor)} rescued {M.Resources.RescuedVessels}");
                Check(M.Journal.Has("gull") && M.Journal.Get("gull").Outcome == VesselOutcome.Arrived, "Continue restores the journal (Чайка arrived)");
            }
            else
            {
                if (strategy == "perfect" || strategy == "screens")
                {
                    root.Screens.ShowHelp(null);
                    yield return Wait(1.2f);
                    yield return Shot("help");
                    root.Screens.CloseModal();
                    yield return Wait(0.5f);
                    root.Screens.ShowSettings(null);
                    yield return Wait(1.2f);
                    yield return Shot("settings");
                    root.Screens.CloseModal();
                }
                root.NewGame();
                yield return Wait(5f);
                yield return Shot("intro");
                M.BeginCampaign();
                yield return Wait(2f);
                yield return Shot("briefing_n1");
            }

            for (int night = M.NightIndex; night < Rules.Nights; night++)
            {
                if (M.Phase != Phase.Briefing) { Check(false, "unexpected phase " + M.Phase); break; }
                if (strategy == "save" && night == 1)
                {
                    var s = SaveSystem.Load();
                    Check(s != null && s.nightIndex == 1, "checkpoint saved at night 2 briefing");
                    if (s != null) Log($"SAVED night {s.nightIndex + 1} fuel {F(s.resources.Fuel)} harbor {F(s.resources.Harbor)} rescued {s.resources.RescuedVessels}");
                    Finish();
                    yield break;
                }

                M.EndBriefing();
                for (int k = 0; k < Rules.VesselsPerNight; k++)
                {
                    yield return Until(() => M.Phase == Phase.AwaitContact);
                    yield return Contact(night, k);
                }
                yield return Until(() => M.Phase == Phase.NightEnd);
                yield return Wait(1.5f);
                if (night == 0) yield return Shot("night_end");

                float harborBefore = M.Resources.Harbor;
                int incidentsBefore = M.Resources.Incidents;
                M.ToDawn();
                yield return Wait(2f);
                yield return Shot($"dawn_n{night + 1}");
                var r = M.LastReport;
                Check(Mathf.Approximately(harborBefore - r.damage, Mathf.Max(0, M.Resources.Harbor)) || M.Resources.Harbor <= 0,
                    $"dawn {night + 1}: harbor {F(harborBefore)} − {F(r.damage)} = {F(M.Resources.Harbor)}");
                float expectedDamage = Mathf.Min(harborBefore, (M.Resources.Incidents - incidentsBefore) * Rules.MimicDamage);
                Check(Mathf.Approximately(r.damage, expectedDamage),
                    $"dawn {night + 1}: {M.Resources.Incidents - incidentsBefore} incident(s) × 40 (cap {F(harborBefore)}) = {F(r.damage)}");
                Log($"dawn {night + 1}: harbor {F(M.Resources.Harbor)} fuel {F(M.Resources.Fuel)} rescued {M.Resources.RescuedVessels} incidents {M.Resources.Incidents}");

                M.EndDawn();
                yield return Wait(1.5f);
                if (M.Phase == Phase.Ending)
                {
                    Check(night == Rules.Nights - 1 || M.Ending.kind == EndingKind.HarborFallen, "early ending only when the harbor falls");
                    break;
                }
                Check(M.Phase == Phase.Prep, "prep after dawn " + (night + 1));
                if (night == 0) yield return Shot("prep");
                var choice = strategy == "trust" ? PrepChoice.Refuel : M.Resources.Fuel < 60 ? PrepChoice.Refuel : PrepChoice.Fortify;
                float fuel0 = M.Resources.Fuel, harbor0 = M.Resources.Harbor;
                M.ChoosePrep(choice);
                Check(choice == PrepChoice.Refuel
                        ? Mathf.Approximately(M.Resources.Fuel, Mathf.Min(100, fuel0 + Rules.RefuelAmount))
                        : Mathf.Approximately(M.Resources.Harbor, Mathf.Min(100, harbor0 + Rules.FortifyAmount)),
                    $"prep {choice}: fuel {F(fuel0)}→{F(M.Resources.Fuel)} harbor {F(harbor0)}→{F(M.Resources.Harbor)}");
                yield return Wait(2f);
                if (night == 0) yield return Shot("briefing_n2");
                if (strategy == "screens") { Finish(); yield break; }
            }

            yield return Until(() => M.Phase == Phase.Ending, 10f);
            yield return Wait(4f);
            yield return Shot("ending");
            var e = M.Ending;
            Log($"ENDING {e?.kind} rescued {e?.rescuedVessels} people {e?.rescuedPeople} incidents {e?.incidents} harbor {e?.harbor} echo {M?.Echo}");
            Log($"ENDING text: {e?.echoLine} | {e?.incidentsLine}");
            Check(SaveSystem.Load() == null, "save deleted after ending");
            switch (strategy)
            {
                case "perfect":
                case "resume":
                    Check(e != null && e.kind == EndingKind.Evacuation && M.Echo == EchoFate.Refused, "expected Evacuation, Echo refused"); break;
                case "trust":
                    Check(e != null && e.kind == EndingKind.HarborFallen && M.Echo == EchoFate.Admitted, "expected HarborFallen, Echo admitted"); break;
                case "few":
                    Check(e != null && e.kind == EndingKind.TooLittleLight && M.Echo == EchoFate.Admitted, "expected TooLittleLight, Echo admitted"); break;
                case "fog":
                    Check(e != null && e.kind == EndingKind.EmptyHarbor, "expected EmptyHarbor"); break;
            }
            Check(e != null && !string.IsNullOrEmpty(e.echoLine) && !string.IsNullOrEmpty(e.incidentsLine), "ending has Echo and incidents lines");
            yield return Wait(1f);
            Finish();
        }

        Act Policy(VesselData v, int night, int k)
        {
            switch (strategy)
            {
                case "trust": return Act.Guide;
                case "few":
                    if (night == 0) return v.kind == VesselKind.Mimic ? Act.Refuse : Act.Guide;
                    return v.id == M.Data.echoVesselId ? Act.Guide : Act.Refuse;
                case "fog":
                    if (night == 0 && k == 0) return Act.Miss;
                    if (night == 0 && k == 1) return Act.Starve;
                    return Act.Fog;
                default:
                    return v.kind == VesselKind.Mimic ? Act.Refuse : Act.Guide;
            }
        }

        IEnumerator Contact(int night, int k)
        {
            bool detailed = Detailed(night);
            var v = M.CurrentVessel;
            var act = Policy(v, night, k);
            Log($"contact {v.id} ({v.kind}) → {act}");
            yield return Wait(detailed ? 1.5f : 0.4f);
            if (detailed && k == 0) yield return Shot("await_contact");

            M.OpenContact();
            yield return Wait(0.8f);
            if (detailed && k == 0) yield return Shot("hailing");
            M.Contact.Accept();
            yield return Wait(detailed ? 2.5f : 0.3f);

            if (strategy == "fog" && night == 0 && k == 2)
            {
                Check(M.Resources.Fuel <= 0.001f, $"fuel is 0 after the starved guide ({F(M.Resources.Fuel)})");
                Check(!M.Contact.CanStartCheck(CheckType.Inspection), "inspection is unavailable with fuel < 5");
                Check(!M.Contact.CanGuide && M.Contact.CanDecide, "guide is unavailable with fuel < 20, refuse is available");
                yield return Shot("no_fuel_contact");
            }

            foreach (TopicKind t in new[] { TopicKind.Route, TopicKind.Crew, TopicKind.Incident })
            {
                M.Contact.OpenTopic(t);
                yield return Wait(detailed ? 1.6f : 0.2f);
            }
            if (detailed && k == 0) yield return Shot("contact_topics");

            var fu = M.Contact.AvailableFollowUps();
            if (fu.Count > 0 && detailed) yield return Shot($"followup_{v.id}");

            if (act != Act.Fog)
            {
                var first = M.Contact.CanStartCheck(CheckType.Inspection) ? CheckType.Inspection : CheckType.Registry;
                yield return RunCheck(first, detailed, v.id);
                yield return RunCheck(CheckType.Lamp, detailed, v.id);
                fu = M.Contact.AvailableFollowUps();
                if (fu.Count > 0) { M.Contact.AskFollowUp(fu[0]); yield return Wait(detailed ? 2f : 0.2f); }
            }

            if (detailed && k == 2)
            {
                float tl = M.Contact.TimeLeft, fuel = M.Resources.Fuel;
                root.SetPaused(true);
                yield return Wait(2f);
                yield return Shot("pause");
                Check(Mathf.Approximately(tl, M.Contact.TimeLeft) && Mathf.Approximately(fuel, M.Resources.Fuel),
                    $"pause freezes the decision timer ({F(tl)} → {F(M.Contact.TimeLeft)}) and fuel");
                root.Screens.CloseModal();
                root.SetPaused(false, false);
            }

            root.Journal.Select(JournalPanel.Tab.Card);
            yield return Wait(detailed ? 1.5f : 0.2f);
            if (detailed) yield return Shot($"journal_{v.id}");

            switch (act)
            {
                case Act.Refuse:
                    M.Refuse();
                    Log($"  refused {v.id}");
                    break;
                case Act.Fog:
                    Check(M.Contact.HasTimer, $"{v.id} has a decision timer");
                    root.speed = 12f;
                    yield return Until(() => M.Phase != Phase.Contact, 40f);
                    root.speed = 1f;
                    Check(M.CurrentRecord.Outcome == VesselOutcome.Fog, $"{v.id}: timer ran out → lost in fog");
                    break;
                default:
                    yield return Guide(v, act, detailed);
                    break;
            }

            yield return Until(() => root.Screens.CardVisible);
            yield return Wait(1.2f);
            if (detailed || strategy != "perfect" && strategy != "resume") yield return Shot($"result_{v.id}");
            root.Screens.HideResult();
            M.NextVessel();
        }

        IEnumerator Guide(VesselData v, Act act, bool detailed)
        {
            if (act == Act.Starve) M.Resources.Fuel = Rules.GuideMinFuel;
            float fuelBefore = M.Resources.Fuel;
            if (!M.Contact.CanGuide) { Check(false, $"cannot guide {v.id} (fuel {F(fuelBefore)})"); M.Refuse(); yield break; }
            M.Guide();
            root.lightOverride = true;
            float t = 0;
            bool shotTaken = false, pauseTested = false;
            while (M.Phase == Phase.Guiding && t < 45f)
            {
                bool away = act == Act.Miss || act == Act.Starve && t < 2f;
                root.aimOverride = root.Sea.ShipAngle + (away ? 55f : 0f);
                t += Time.unscaledDeltaTime;

                if (!shotTaken && (detailed && t > 4f || act != Act.Guide && t > 3.5f))
                {
                    shotTaken = true;
                    yield return Shot($"guide_{v.id}");
                }
                if (!pauseTested && detailed && v.id == "buoy" && t > 5f)
                {
                    pauseTested = true;
                    float el = M.Beam.Elapsed, lt = M.Beam.LightTime, f = M.Resources.Fuel;
                    root.SetPaused(true, false);
                    yield return Wait(2f);
                    Check(Mathf.Approximately(el, M.Beam.Elapsed) && Mathf.Approximately(lt, M.Beam.LightTime) && Mathf.Approximately(f, M.Resources.Fuel),
                        $"pause freezes guiding (elapsed {F(el)}, light {F(lt)}, fuel {F(f)})");
                    root.SetPaused(false, false);
                }
                yield return null;
            }
            root.lightOverride = null;
            root.aimOverride = null;

            var res = M.CurrentRecord.guideResult;
            Log($"  guided {v.id}: {res} fuel {F(fuelBefore)} → {F(M.Resources.Fuel)} after {F(t)} s");
            switch (act)
            {
                case Act.Guide:
                    Check(res == GuideResult.Arrived, $"{v.id} arrives when lit");
                    if (v.kind == VesselKind.Human && v.cargo == CargoType.Fuel)
                        Check(M.Resources.Fuel > Mathf.Min(Rules.MaxFuel, fuelBefore - Rules.GuideMinFuel - 3f + Rules.CargoFuel) - 0.5f, $"{v.id}: fuel cargo +30 delivered");
                    break;
                case Act.Miss:
                    Check(res == GuideResult.LostInDarkness, $"{v.id} lost after 5 s in darkness");
                    break;
                case Act.Starve:
                    Check(res == GuideResult.LostInDarkness && M.Resources.Fuel <= 0.001f, $"{v.id}: fuel ran out mid-guide → beam off → lost");
                    break;
            }
        }

        IEnumerator RunCheck(CheckType c, bool detailed, string id)
        {
            if (!M.Contact.CanStartCheck(c)) { Log($"  cannot {c}"); yield break; }
            M.Contact.StartCheck(c);
            root.Sea.CheckStarted(c);
            if (!detailed) root.speed = 6f;
            yield return Wait(detailed ? (c == CheckType.Lamp ? 4.5f : 2.5f) : 0.2f);
            if (detailed) yield return Shot($"check_{c.ToString().ToLowerInvariant()}_{id}");
            root.speed = 6f;
            yield return Until(() => M.Contact.RunningCheck == null);
            root.speed = 1f;
            yield return Wait(detailed ? 1.5f : 0.2f);
        }
    }
}
