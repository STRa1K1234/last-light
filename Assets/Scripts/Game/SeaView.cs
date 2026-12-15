using System.Text.RegularExpressions;
using LastLight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Окно маяка: море, туман, судно на заранее заданном пути, луч прожектора,
    /// бинокль для осмотра, сигнальная лампа, хоррор-события в окне.
    /// Всё движется только через Step(dt) — пауза останавливает окно целиком.
    /// </summary>
    public class SeaView : MonoBehaviour
    {
        public enum Mode { Empty, Contact, Guiding, Arrive, Lost, Refuse, Fog }

        const float ImgW = 1344f, ImgH = 768f;
        const float HorizonV = 0.755f;
        public const float BeamHalfWidth = 13f;

        static readonly Rect NormalRect = new Rect(24, 76, 1160, 560);
        static readonly Rect ExpandedRect = new Rect(0, 60, 1920, 1020);

        public RectTransform Window { get; private set; }
        public Mode Current { get; private set; } = Mode.Empty;
        /// <summary>Судно попадает в конус луча (геометрия угол+дистанция).</summary>
        public bool ShipInBeam { get; private set; }
        public float AimDeg { get; private set; } = 90;
        /// <summary>Сближение во время контакта 0..1 (задаёт GameRoot по таймеру).</summary>
        public float Approach;

        RectTransform space, frame, guideHud;
        CanvasGroup frameGroup, guideGroup;
        RawImage sea, cone, figure, staticFx, flash;
        readonly RawImage[] fog = new RawImage[3];
        Image darkness;
        ShipView ship;
        float expand, expandTarget;
        float t, pathT, drift, alpha, lit, fogBoost, modeTime, figureTime, staticTime, flashTime;
        float sx, p2x;
        bool lightHeld;
        NightManager m;

        // бинокль
        RectTransform bino;
        CanvasGroup binoGroup;
        RawImage binoSea;
        ShipView binoShip;
        float binoHold;
        bool binoOn;

        // проводка: HUD
        UIBar guideBar;
        TextMeshProUGUI guideTitle, guideLight, guideDark, guideTime, guideHint;

        public static SeaView Create(RectTransform stage, Texture2D seaTex)
        {
            var win = UI.Node("SeaWindow", stage).At(NormalRect.x, NormalRect.y, NormalRect.width, NormalRect.height);
            var v = win.gameObject.AddComponent<SeaView>();
            v.Build(win, seaTex);
            return v;
        }

        void Build(RectTransform win, Texture2D seaTex)
        {
            Window = win;
            UI.Image(win, "Black", Theme.Ink).rectTransform.Stretch();
            win.gameObject.AddComponent<RectMask2D>();

            space = UI.Node("ImageSpace", win);
            space.anchorMin = space.anchorMax = Vector2.zero;
            space.pivot = Vector2.zero;

            sea = UI.Raw(space, "Sea", seaTex, Color.white);
            sea.rectTransform.Stretch();

            // Туман: три слоя, разная скорость.
            var fogTex = ProcTex.Fog(256, 5);
            for (int i = 0; i < 3; i++)
            {
                fog[i] = UI.Raw(space, "Fog" + i, fogTex, new Color(0.55f, 0.6f, 0.64f, 0.18f + i * 0.06f));
                var r = fog[i].rectTransform;
                r.anchorMin = new Vector2(0, 0.38f + i * 0.08f);
                r.anchorMax = new Vector2(1, 0.86f - i * 0.04f);
                r.offsetMin = r.offsetMax = Vector2.zero;
                fog[i].uvRect = new Rect(i * 0.31f, 0, 1.6f - i * 0.3f, 1f);
            }

            ship = ShipView.Create(space, "Ship");
            ship.Rt.anchorMin = ship.Rt.anchorMax = Vector2.zero;
            ship.gameObject.SetActive(false);

            figure = UI.Raw(space, "Figure", ProcTex.Figure(64, 160, 3), new Color(1, 1, 1, 0));
            figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = Vector2.zero;
            figure.rectTransform.pivot = new Vector2(0.5f, 0);

            cone = UI.Raw(space, "Beam", ProcTex.Cone(320, 512, 7, 15), Theme.A(Theme.Beam, 0));
            cone.rectTransform.anchorMin = cone.rectTransform.anchorMax = Vector2.zero;
            cone.rectTransform.pivot = new Vector2(0.5f, 0);

            darkness = UI.Image(win, "Darkness", new Color(0, 0, 0, 0));
            darkness.rectTransform.Stretch();

            // Рама окна (исчезает при проводке).
            frame = UI.Node("Frame", win).Stretch();
            frameGroup = UI.Group(frame);
            frameGroup.blocksRaycasts = false;
            UI.Raw(frame, "Vignette", ProcTex.Vignette(256, 1.1f), Color.white).rectTransform.Stretch();
            var grain = UI.Raw(frame, "Grain", ProcTex.Grain(128, 9), new Color(1, 1, 1, 0.05f));
            grain.rectTransform.Stretch();
            grain.uvRect = new Rect(0, 0, 9, 4.5f);
            var glass = UI.Raw(frame, "Glass", ProcTex.VerticalGradient(64, new Color(0.6f, 0.7f, 0.8f, 0f), new Color(0.6f, 0.7f, 0.8f, 0.06f)), Color.white);
            glass.rectTransform.Stretch();
            var barC = Theme.Hex("0B0E10");
            foreach (float x in new[] { 1f / 3f, 2f / 3f })
            {
                var bar = UI.Image(frame, "Mullion", barC).rectTransform;
                bar.anchorMin = new Vector2(x, 0); bar.anchorMax = new Vector2(x, 1);
                bar.sizeDelta = new Vector2(10, 0);
                var hl = UI.Image(bar, "Hl", Theme.A(Theme.Edge, 0.7f)).rectTransform;
                hl.anchorMin = new Vector2(0, 0); hl.anchorMax = new Vector2(0, 1);
                hl.sizeDelta = new Vector2(2, 0); hl.anchoredPosition = new Vector2(1, 0);
            }
            var transom = UI.Image(frame, "Transom", barC).rectTransform;
            transom.anchorMin = new Vector2(0, 0.72f); transom.anchorMax = new Vector2(1, 0.72f);
            transom.sizeDelta = new Vector2(0, 8);
            var border = UI.Image(frame, "Border", Theme.Edge, Theme.RoundOutline, true);
            border.rectTransform.Stretch();

            staticFx = UI.Raw(win, "Static", ProcTex.Static(256, 128, 4), new Color(1, 1, 1, 0));
            staticFx.rectTransform.Stretch();
            flash = UI.Raw(win, "Flash", Texture2D.whiteTexture, new Color(1f, 0.93f, 0.75f, 0));
            flash.rectTransform.Stretch();

            BuildBinoculars(win, seaTex);
            BuildGuideHud(win);
        }

        void BuildBinoculars(RectTransform win, Texture2D seaTex)
        {
            bino = UI.Node("Binoculars", win).Stretch();
            binoGroup = UI.Group(bino);
            binoGroup.blocksRaycasts = false;
            UI.Image(bino, "Back", Theme.Ink).rectTransform.Stretch();
            binoSea = UI.Raw(bino, "Zoom", seaTex, new Color(0.85f, 0.88f, 0.9f));
            binoSea.rectTransform.Stretch();
            binoShip = ShipView.Create(bino, "BinoShip");
            binoShip.Rt.anchorMin = binoShip.Rt.anchorMax = new Vector2(0.5f, 0.38f);
            binoShip.gameObject.SetActive(false);
            // маска: два круга
            var mask = ProcTex.Make(1024, 512, (x, y) =>
            {
                float u = (x + 0.5f) / 512f, v = (y + 0.5f) / 512f; // u 0..2, v 0..1
                float d1 = Vector2.Distance(new Vector2(u, v), new Vector2(0.72f, 0.5f));
                float d2 = Vector2.Distance(new Vector2(u, v), new Vector2(1.28f, 0.5f));
                float d = Mathf.Min(d1, d2);
                float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.40f, 0.47f, d));
                return new Color(0, 0, 0, a);
            });
            UI.Raw(bino, "Mask", mask, Color.white).rectTransform.Stretch();
            var label = UI.Text(bino, "Label", "БИНОКЛЬ  ×8", Theme.Mono, 20, Theme.A(Theme.Cold, 0.8f));
            label.rectTransform.At(24, 18, 400, 30);
            binoGroup.alpha = 0;
            bino.gameObject.SetActive(false);
        }

        void BuildGuideHud(RectTransform win)
        {
            guideHud = UI.Node("GuideHud", win);
            guideHud.anchorMin = new Vector2(0.5f, 1); guideHud.anchorMax = new Vector2(0.5f, 1);
            guideHud.pivot = new Vector2(0.5f, 1);
            guideHud.sizeDelta = new Vector2(720, 150);
            guideHud.anchoredPosition = new Vector2(0, -22);
            guideGroup = UI.Group(guideHud);
            guideGroup.blocksRaycasts = false;
            UI.Image(guideHud, "Bg", Theme.A(Theme.Ink, 0.72f), Theme.Round, true).rectTransform.Stretch();
            guideTitle = UI.Text(guideHud, "Title", "ПРОВОДКА", Theme.Mono, 20, Theme.Amber, TextAlignmentOptions.Top);
            guideTitle.rectTransform.At(0, 12, 720, 28);
            guideBar = UIBar.Create(guideHud, Theme.Beam, Theme.A(Theme.Edge, 0.8f), false);
            ((RectTransform)guideBar.transform).At(30, 48, 660, 14);
            guideLight = UI.Text(guideHud, "Light", "", Theme.Mono, 18, Theme.Text);
            guideLight.rectTransform.At(30, 72, 330, 26);
            guideTime = UI.Text(guideHud, "Time", "", Theme.Mono, 18, Theme.Dim, TextAlignmentOptions.TopRight);
            guideTime.rectTransform.At(360, 72, 330, 26);
            guideDark = UI.Text(guideHud, "Dark", "", Theme.Mono, 20, Theme.Danger, TextAlignmentOptions.Top);
            guideDark.rectTransform.At(0, 104, 720, 30);
            guideHint = UI.Text(win, "Hint", "Веди мышью — луч следует за курсором. Удерживай ЛКМ, чтобы светить. Нужно 10 с света.",
                Theme.SerifItalic, 24, Theme.A(Theme.Beam, 0.9f), TextAlignmentOptions.Bottom);
            guideHint.rectTransform.anchorMin = new Vector2(0, 0); guideHint.rectTransform.anchorMax = new Vector2(1, 0);
            guideHint.rectTransform.pivot = new Vector2(0.5f, 0);
            guideHint.rectTransform.sizeDelta = new Vector2(-200, 60);
            guideHint.rectTransform.anchoredPosition = new Vector2(0, 34);
            guideHint.alpha = 0;
            guideGroup.alpha = 0;
        }

        public void Bind(NightManager manager) => m = manager;

        // ---------- команды от GameRoot ----------

        public void Present(VesselData v)
        {
            ship.gameObject.SetActive(true);
            ship.Setup(v);
            ship.FacingLeft = false;
            ship.LightsOut = 0;
            ship.Lit = 0;
            binoShip.gameObject.SetActive(true);
            binoShip.Setup(v);
            var rnd = new System.Random(v.look.seed);
            sx = 0.30f + (float)rnd.NextDouble() * 0.32f;
            p2x = 0.50f + ((v.look.seed % 3) - 1) * 0.05f;
            pathT = 0; drift = 0; alpha = 0; lit = 0; fogBoost = 0; Approach = 0;
            Current = Mode.Contact;
            modeTime = 0;
        }

        public void Clear()
        {
            Current = Mode.Empty;
            ship.gameObject.SetActive(false);
            binoShip.gameObject.SetActive(false);
            ship.StopLamp();
            binoOn = false;
        }

        public void StartGuide(bool showHint)
        {
            Current = Mode.Guiding;
            modeTime = 0;
            expandTarget = 1;
            ship.StopLamp();
            binoOn = false;
            guideTitle.text = "ПРОВОДКА  «" + (ship.Vessel != null ? ship.Vessel.callsign : "") + "»";
            hintTime = showHint ? 7f : 0f;
        }
        float hintTime;

        public void EndGuide(GuideResult r)
        {
            Current = r == GuideResult.Arrived ? Mode.Arrive : Mode.Lost;
            modeTime = 0;
            lightHeld = false;
        }

        public void Refused() { Current = Mode.Refuse; modeTime = 0; ship.FacingLeft = true; ship.StopLamp(); binoOn = false; }
        public void LostInFog() { Current = Mode.Fog; modeTime = 0; ship.StopLamp(); binoOn = false; }
        public void Collapse() => expandTarget = 0;
        public bool Busy => Current == Mode.Arrive || Current == Mode.Lost || Current == Mode.Refuse || Current == Mode.Fog
                            ? modeTime < 2.6f : false;

        /// <summary>Проверка началась: бинокль, лампа.</summary>
        public void CheckStarted(CheckType type)
        {
            if (ship.Vessel == null) return;
            if (type == CheckType.Inspection)
            {
                binoOn = true;
                binoHold = 0;
                bino.gameObject.SetActive(true);
                SoundBank.I?.Play(Sfx.Shutter, 0.7f);
            }
            else if (type == CheckType.Lamp)
            {
                flashTime = 1.2f;
                var res = ship.Vessel.Check(CheckType.Lamp);
                var mt = res != null ? Regex.Match(res.result, "серией «([^»]+)»") : Match.Empty;
                string code = mt.Success ? mt.Groups[1].Value : "· · ·";
                lampDelay = 1.6f;
                pendingCode = code;
            }
        }
        float lampDelay;
        string pendingCode;

        public void CheckFinished(CheckType type)
        {
            if (type == CheckType.Inspection) binoHold = 1.2f;
            if (type == CheckType.Lamp) { lampStop = 2.5f; }
        }
        float lampStop;

        public void Horror(HorrorKind kind)
        {
            switch (kind)
            {
                case HorrorKind.Static:
                    staticTime = 0.9f;
                    SoundBank.I?.Play(Sfx.StaticBurst, 0.8f);
                    break;
                case HorrorKind.WindowFigure:
                    figureTime = 1.1f;
                    SoundBank.I?.Play(Sfx.Stinger, 0.9f);
                    break;
                case HorrorKind.EchoLine:
                    SoundBank.I?.Play(Sfx.Whisper, 0.9f);
                    break;
            }
        }

        public void SetLightHeld(bool held) => lightHeld = held;

        /// <summary>Направить луч без мыши (автотур). Действует один кадр.</summary>
        public void ForceAim(float deg) => forcedAim = deg;
        float? forcedAim;

        /// <summary>Угол от начала луча до судна — для автотура.</summary>
        public float ShipAngle
        {
            get
            {
                if (ship == null || ship.Vessel == null) return 90f;
                var p = ship.Rt.anchoredPosition;
                return BeamGeometry.AngleTo(space.rect.width * 0.5f, cropBottom, p.x, p.y + ship.Width * 0.12f);
            }
        }

        // ---------- кадр ----------

        /// <summary>Игровой шаг. dt = 0 на паузе.</summary>
        public void Step(float dt, float uiDt)
        {
            t += dt;
            modeTime += dt;
            expand = Mathf.MoveTowards(expand, expandTarget, uiDt * 1.6f);
            LayoutWindow();

            float w = space.rect.width, h = space.rect.height;
            for (int i = 0; i < 3; i++)
            {
                var r = fog[i].uvRect;
                r.x += dt * (0.004f + i * 0.003f);
                fog[i].uvRect = r;
                var c = fog[i].color;
                c.a = 0.16f + i * 0.06f + fogBoost * 0.25f;
                fog[i].color = c;
            }

            // Луч.
            Vector2 origin = new Vector2(w * 0.5f, cropBottom);
            bool guiding = Current == Mode.Guiding;
            if (guiding && dt > 0 && forcedAim.HasValue)
            {
                AimDeg = Mathf.LerpAngle(AimDeg, Mathf.Clamp(forcedAim.Value, 10f, 170f), 1f - Mathf.Exp(-dt * 14f));
            }
            else if (guiding && dt > 0)
            {
                var mouse = Mouse.current;
                if (mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(space, mouse.position.ReadValue(), null, out var lp))
                {
                    float target = Mathf.Clamp(BeamGeometry.AngleTo(origin.x, origin.y, lp.x, lp.y), 10f, 170f);
                    if (lp.y < origin.y) target = lp.x < origin.x ? 170f : 10f;
                    AimDeg = Mathf.LerpAngle(AimDeg, target, 1f - Mathf.Exp(-dt * Settings.BeamRate));
                }
            }
            else if (!guiding)
            {
                AimDeg = 90 + Mathf.Sin(t * 0.22f) * 48f;
            }
            float beamOn = guiding ? (m != null && m.Beam != null && m.Beam.BeamOn ? 1f : (lightHeld ? 0.25f : 0.06f)) : 0.07f;
            var cc = cone.color;
            cc.a = Mathf.Lerp(cc.a, beamOn * (guiding ? 0.55f : 1f), 1f - Mathf.Exp(-Mathf.Max(dt, uiDt) * 18f));
            cone.color = cc;
            float len = Mathf.Sqrt(w * w + h * h) * 0.9f;
            cone.rectTransform.sizeDelta = new Vector2(len * 320f / 512f, len);
            cone.rectTransform.anchoredPosition = origin;
            cone.rectTransform.localEulerAngles = new Vector3(0, 0, AimDeg - 90f);

            StepShip(dt, w, h, origin);
            StepBinoculars(dt, uiDt);
            StepFx(dt, uiDt, w, h);
            StepGuideHud(uiDt);
            forcedAim = null;
        }

        float cropBottom;
        int homeIndex = -1;
        /// <summary>Последний из панелей, которые развёрнутое окно должно перекрыть.</summary>
        public RectTransform RaiseAbove;

        void LayoutWindow()
        {
            float e = Mathf.SmoothStep(0, 1, expand);
            float x = Mathf.Lerp(NormalRect.x, ExpandedRect.x, e), y = Mathf.Lerp(NormalRect.y, ExpandedRect.y, e);
            float ww = Mathf.Lerp(NormalRect.width, ExpandedRect.width, e), wh = Mathf.Lerp(NormalRect.height, ExpandedRect.height, e);
            Window.At(x, y, ww, wh);
            frameGroup.alpha = 1f - e;
            // Развёрнутое окно должно перекрывать схему, радио и журнал.
            if (RaiseAbove != null)
            {
                if (homeIndex < 0) homeIndex = Window.GetSiblingIndex();
                if (expand > 0.001f)
                {
                    int target = RaiseAbove.GetSiblingIndex();
                    if (Window.GetSiblingIndex() < target) Window.SetSiblingIndex(target);
                }
                else if (Window.GetSiblingIndex() != homeIndex) Window.SetSiblingIndex(homeIndex);
            }
            float s = Mathf.Max(ww / ImgW, wh / ImgH);
            float iw = ImgW * s, ih = ImgH * s;
            space.sizeDelta = new Vector2(iw, ih);
            cropBottom = (ih - wh) * 0.25f;
            space.anchoredPosition = new Vector2(-(iw - ww) * 0.5f, -cropBottom);
        }

        Vector2 PathPoint(float p)
        {
            var a = new Vector2(sx, HorizonV);
            var b = new Vector2(Mathf.Lerp(sx, 0.5f, 0.25f), 0.62f);
            var c = new Vector2(p2x, 0.46f);
            var d = new Vector2(0.57f, 0.30f);
            var e = new Vector2(0.64f, 0.19f);
            if (p <= 1f)
            {
                float s = Mathf.Clamp01(p) * 3f;
                int i = Mathf.Min(2, (int)s);
                float f = s - i;
                Vector2 p0 = i == 0 ? a : (i == 1 ? a : b), p1 = i == 0 ? a : (i == 1 ? b : c),
                        p2 = i == 0 ? b : (i == 1 ? c : d), p3 = i == 0 ? c : (i == 1 ? d : e);
                return CatmullRom(p0, p1, p2, p3, f);
            }
            return Vector2.Lerp(d, e, Mathf.Clamp01(p - 1f));
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        void StepShip(float dt, float w, float h, Vector2 origin)
        {
            if (Current == Mode.Empty || ship.Vessel == null) { ShipInBeam = false; return; }
            float targetAlpha = 0.4f;
            float targetLit = 0;
            switch (Current)
            {
                case Mode.Contact:
                    pathT = Mathf.MoveTowards(pathT, Mathf.Clamp01(Approach) * 0.22f, dt * 0.05f);
                    targetAlpha = 0.35f + 0.45f * Mathf.Clamp01(Approach * 1.4f + 0.2f);
                    drift = Mathf.MoveTowards(drift, 0, dt * 0.02f);
                    break;
                case Mode.Guiding:
                {
                    var beam = m?.Beam;
                    float prog = beam != null ? beam.Progress : 0;
                    pathT = Mathf.MoveTowards(pathT, 0.22f + 0.78f * prog, dt * 0.25f);
                    float dark = beam != null ? Mathf.Clamp01(beam.DarkTime / Rules.GuideDarknessLimit) : 0;
                    bool shipLit = beam != null && beam.ShipLit;
                    float wander = Mathf.PerlinNoise(t * 0.35f, ship.Vessel.look.seed * 0.1f) * 2f - 1f;
                    if (shipLit) drift *= Mathf.Exp(-dt * 0.8f);
                    else drift += wander * dt * (0.012f + dark * 0.05f);
                    drift = Mathf.Clamp(drift, -0.16f, 0.16f);
                    targetAlpha = Mathf.Lerp(0.85f, 0.2f, dark);
                    targetLit = shipLit ? 1f : 0f;
                    fogBoost = dark;
                    break;
                }
                case Mode.Arrive:
                    pathT = Mathf.Min(2f, pathT + dt * 0.4f);
                    targetAlpha = modeTime < 1.2f ? 0.95f : 0f;
                    targetLit = modeTime < 0.8f ? 1f : 0.3f;
                    fogBoost = Mathf.MoveTowards(fogBoost, 0, dt);
                    break;
                case Mode.Lost:
                    ship.LightsOut = Mathf.Clamp01(modeTime / 1.6f);
                    drift += Mathf.Sign(drift == 0 ? 1 : drift) * dt * 0.04f;
                    targetAlpha = 0;
                    fogBoost = Mathf.MoveTowards(fogBoost, 1, dt);
                    break;
                case Mode.Refuse:
                    pathT = Mathf.Max(0, pathT - dt * 0.05f);
                    drift -= dt * 0.03f;
                    targetAlpha = modeTime < 1f ? 0.6f : 0f;
                    break;
                case Mode.Fog:
                    targetAlpha = 0;
                    fogBoost = Mathf.MoveTowards(fogBoost, 1, dt * 0.6f);
                    break;
            }
            alpha = Mathf.MoveTowards(alpha, targetAlpha, dt * (Current == Mode.Contact ? 0.3f : 0.6f));
            lit = Mathf.MoveTowards(lit, targetLit, dt * 4f);

            var n = PathPoint(pathT);
            n.x += drift;
            float closeness = Mathf.Clamp01((HorizonV - n.y) / (HorizonV - 0.19f));
            float wn = 0.035f + Mathf.Pow(closeness, 1.4f) * 0.2f;
            var pos = new Vector2(n.x * w, n.y * h);
            ship.Rt.anchoredPosition = pos;
            ship.Width = wn * w;
            ship.Alpha = alpha;
            ship.Lit = lit;
            ship.Sway = 0.6f + closeness;
            ship.Step(dt);

            // Попадание в луч: центр и четверти корпуса чуть выше ватерлинии.
            float lift = ship.Width * 0.12f, q = ship.Width * 0.25f;
            float range = Mathf.Sqrt(w * w + h * h);
            ShipInBeam = Current == Mode.Guiding &&
                         (BeamGeometry.IsLit(origin.x, origin.y, AimDeg, BeamHalfWidth, range, pos.x, pos.y + lift) ||
                          BeamGeometry.IsLit(origin.x, origin.y, AimDeg, BeamHalfWidth, range, pos.x - q, pos.y + lift) ||
                          BeamGeometry.IsLit(origin.x, origin.y, AimDeg, BeamHalfWidth, range, pos.x + q, pos.y + lift));

            // Лампа.
            if (lampDelay > 0)
            {
                lampDelay -= dt;
                if (lampDelay <= 0 && pendingCode != null) { ship.PlayLamp(pendingCode); binoShip.PlayLamp(pendingCode); pendingCode = null; }
            }
            if (lampStop > 0)
            {
                lampStop -= dt;
                if (lampStop <= 0) { ship.StopLamp(); binoShip.StopLamp(); }
            }
        }

        void StepBinoculars(float dt, float uiDt)
        {
            if (binoOn && binoHold > 0)
            {
                binoHold -= dt;
                if (binoHold <= 0) binoOn = false;
            }
            binoGroup.alpha = Mathf.MoveTowards(binoGroup.alpha, binoOn ? 1 : 0, Mathf.Max(dt, uiDt * 0.2f) * 3f);
            bool show = binoGroup.alpha > 0.001f;
            if (bino.gameObject.activeSelf != show) bino.gameObject.SetActive(show);
            if (!show || ship.Vessel == null) return;

            float ww = Window.rect.width, wh = Window.rect.height;
            float iw = space.rect.width, ih = space.rect.height;
            var sp = ship.Rt.anchoredPosition;
            float uvW = Mathf.Max(ship.Width * 2.4f / iw, 0.05f);
            float uvH = uvW * (wh / ww) * (iw / ih);
            float cu = sp.x / iw, cv = sp.y / ih + uvH * 0.1f;
            binoSea.uvRect = new Rect(cu - uvW * 0.5f, cv - uvH * 0.5f, uvW, uvH);
            binoShip.Width = Mathf.Min(ww * 0.42f, ship.Width / (uvW * iw) * ww);
            binoShip.Rt.anchoredPosition = Vector2.zero;
            binoShip.Alpha = Mathf.Max(0.75f, ship.Alpha);
            binoShip.Lit = 0.35f;
            binoShip.Sway = 1.2f;
            binoShip.Step(dt);
        }

        void StepFx(float dt, float uiDt, float w, float h)
        {
            // силуэт на камнях
            if (figureTime > 0)
            {
                figureTime -= Mathf.Max(dt, 0);
                float a = Mathf.Clamp01(Mathf.Min(1.1f - figureTime, figureTime) * 5f) * 0.92f;
                var fr = figure.rectTransform;
                fr.anchoredPosition = new Vector2(0.36f * w, 0.24f * h);
                fr.sizeDelta = new Vector2(h * 0.05f, h * 0.125f);
                figure.color = new Color(1, 1, 1, a);
            }
            else if (figure.color.a > 0) figure.color = new Color(1, 1, 1, 0);

            if (staticTime > 0)
            {
                staticTime -= Mathf.Max(dt, 0);
                float a = Mathf.Clamp01(staticTime) * (0.25f + 0.35f * Mathf.PerlinNoise(t * 30f, 0.5f));
                staticFx.color = new Color(1, 1, 1, a);
                staticFx.uvRect = new Rect(Random.value, Random.value, 3, 2);
            }
            else if (staticFx.color.a > 0) staticFx.color = new Color(1, 1, 1, 0);

            // вспышки лампы смотрителя: три коротких
            if (flashTime > 0)
            {
                flashTime -= Mathf.Max(dt, 0);
                float ph = (1.2f - flashTime) / 0.4f;
                float pulse = Mathf.Clamp01(1f - Mathf.Abs((ph % 1f) - 0.3f) * 4f);
                flash.color = new Color(1f, 0.93f, 0.75f, pulse * 0.14f);
                if (flashTime <= 0) flash.color = new Color(1, 1, 1, 0);
            }

            float dk = Current == Mode.Guiding && m?.Beam != null ? Mathf.Clamp01(m.Beam.DarkTime / Rules.GuideDarknessLimit) * 0.35f : 0f;
            darkness.color = new Color(0, 0, 0, Mathf.MoveTowards(darkness.color.a, dk, Mathf.Max(dt, uiDt) * 2f));
        }

        void StepGuideHud(float uiDt)
        {
            bool show = Current == Mode.Guiding && m?.Beam != null;
            guideGroup.alpha = Mathf.MoveTowards(guideGroup.alpha, show ? 1 : 0, uiDt * 4f);
            if (hintTime > 0 && show) hintTime -= uiDt;
            guideHint.alpha = Mathf.MoveTowards(guideHint.alpha, show && hintTime > 0 ? 1 : 0, uiDt * 2f);
            if (!show) return;
            var b = m.Beam;
            guideBar.Target = b.Progress;
            guideLight.text = $"СВЕТ  {b.LightTime:0.0} / {Rules.GuideRequiredLight:0} с";
            guideTime.text = $"ОСТАЛОСЬ  {Mathf.Max(0, b.TimeLeft):0} с";
            if (m.Resources.Fuel <= 0.001f)
                guideDark.text = $"ТОПЛИВО КОНЧИЛОСЬ — луч погас  ·  {b.DarknessLeft:0.0} с";
            else if (b.DarkTime > 0.05f)
                guideDark.text = $"СУДНО В ТЕМНОТЕ  ·  потеряем через {b.DarknessLeft:0.0} с";
            else guideDark.text = "";
        }
    }
}
