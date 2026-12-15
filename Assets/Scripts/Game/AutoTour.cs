using System;
using System.Collections;
using System.IO;
using System.Text;
using LastLight.Core;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>
    /// Автотур для проверки сборки: LastLight.exe -lltour &lt;папка&gt;.
    /// Проходит всю кампанию (люди — провести, подражатели — отказать), снимает скриншоты и пишет tour.log.
    /// </summary>
    public class AutoTour : MonoBehaviour
    {
        string dir;
        GameRoot root;
        readonly StringBuilder log = new StringBuilder();
        int shot;

        public static bool Requested(out string folder)
        {
            folder = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != "-lltour") continue;
                folder = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "tour";
                return true;
            }
            return false;
        }

        void Start()
        {
            Requested(out dir);
            dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(dir);
            root = GetComponent<GameRoot>();
            StartCoroutine(Run());
        }

        NightManager M => root.Manager;

        void Log(string s)
        {
            log.AppendLine($"[{Time.realtimeSinceStartup,7:0.0}] {s}");
            File.WriteAllText(Path.Combine(dir, "tour.log"), log.ToString());
        }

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
            if (t >= timeout) Log("TIMEOUT waiting");
        }

        IEnumerator Run()
        {
            Log($"screen {Screen.width}x{Screen.height}");
            yield return Wait(2.5f);
            yield return Shot("menu");

            root.Screens.ShowHelp(null);
            yield return Wait(1.2f);
            yield return Shot("help");
            root.Screens.CloseModal();

            root.NewGame();
            yield return Wait(5f);
            yield return Shot("intro");
            M.BeginCampaign();
            yield return Wait(2f);
            yield return Shot("briefing_n1");

            for (int night = 0; night < Rules.Nights; night++)
            {
                if (M.Phase != Phase.Briefing) { Log("unexpected phase " + M.Phase); break; }
                M.EndBriefing();
                for (int k = 0; k < Rules.VesselsPerNight; k++)
                {
                    yield return Until(() => M.Phase == Phase.AwaitContact);
                    bool detailed = night == 0;
                    yield return Contact(detailed, night, k);
                    if (M.Phase == Phase.Ending) break;
                }
                yield return Until(() => M.Phase == Phase.NightEnd);
                yield return Wait(1.5f);
                if (night == 0) yield return Shot("night_end");
                M.ToDawn();
                yield return Wait(2f);
                yield return Shot($"dawn_n{night + 1}");
                Log($"dawn {night + 1}: harbor {M.Resources.Harbor} fuel {M.Resources.Fuel} rescued {M.Resources.RescuedVessels} incidents {M.Resources.Incidents}");
                M.EndDawn();
                yield return Wait(1.5f);
                if (M.Phase == Phase.Prep)
                {
                    if (night == 0) yield return Shot("prep");
                    M.ChoosePrep(M.Resources.Fuel < 60 ? PrepChoice.Refuel : PrepChoice.Fortify);
                    yield return Wait(2f);
                    if (night == 0) yield return Shot("briefing_n2");
                }
                if (M.Phase == Phase.Ending) break;
            }

            yield return Wait(3f);
            yield return Shot("ending");
            Log($"ENDING {M?.Ending?.kind} rescued {M?.Ending?.rescuedVessels} people {M?.Ending?.rescuedPeople} incidents {M?.Ending?.incidents} harbor {M?.Ending?.harbor} echo {M?.Echo}");
            Log("DONE");
            yield return Wait(1f);
            Application.Quit();
        }

        IEnumerator Contact(bool detailed, int night, int k)
        {
            var v = M.CurrentVessel;
            Log($"contact {v.id} ({v.kind})");
            yield return Wait(detailed ? 1.5f : 0.4f);
            if (detailed && k == 0) yield return Shot("await_contact");

            M.OpenContact();
            yield return Wait(0.8f);
            if (detailed && k == 0) yield return Shot("hailing");
            M.Contact.Accept();
            yield return Wait(detailed ? 2.5f : 0.3f);

            foreach (TopicKind t in new[] { TopicKind.Route, TopicKind.Crew, TopicKind.Incident })
            {
                M.Contact.OpenTopic(t);
                yield return Wait(detailed ? 1.6f : 0.2f);
            }
            if (detailed && k == 0) yield return Shot("contact_topics");

            var fu = M.Contact.AvailableFollowUps();
            if (fu.Count > 0 && detailed) yield return Shot($"followup_{v.id}");

            // Осмотр — если хватает топлива, иначе реестр.
            var first = M.Contact.CanStartCheck(CheckType.Inspection) ? CheckType.Inspection : CheckType.Registry;
            yield return RunCheck(first, detailed, v.id);
            yield return RunCheck(CheckType.Lamp, detailed, v.id);

            fu = M.Contact.AvailableFollowUps();
            if (fu.Count > 0) { M.Contact.AskFollowUp(fu[0]); yield return Wait(detailed ? 2f : 0.2f); }

            if (detailed && k == 2)
            {
                root.SetPaused(true);
                yield return Wait(1f);
                yield return Shot("pause");
                root.Screens.CloseModal();
                root.SetPaused(false, false);
            }

            root.Journal.Select(JournalPanel.Tab.Card);
            yield return Wait(detailed ? 1.5f : 0.2f);
            if (detailed) yield return Shot($"journal_{v.id}");

            if (v.kind == VesselKind.Mimic || !M.Contact.CanGuide)
            {
                M.Refuse();
                Log($"  refused {v.id}");
            }
            else
            {
                M.Guide();
                root.lightOverride = true;
                float t = 0;
                bool shotTaken = false;
                while (M.Phase == Phase.Guiding && t < 40f)
                {
                    root.aimOverride = root.Sea.ShipAngle;
                    t += Time.unscaledDeltaTime;
                    if (!shotTaken && detailed && t > 4f) { shotTaken = true; yield return Shot($"guide_{v.id}"); }
                    yield return null;
                }
                root.lightOverride = null;
                root.aimOverride = null;
                Log($"  guided {v.id}: {M.CurrentRecord.guideResult} fuel {M.Resources.Fuel:0.0}");
            }

            yield return Until(() => root.Screens.CardVisible);
            yield return Wait(1.2f);
            if (detailed) yield return Shot($"result_{v.id}");
            root.Screens.HideResult();
            M.NextVessel();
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
