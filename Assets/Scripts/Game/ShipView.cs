using System;
using System.Collections.Generic;
using LastLight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Судно в окне: силуэт, ходовые огни, флаг, отражение, качка, сигнальная лампа.
    /// Опорная точка — центр ватерлинии. Все детали осмотра (огни, флаг, отражение) видны и издалека,
    /// но разобрать их можно только в бинокль.
    /// </summary>
    public class ShipView : MonoBehaviour
    {
        public RectTransform Rt { get; private set; }
        public VesselData Vessel { get; private set; }
        public ShipArt Art { get; private set; }

        /// <summary>Ширина судна в пикселях эталонного экрана.</summary>
        public float Width = 120;
        /// <summary>Общая видимость (туман).</summary>
        public float Alpha = 1;
        /// <summary>Освещённость лучом/прожектором 0..1.</summary>
        public float Lit;
        /// <summary>Сила качки.</summary>
        public float Sway = 1;
        /// <summary>Огни гаснут (судно теряется).</summary>
        public float LightsOut;
        public bool FacingLeft;

        /// <summary>Лампа загорается/гаснет (для звука): true — длинный сигнал.</summary>
        public event Action<bool> LampFlash;

        RectTransform body, hullRt, reflRt, lightsReflRt;
        RawImage hull, hullLit, refl;
        CanvasGroup group;
        RawImage flag;
        RectTransform flagRt;
        Image lampGlow, lampCore;
        readonly List<LightDot> dots = new List<LightDot>();
        float t, seedPhase;

        // Лампа: последовательность (вкл/выкл, длительность).
        readonly List<(bool on, float dur, bool dash)> lampSeq = new List<(bool, float, bool)>();
        int lampIndex;
        float lampTimer, lampLevel;
        bool lampPlaying;

        class LightDot
        {
            public Image Core, Halo, Refl;
            public Vector2 Anchor;
            public Color Color;
            public bool Steady;
            public float Phase;
        }

        public static ShipView Create(Transform parent, string name)
        {
            var rt = UI.Node(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            var v = rt.gameObject.AddComponent<ShipView>();
            v.Rt = rt;
            v.group = rt.gameObject.AddComponent<CanvasGroup>();
            v.group.blocksRaycasts = false;
            v.group.interactable = false;
            return v;
        }

        public void Setup(VesselData vessel)
        {
            Vessel = vessel;
            foreach (Transform ch in transform) Destroy(ch.gameObject);
            dots.Clear();
            lampPlaying = false;
            lampLevel = 0;
            Lit = 0;
            LightsOut = 0;
            FacingLeft = false;
            Alpha = 1;
            if (vessel == null) return;

            Art = ShipPainter.Paint(vessel.look);
            seedPhase = vessel.look.seed * 0.37f;

            // Отражение: отдельный узел, чтобы «неверное» отражение не качалось вместе с судном.
            reflRt = UI.Node("Reflection", transform);
            refl = reflRt.gameObject.AddComponent<RawImage>();
            refl.texture = Art.Reflection;
            refl.raycastTarget = false;
            reflRt.pivot = new Vector2(0.5f, 1f);
            reflRt.gameObject.SetActive(vessel.look.reflection != ReflectionState.Missing);
            lightsReflRt = UI.Node("LightReflections", reflRt);
            lightsReflRt.anchorMin = lightsReflRt.anchorMax = new Vector2(0.5f, 1f);
            lightsReflRt.pivot = new Vector2(0.5f, 1f);

            body = UI.Node("Body", transform);
            body.pivot = new Vector2(0.5f, 0f);
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);

            hullRt = UI.Node("Hull", body);
            hull = hullRt.gameObject.AddComponent<RawImage>();
            hull.texture = Art.Hull;
            hull.raycastTarget = false;
            hullLit = UI.Raw(hullRt, "Lit", Art.HullLit, new Color(1, 1, 1, 0));
            hullLit.rectTransform.Stretch();

            // Флаг висит на флагштоке и полощется к корме.
            if (vessel.look.flag != FlagState.None)
            {
                flagRt = UI.Node("Flag", hullRt);
                flag = flagRt.gameObject.AddComponent<RawImage>();
                flag.texture = Art.Flag;
                flag.raycastTarget = false;
                flagRt.pivot = new Vector2(1f, 1f);
            }

            // Ходовые огни.
            var red = new Color(1f, 0.28f, 0.2f);
            var green = new Color(0.35f, 1f, 0.55f);
            var white = new Color(1f, 0.94f, 0.82f);
            var ls = vessel.look.lights;
            bool allWhite = ls == LightsState.AllWhite;
            bool swap = ls == LightsState.Misplaced;
            AddDot(Art.Mast, white, allWhite);
            if (Art.HasMast2) AddDot(Art.Mast2, white, allWhite);
            AddDot(Art.Port, allWhite ? white : swap ? green : red, allWhite);
            AddDot(Art.Starboard, allWhite ? white : swap ? red : green, allWhite);
            if (ls != LightsState.Missing) AddDot(Art.Stern, white, allWhite);

            lampGlow = UI.Image(hullRt, "LampGlow", new Color(1f, 0.93f, 0.75f, 0), Theme.Glow);
            lampCore = UI.Image(hullRt, "LampCore", new Color(1f, 1f, 0.95f, 0), Theme.Circle);
            Layout();
        }

        void AddDot(Vector2 anchor, Color color, bool steady)
        {
            var d = new LightDot
            {
                Anchor = anchor,
                Color = color,
                Steady = steady,
                Phase = UnityEngine.Random.value * 10f,
                Halo = UI.Image(hullRt, "Halo", color, Theme.Glow),
                Core = UI.Image(hullRt, "Core", Color.white, Theme.Circle),
            };
            d.Refl = UI.Image(lightsReflRt, "LightRefl", color, Theme.Soft);
            dots.Add(d);
        }

        /// <summary>Запустить ответ лампы: код вида «· — ·», повторяется до <see cref="StopLamp"/>.</summary>
        public void PlayLamp(string code)
        {
            lampSeq.Clear();
            lampSeq.Add((false, 0.9f, false));
            foreach (var ch in code ?? "")
            {
                if (ch == '·' || ch == '.') { lampSeq.Add((true, 0.28f, false)); lampSeq.Add((false, 0.32f, false)); }
                else if (ch == '—' || ch == '-' || ch == '–') { lampSeq.Add((true, 0.85f, true)); lampSeq.Add((false, 0.32f, false)); }
            }
            lampSeq.Add((false, 1.4f, false));
            lampIndex = 0;
            lampTimer = lampSeq[0].dur;
            lampPlaying = true;
        }

        public void StopLamp() => lampPlaying = false;

        void Layout()
        {
            if (Art == null) return;
            float w = Width, h = Width / Art.Aspect;
            // Ватерлиния — в точке опоры.
            body.sizeDelta = new Vector2(w, h);
            hullRt.anchorMin = hullRt.anchorMax = new Vector2(0.5f, 0f);
            hullRt.pivot = new Vector2(0.5f, Art.Waterline);
            hullRt.sizeDelta = new Vector2(w, h);
            hullRt.anchoredPosition = Vector2.zero;
            hullRt.localScale = new Vector3(FacingLeft ? -1 : 1, 1, 1);

            reflRt.sizeDelta = new Vector2(w, h * 0.5f);

            float core = Mathf.Max(2.2f, w * 0.016f), halo = Mathf.Max(10f, w * 0.085f);
            foreach (var d in dots)
            {
                var p = new Vector2((d.Anchor.x - 0.5f) * w, (d.Anchor.y - Art.Waterline) * h);
                Place(d.Core.rectTransform, p, core);
                Place(d.Halo.rectTransform, p, halo);
                var rp = new Vector2(p.x, -(d.Anchor.y - Art.Waterline) * h * 0.9f);
                d.Refl.rectTransform.anchorMin = d.Refl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                d.Refl.rectTransform.anchoredPosition = rp;
                d.Refl.rectTransform.sizeDelta = new Vector2(halo * 0.5f, halo * 1.6f);
            }
            var lp = new Vector2((Art.Lamp.x - 0.5f) * w, (Art.Lamp.y - Art.Waterline) * h);
            Place(lampGlow.rectTransform, lp, Mathf.Max(26f, w * 0.3f));
            Place(lampCore.rectTransform, lp, Mathf.Max(4f, w * 0.03f));

            if (flagRt != null)
            {
                flagRt.anchorMin = flagRt.anchorMax = new Vector2(0.5f, 0f);
                flagRt.anchoredPosition = new Vector2((Art.FlagPole.x - 0.5f) * w, (Art.FlagPole.y - Art.Waterline) * h);
                flagRt.sizeDelta = new Vector2(w * 0.11f, w * 0.073f);
            }
        }

        static void Place(RectTransform rt, Vector2 p, float size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = p;
            rt.sizeDelta = new Vector2(size, size);
        }

        /// <summary>Анимация идёт по времени игры: в паузе судно замирает.</summary>
        public void Step(float dt)
        {
            if (Art == null) return;
            t += dt;
            Layout();

            float roll = (Mathf.Sin(t * 0.9f + seedPhase) * 1.6f + Mathf.Sin(t * 0.37f + seedPhase * 2) * 0.9f) * Sway;
            float heave = (Mathf.Sin(t * 1.1f + seedPhase) * 0.012f + Mathf.Sin(t * 0.5f) * 0.006f) * Width * Sway;
            body.localRotation = Quaternion.Euler(0, 0, roll);
            body.anchoredPosition = new Vector2(0, heave);

            // Нормальное отражение повторяет качку зеркально; «неверное» — стоит на месте.
            bool wrong = Vessel.look.reflection == ReflectionState.Wrong;
            reflRt.localRotation = wrong ? Quaternion.identity : Quaternion.Euler(0, 0, -roll);
            reflRt.anchoredPosition = wrong ? Vector2.zero : new Vector2(0, -heave);
            reflRt.localScale = new Vector3(FacingLeft ? -1 : 1, 1, 1);

            group.alpha = Mathf.Clamp01(Alpha);
            hullLit.color = new Color(1, 1, 1, Mathf.Clamp01(Lit) * 0.85f);
            refl.color = new Color(1, 1, 1, 1f + Lit * 0.3f);

            float lightsK = 1f - Mathf.Clamp01(LightsOut);
            for (int i = 0; i < dots.Count; i++)
            {
                var d = dots[i];
                float flick = d.Steady ? 1f
                    : 0.82f + 0.12f * Mathf.PerlinNoise(t * 3.1f + d.Phase, d.Phase) + 0.06f * Mathf.Sin(t * 17f + d.Phase);
                // Огни гаснут по очереди.
                float k = Mathf.Clamp01(lightsK * dots.Count - i * 0.6f) * flick;
                d.Core.color = new Color(Mathf.Lerp(1, d.Color.r, 0.35f), Mathf.Lerp(1, d.Color.g, 0.35f), Mathf.Lerp(1, d.Color.b, 0.35f), k);
                d.Halo.color = Theme.A(d.Color, 0.55f * k);
                d.Refl.color = Theme.A(d.Color, 0.22f * k);
            }

            if (flagRt != null)
            {
                float flap = Mathf.Sin(t * 5.3f + seedPhase) * 0.07f + Mathf.Sin(t * 11f) * 0.03f;
                bool limp = Vessel.look.flag == FlagState.Port && Vessel.id == "shore";
                flagRt.localScale = new Vector3(1f + flap, limp ? 0.95f : 1f - Mathf.Abs(flap) * 0.6f, 1);
                flagRt.localRotation = Quaternion.Euler(0, 0, limp ? 28f + flap * 20 : flap * 25f);
                flag.color = new Color(0.75f + Lit * 0.25f, 0.75f + Lit * 0.25f, 0.75f + Lit * 0.25f, 1);
            }

            StepLamp(dt);
        }

        void StepLamp(float dt)
        {
            bool on = false;
            if (lampPlaying && lampSeq.Count > 0)
            {
                lampTimer -= dt;
                while (lampTimer <= 0)
                {
                    lampIndex = (lampIndex + 1) % lampSeq.Count;
                    lampTimer += lampSeq[lampIndex].dur;
                    if (lampSeq[lampIndex].on) LampFlash?.Invoke(lampSeq[lampIndex].dash);
                }
                on = lampSeq[lampIndex].on;
            }
            lampLevel = Mathf.MoveTowards(lampLevel, on ? 1 : 0, dt * (on ? 25f : 12f));
            lampGlow.color = new Color(1f, 0.93f, 0.75f, lampLevel * 0.9f);
            lampCore.color = new Color(1f, 1f, 0.95f, lampLevel);
        }
    }
}
