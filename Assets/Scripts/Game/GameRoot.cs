using LastLight.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Точка входа: строит интерфейс, держит NightManager и связывает фазы ночи с экранами.
    /// Вся логика правил — в LastLight.Core; здесь только подача.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        [Header("Данные")]
        public CampaignAsset campaign;

        [Header("Иллюстрации")]
        public Texture2D titleArt;
        public Texture2D seaNightArt;
        public Texture2D seaNightBArt;
        public Texture2D dawnArt;

        [Header("Шрифты")]
        public Font serif;
        public Font serifBold;
        public Font serifItalic;
        public Font mono;

        [Tooltip("Шейдеры TextMeshPro, которые создаются в рантайме: ссылка нужна, чтобы они попали в сборку.")]
        public Shader[] keepShaders;

        /// <summary>Множитель игрового времени (автотур ускоряет ожидание).</summary>
        [HideInInspector] public float speed = 1f;

        public static GameRoot I { get; private set; }

        public NightManager Manager => m;
        public Screens Screens => screens;
        public SeaView Sea => sea;
        public RadioPanel Radio => radio;
        public JournalPanel Journal => journal;
        public bool Paused => paused;

        /// <summary>Внешнее управление светом (автотур). null — читать мышь.</summary>
        public bool? lightOverride;
        /// <summary>Внешнее направление луча в градусах (автотур). null — мышь.</summary>
        public float? aimOverride;

        CampaignData data;
        NightManager m;
        RectTransform canvasRt, stage;
        SeaView sea;
        HarborMap map;
        RadioPanel radio;
        JournalPanel journal;
        Hud hud;
        Screens screens;

        bool paused;
        bool resultPending;
        float resultWait;
        bool guideHintShown;
        float contactTime;
        ContactSession boundContact;

        // ───────────────────────── запуск ─────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureRoot()
        {
            if (FindAnyObjectByType<GameRoot>() == null)
                new GameObject("GameRoot").AddComponent<GameRoot>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;

            LoadMissingRefs();
            Theme.Init(serif, serifBold, serifItalic, mono, null);
            data = campaign != null && campaign.data != null && campaign.data.nights != null && campaign.data.nights.Count == Rules.Nights
                ? campaign.data
                : DefaultCampaign.Create();

            BuildCamera();
            BuildCanvas();
            SoundBank.Create(gameObject);
            Settings.Load();

            sea = SeaView.Create(stage, seaNightBArt);
            map = HarborMap.Create(stage);
            radio = RadioPanel.Create(stage);
            journal = JournalPanel.Create(stage);
            hud = Hud.Create(stage);
            sea.RaiseAbove = journal.transform as RectTransform;
            screens = Screens.Create(canvasRt, stage, new Screens.Art
            {
                Title = titleArt, SeaNight = seaNightArt, SeaNightB = seaNightBArt, Dawn = dawnArt
            });

            hud.PausePressed += () => SetPaused(true);
            map.MarkerClicked += OnRadio;
            radio.RadioPressed += OnRadio;
            radio.AcceptPressed += OnAccept;
            radio.GuidePressed += AskGuide;
            radio.RefusePressed += AskRefuse;
            radio.CheckStarted += t => sea.CheckStarted(t);
        }

        void Start()
        {
            if (AutoTour.Requested(out _)) gameObject.AddComponent<AutoTour>();
            ShowMenu();
        }

        void LoadMissingRefs()
        {
            if (campaign == null) campaign = Resources.Load<CampaignAsset>("Campaign");
            if (titleArt == null) titleArt = Resources.Load<Texture2D>("Art/title");
            if (seaNightArt == null) seaNightArt = Resources.Load<Texture2D>("Art/sea_night");
            if (seaNightBArt == null) seaNightBArt = Resources.Load<Texture2D>("Art/sea_night_b");
            if (dawnArt == null) dawnArt = Resources.Load<Texture2D>("Art/dawn");
            if (serif == null) serif = Resources.Load<Font>("Fonts/PTSerif-Regular");
            if (serifBold == null) serifBold = Resources.Load<Font>("Fonts/PTSerif-Bold");
            if (serifItalic == null) serifItalic = Resources.Load<Font>("Fonts/PTSerif-Italic");
            if (mono == null) mono = Resources.Load<Font>("Fonts/PTMono-Regular");
        }

        void BuildCamera()
        {
            if (Camera.main != null) return;
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.cullingMask = 0;
        }

        void BuildCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform));
            go.layer = 5;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();
            canvasRt = (RectTransform)go.transform;

            var bg = UI.Image(canvasRt, "Backdrop", Theme.Ink);
            bg.rectTransform.Stretch();

            stage = UI.Node("Stage", canvasRt);
            stage.Center(1920, 1080);

            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
        }

        void BindManager(NightManager manager)
        {
            m = manager;
            boundContact = null;
            resultPending = false;
            guideHintShown = false;
            sea.Bind(m);
            radio.Bind(m);
            journal.Bind(m);
            hud.Bind(m);
            m.PhaseChanged += OnPhase;
            m.Horror += OnHorror;
            m.GuideFinished += OnGuideFinished;
        }

        void UnbindManager()
        {
            if (m == null) return;
            m.PhaseChanged -= OnPhase;
            m.Horror -= OnHorror;
            m.GuideFinished -= OnGuideFinished;
            m = null;
        }

        // ───────────────────────── меню ─────────────────────────

        public void ShowMenu()
        {
            SetPaused(false, false);
            UnbindManager();
            screens.CloseModal();
            screens.HideResult();
            hud.SetHint(null);
            sea.Clear();
            sea.Collapse();
            map.Hide();
            SetLoops(0, 0, 0);

            var save = SaveSystem.Load();
            string note = save != null
                ? $"ночь {save.nightIndex + 1} · топливо {Mathf.RoundToInt(save.resources.Fuel)} · гавань {Mathf.RoundToInt(save.resources.Harbor)}"
                : null;
            screens.ShowMenu(save != null, note, NewGame, ContinueGame, () => screens.ShowHelp(null), Quit);
        }

        public void NewGame()
        {
            SaveSystem.Delete();
            BindManager(new NightManager(data));
            screens.ShowIntro(data.title, data.intro, () => m.BeginCampaign());
        }

        public void ContinueGame()
        {
            var save = SaveSystem.Load();
            if (save == null) { NewGame(); return; }
            BindManager(NightManager.FromSave(data, save));
            if (m.Phase == Phase.Briefing) OnPhase(Phase.Briefing);
            else screens.ShowIntro(data.title, data.intro, () => m.BeginCampaign());
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ───────────────────────── фазы ─────────────────────────

        void OnPhase(Phase p)
        {
            if (screens.ModalOpen && !paused) screens.CloseModal();
            switch (p)
            {
                case Phase.Briefing:
                    SaveSystem.Save(m.CreateSave());
                    sea.Clear();
                    sea.Collapse();
                    map.Hide();
                    radio.Clear("Эфир молчит. Вахта ещё не началась.");
                    hud.SetHint(null);
                    journal.Select(JournalPanel.Tab.Memo);
                    SetLoops(0, 0, 0);
                    screens.ShowBriefing(m.Night, m.BriefingCallbacks(), m.NightIndex == 0, () => m.EndBriefing());
                    break;

                case Phase.AwaitContact:
                {
                    screens.HidePage();
                    screens.HideResult();
                    sea.Collapse();
                    var v = m.CurrentVessel;
                    sea.Present(v);
                    map.ShowHail(v);
                    radio.Clear("Эфир шипит. На 2182 кГц пробивается чей-то сигнал…");
                    if (m.VesselIndex == 0)
                    {
                        journal.Select(JournalPanel.Tab.Memo);
                        if (m.NightIndex > 0) journal.FlashMemo();
                    }
                    else journal.Select(JournalPanel.Tab.Card);
                    SoundBank.I?.Play(Sfx.Squelch, 0.6f);
                    break;
                }

                case Phase.Contact:
                    map.SetContact(m.CurrentVessel);
                    journal.Select(JournalPanel.Tab.Card);
                    contactTime = 0;
                    if (boundContact != m.Contact)
                    {
                        boundContact = m.Contact;
                        boundContact.CheckCompleted += c => sea.CheckFinished(c.type);
                    }
                    break;

                case Phase.Guiding:
                    sea.StartGuide(!guideHintShown);
                    guideHintShown = true;
                    SoundBank.I?.Play(Sfx.Thud, 0.7f);
                    break;

                case Phase.VesselResult:
                {
                    var rec = m.CurrentRecord;
                    if (rec.Outcome == VesselOutcome.Refused) sea.Refused();
                    else if (rec.Outcome == VesselOutcome.Fog) { sea.LostInFog(); SoundBank.I?.Play(Sfx.Lost, 0.6f); }
                    map.ShowOutcomes(m);
                    resultPending = true;
                    resultWait = rec.Outcome == VesselOutcome.Refused || rec.Outcome == VesselOutcome.Fog ? 1.8f : 1.2f;
                    break;
                }

                case Phase.NightEnd:
                    screens.HideResult();
                    sea.Clear();
                    map.Hide();
                    SetLoops(0, 0, 0);
                    screens.ShowNightEnd(m, () => m.ToDawn());
                    break;

                case Phase.Dawn:
                    SoundBank.I?.Play(Sfx.Foghorn, 0.8f);
                    screens.ShowDawn(m.LastReport, () => m.EndDawn());
                    break;

                case Phase.Prep:
                    screens.ShowPrep(m.Resources, m.NightIndex + 2, c => m.ChoosePrep(c));
                    break;

                case Phase.Ending:
                    SaveSystem.Delete();
                    screens.ShowEnding(m.Ending, ShowMenu);
                    break;
            }
        }

        void OnHorror(HorrorEventData h)
        {
            radio.OnHorror(h);
            sea.Horror(h.kind);
        }

        void OnGuideFinished(GuideResult r)
        {
            sea.EndGuide(r);
            SoundBank.I?.Play(r == GuideResult.Arrived ? Sfx.Arrive : Sfx.Lost, 0.8f);
        }

        // ───────────────────────── действия игрока ─────────────────────────

        void OnRadio()
        {
            if (m == null || paused || m.Phase != Phase.AwaitContact) return;
            if (m.OpenContact()) SoundBank.I?.Play(Sfx.Squelch, 0.7f);
        }

        void OnAccept()
        {
            if (m?.Contact == null || paused || m.Contact.State != ContactState.Hailing) return;
            m.Contact.Accept();
            SoundBank.I?.Play(Sfx.Confirm, 0.5f);
        }

        void AskGuide()
        {
            if (m?.Contact == null || paused || !m.Contact.CanGuide) return;
            var v = m.CurrentVessel;
            int fuel = Mathf.FloorToInt(m.Resources.Fuel);
            screens.Confirm($"Провести «{v.callsign}»?",
                $"Свет стоит {Rules.BeamFuelPerSecond} топлива в секунду: чистая проводка — {Rules.GuideMinFuel}. " +
                $"Сейчас в баке {fuel}.\nДержи судно в луче {Rules.GuideRequiredLight} с; на всё — {Rules.GuideMaxTime} с. " +
                "Решение необратимо.",
                "Провести", BtnStyle.Primary, () => m.Guide());
        }

        void AskRefuse()
        {
            if (m?.Contact == null || paused || !m.Contact.CanDecide) return;
            var v = m.CurrentVessel;
            screens.Confirm($"Отказать «{v.callsign}»?",
                "Луч останется погашен, судно уйдёт обратно в туман. Заявленный груз не будет получен. Решение необратимо.",
                "Отказать", BtnStyle.Danger, () => m.Refuse());
        }

        // ───────────────────────── пауза ─────────────────────────

        public void SetPaused(bool on, bool showMenu = true)
        {
            if (on && (m == null || screens.PageVisible)) return;
            paused = on;
            SoundBank.Paused(on);
            if (on && showMenu)
                screens.ShowPause(() => SetPaused(false, false), ShowPauseHelp, ShowMenu, Quit);
        }

        void ShowPauseHelp() => screens.ShowHelp(() => screens.ShowPause(() => SetPaused(false, false), ShowPauseHelp, ShowMenu, Quit));

        // ───────────────────────── кадр ─────────────────────────

        void Update()
        {
            float uiDt = UI.Dt;
            HandleEscape();

            float dt = paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f) * speed;
            if (m != null)
            {
                switch (m.Phase)
                {
                    case Phase.Contact:
                        contactTime += dt;
                        m.Tick(dt);
                        break;
                    case Phase.Guiding:
                        break; // после sea.Step, чтобы использовать свежее попадание в луч
                }
            }

            UpdateApproach();
            if (aimOverride.HasValue) sea.ForceAim(aimOverride.Value);
            sea.Step(dt, uiDt);

            if (m != null && m.Phase == Phase.Guiding)
            {
                bool held = !paused && LightHeld();
                sea.SetLightHeld(held);
                m.TickGuide(dt, held, sea.ShipInBeam);
            }
            else sea.SetLightHeld(false);

            if (resultPending && !paused && m != null && m.Phase == Phase.VesselResult)
            {
                resultWait -= dt;
                if (resultWait <= 0 && !sea.Busy)
                {
                    resultPending = false;
                    sea.Collapse();
                    bool last = m.VesselIndex >= m.Night.vessels.Count - 1;
                    screens.ShowResult(m.CurrentVessel, m.CurrentRecord, m.ContactNumber, last, () =>
                    {
                        screens.HideResult();
                        m.NextVessel();
                    });
                }
            }

            hud.SetVisible(m != null && !screens.PageVisible);
            hud.SetHint(TutorialHint());
            UpdateLoops();
        }

        void HandleEscape()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (paused)
            {
                screens.CloseModal();
                SetPaused(false, false);
            }
            else if (screens.ModalOpen) screens.CancelModal();
            else SetPaused(true);
        }

        bool LightHeld()
        {
            if (lightOverride.HasValue) return lightOverride.Value;
            if (screens.ModalOpen) return false;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(sea.Window, mouse.position.ReadValue(), null);
        }

        void UpdateApproach()
        {
            if (m?.Contact == null || m.Phase != Phase.Contact) return;
            var c = m.Contact;
            if (c.State == ContactState.Hailing) sea.Approach = 0;
            else if (c.HasTimer) sea.Approach = 1f - c.TimeLeft / Rules.DecisionTime;
            else sea.Approach = Mathf.Clamp01(contactTime / 120f);
        }

        void SetLoops(float stat, float drone, float hum)
        {
            var s = SoundBank.I;
            if (s == null) return;
            s.SetLoop(Loop.Static, stat);
            s.SetLoop(Loop.Drone, drone);
            s.SetLoop(Loop.Hum, hum);
        }

        void UpdateLoops()
        {
            if (m == null || screens.PageVisible) return;
            float stat = 0, drone = 0, hum = 0;
            switch (m.Phase)
            {
                case Phase.AwaitContact: stat = 0.22f; break;
                case Phase.Contact:
                    var c = m.Contact;
                    stat = c != null && c.State == ContactState.Hailing ? 0.25f : 0.07f;
                    if (c != null && c.HasTimer && c.State == ContactState.Active && c.TimeLeft < 30f) drone = 0.45f;
                    if (m.CurrentVessel != null && m.CurrentVessel.kind == VesselKind.Mimic && c != null && c.State == ContactState.Active)
                        drone = Mathf.Max(drone, 0.12f);
                    break;
                case Phase.Guiding:
                    hum = m.Beam != null && m.Beam.BeamOn ? 0.4f : 0f;
                    drone = m.Beam != null ? Mathf.Clamp01(m.Beam.DarkTime / Rules.GuideDarknessLimit) * 0.6f : 0f;
                    break;
            }
            SetLoops(stat, drone, hum);
        }

        string TutorialHint()
        {
            if (m == null || screens.PageVisible || screens.CardVisible) return null;
            var v = m.CurrentVessel;
            if (v == null || !v.tutorial) return null;
            switch (m.Phase)
            {
                case Phase.AwaitContact:
                    return "Входящий сигнал. Нажми «Радио» или мигающую отметку на схеме.";
                case Phase.Contact:
                {
                    var c = m.Contact;
                    if (c == null) return null;
                    if (c.State == ContactState.Hailing) return "Нажми «Принять сигнал». У первого судна таймера нет.";
                    if (c.State != ContactState.Active) return null;
                    if (c.RunningCheck.HasValue) return "Проверка идёт. Результат появится в эфире и в карточке журнала.";
                    int topics = c.Record.topics.Count;
                    if (topics < 3) return "Спроси о маршруте, экипаже и происшествии. Ответы ложатся в журнал.";
                    if (c.AvailableFollowUps().Count > 0) return "Нашлось противоречие — можно задать один уточняющий вопрос.";
                    if (c.ChecksLeft > 0) return "Выбери проверку: реестр, лампа или осмотр. Всего две на судно.";
                    return "Сверь карточку с памяткой и реши: «Провести» или «Отказать».";
                }
                default:
                    return null;
            }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }
    }
}
