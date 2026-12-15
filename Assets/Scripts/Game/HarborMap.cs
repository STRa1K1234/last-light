using System;
using System.Collections.Generic;
using LastLight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight.Game
{
    /// <summary>
    /// Схема гавани: бумажная карта (процедурная), маяк, рифы, гавань,
    /// маркер текущего судна (клик — открыть контакт), отметки прошлых судов.
    /// </summary>
    public class HarborMap : MonoBehaviour
    {
        public event Action MarkerClicked;

        static readonly Vector2 Lighthouse = new Vector2(0.47f, 0.17f);
        static readonly Vector2 Gap = new Vector2(0.5f, 0.45f);
        static readonly Vector2 Harbor = new Vector2(0.83f, 0.31f);

        RectTransform area;
        UIButton marker;
        Image markerDot, markerRing;
        TextMeshProUGUI markerLabel, status;
        RectTransform route;
        readonly List<Image> routeDots = new List<Image>();
        readonly List<GameObject> past = new List<GameObject>();
        Vector2 start;
        float progress, pulse;
        bool hailing, visible;

        public static HarborMap Create(RectTransform stage)
        {
            var root = UI.Node("HarborMap", stage).At(1204, 76, 692, 330);
            var m = root.gameObject.AddComponent<HarborMap>();
            m.Build(root);
            return m;
        }

        void Build(RectTransform root)
        {
            UI.Image(root, "Shadow", new Color(0, 0, 0, 0.5f), Theme.Round, true).rectTransform.Stretch(-6, -4, -6, -10);
            area = UI.Node("Chart", root).Stretch();
            UI.Raw(area, "Paper", PaintChart(1024, 488), Color.white).rectTransform.Stretch();

            Label("СОЛЬСКАЯ ГАВАНЬ", Harbor + new Vector2(0.0f, -0.13f), 15, Theme.PaperInk, true);
            Label("Кремнёв мыс", Lighthouse + new Vector2(0.0f, -0.11f), 15, Theme.PaperDim, false);
            Label("рифы", new Vector2(0.30f, 0.40f), 14, Theme.PaperDim, false);
            Label("рифы", new Vector2(0.67f, 0.47f), 14, Theme.PaperDim, false);
            var title = UI.Text(area, "Title", "СХЕМА ПОДХОДОВ · лист 3", Theme.Mono, 14, Theme.A(Theme.PaperInk, 0.75f));
            title.rectTransform.At(16, 10, 400, 22);

            var lh = UI.Image(area, "LighthouseGlow", Theme.A(Theme.Amber, 0.55f), Theme.Glow).rectTransform;
            Place(lh, Lighthouse, 46);
            var lhDot = UI.Image(area, "Lighthouse", Theme.PaperRed, Theme.Circle).rectTransform;
            Place(lhDot, Lighthouse, 12);

            route = UI.Node("Route", area).Stretch();
            for (int i = 0; i < 18; i++)
            {
                var d = UI.Image(route, "R" + i, Theme.A(Theme.PaperRed, 0.6f), Theme.Circle);
                d.rectTransform.sizeDelta = new Vector2(5, 5);
                routeDots.Add(d);
            }

            marker = UI.Button(area, "", BtnStyle.Ghost, () => MarkerClicked?.Invoke(), 16);
            var mrt = (RectTransform)marker.transform;
            mrt.anchorMin = mrt.anchorMax = Vector2.zero;
            mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(56, 56);
            marker.Bg.color = new Color(0, 0, 0, 0);
            if (marker.Frame != null) marker.Frame.enabled = false;
            markerRing = UI.Image(mrt, "Ring", Theme.A(Theme.PaperRed, 0.8f), Theme.RoundOutline);
            markerRing.rectTransform.Center(40, 40);
            markerDot = UI.Image(mrt, "Dot", Theme.PaperRed, Theme.Circle);
            markerDot.rectTransform.Center(14, 14);
            markerLabel = UI.Text(mrt, "Callsign", "", Theme.SerifBold, 17, Theme.PaperInk, TextAlignmentOptions.Left);
            markerLabel.rectTransform.anchorMin = markerLabel.rectTransform.anchorMax = new Vector2(1, 0.5f);
            markerLabel.rectTransform.pivot = new Vector2(0, 0.5f);
            markerLabel.rectTransform.sizeDelta = new Vector2(220, 28);
            markerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            marker.gameObject.SetActive(false);

            status = UI.Text(area, "Status", "", Theme.SerifItalic, 17, Theme.PaperRed, TextAlignmentOptions.BottomLeft);
            status.rectTransform.anchorMin = new Vector2(0, 0); status.rectTransform.anchorMax = new Vector2(0.6f, 0);
            status.rectTransform.pivot = new Vector2(0, 0);
            status.rectTransform.sizeDelta = new Vector2(0, 26);
            status.rectTransform.anchoredPosition = new Vector2(16, 10);
        }

        TextMeshProUGUI Label(string text, Vector2 at, float size, Color c, bool bold)
        {
            var l = UI.Text(area, "L_" + text, text, bold ? Theme.SerifBold : Theme.SerifItalic, size, c, TextAlignmentOptions.Center);
            l.rectTransform.anchorMin = l.rectTransform.anchorMax = at;
            l.rectTransform.sizeDelta = new Vector2(240, 24);
            l.textWrappingMode = TextWrappingModes.NoWrap;
            return l;
        }

        static void Place(RectTransform rt, Vector2 at, float size)
        {
            rt.anchorMin = rt.anchorMax = at;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;
        }

        // ---------- состояние ----------

        /// <summary>Судно ждёт ответа на радио (маркер мигает, по нему можно кликнуть).</summary>
        public void ShowHail(VesselData v)
        {
            var rnd = new System.Random(v.look.seed * 7 + 1);
            start = new Vector2(0.12f + (float)rnd.NextDouble() * 0.5f, 0.9f);
            progress = 0;
            hailing = true;
            visible = true;
            marker.gameObject.SetActive(true);
            marker.SetInteractable(true);
            markerLabel.text = "  «" + v.callsign + "»  · сигнал";
            status.text = "Входящий сигнал. Нажми на отметку или «Радио».";
        }

        public void SetContact(VesselData v)
        {
            hailing = false;
            visible = true;
            marker.SetInteractable(false);
            markerLabel.text = "  «" + v.callsign + "»";
            status.text = "";
        }

        public void SetProgress(float p) => progress = Mathf.Clamp01(p);

        public void Hide()
        {
            visible = false;
            hailing = false;
            marker.gameObject.SetActive(false);
            status.text = "";
        }

        public void SetStatus(string s) => status.text = s;

        /// <summary>Отметки итогов текущей ночи и прошлых: в гавани — точки у причала, потерянные — крестики на рифах.</summary>
        public void ShowOutcomes(NightManager m)
        {
            foreach (var g in past) Destroy(g);
            past.Clear();
            int arrived = 0, lost = 0;
            foreach (var night in m.Data.nights)
                foreach (var v in night.vessels)
                {
                    if (!m.Journal.Has(v.id)) continue;
                    var o = m.Journal.Get(v.id).Outcome;
                    if (o == VesselOutcome.Arrived)
                    {
                        var at = Harbor + new Vector2(-0.04f + (arrived % 5) * 0.022f, 0.02f - (arrived / 5) * 0.04f);
                        var d = UI.Image(area, "Moored", Theme.A(Theme.PaperInk, 0.85f), Theme.Circle).rectTransform;
                        Place(d, at, 9);
                        past.Add(d.gameObject);
                        arrived++;
                    }
                    else if (o == VesselOutcome.Lost)
                    {
                        var at = new Vector2(0.36f + (lost % 3) * 0.12f, 0.5f - (lost / 3) * 0.05f);
                        var x = UI.Text(area, "Wreck", "×", Theme.SerifBold, 26, Theme.PaperRed, TextAlignmentOptions.Center);
                        Place(x.rectTransform, at, 30);
                        past.Add(x.gameObject);
                        lost++;
                    }
                }
        }

        Vector2 RoutePoint(float p)
        {
            if (p < 0.55f) return Vector2.Lerp(start, Gap, p / 0.55f);
            float q = (p - 0.55f) / 0.45f;
            var mid = new Vector2(0.62f, 0.34f);
            return Vector2.Lerp(Vector2.Lerp(Gap, mid, q), Vector2.Lerp(mid, Harbor, q), q);
        }

        void Update()
        {
            pulse += UI.Dt;
            if (!visible) { route.gameObject.SetActive(false); return; }
            route.gameObject.SetActive(true);
            var pos = RoutePoint(progress);
            var mrt = (RectTransform)marker.transform;
            mrt.anchorMin = mrt.anchorMax = pos;
            mrt.anchoredPosition = Vector2.zero;
            float k = hailing ? 0.5f + 0.5f * Mathf.Sin(pulse * 6f) : 1f;
            markerRing.rectTransform.localScale = Vector3.one * (hailing ? 0.8f + (pulse * 1.2f % 1f) * 0.8f : 1f);
            markerRing.color = Theme.A(Theme.PaperRed, hailing ? 1f - (pulse * 1.2f % 1f) : 0.5f);
            markerDot.color = Theme.A(Theme.PaperRed, 0.5f + 0.5f * k);
            for (int i = 0; i < routeDots.Count; i++)
            {
                float p = (float)i / (routeDots.Count - 1);
                var rt = routeDots[i].rectTransform;
                rt.anchorMin = rt.anchorMax = RoutePoint(p);
                rt.anchoredPosition = Vector2.zero;
                routeDots[i].color = Theme.A(Theme.PaperRed, p < progress ? 0.15f : (hailing ? 0.0f : 0.5f));
            }
        }

        // ---------- рисование карты ----------

        static Texture2D PaintChart(int w, int h)
        {
            var paper = Theme.Paper;
            float aspect = (float)w / h;
            return ProcTex.Make(w, h, (x, y) =>
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float blot = ProcTex.Fbm(u, v, 4, 4, 31);
                float fine = ProcTex.Hash(x, y, 77);
                float ex = Mathf.Min(u, 1 - u) * aspect, ey = Mathf.Min(v, 1 - v);
                float edge = Mathf.Clamp01(1f - Mathf.Min(ex, ey) * 9f);
                float shade = 1f - (blot - 0.5f) * 0.14f - (fine - 0.5f) * 0.04f - edge * edge * 0.4f;
                var c = paper * shade;

                float land = LandField(u, v);
                var ink = Theme.PaperInk;
                if (land > 0)
                {
                    // суша: штриховка
                    float hatch = Mathf.Abs(((u * aspect + v) * 70f) % 1f - 0.5f);
                    c = Color.Lerp(c, Color.Lerp(paper, ink, 0.25f) * shade, 0.5f);
                    if (hatch < 0.12f) c = Color.Lerp(c, ink, 0.25f);
                }
                // береговая линия
                float coast = Mathf.Abs(land);
                if (coast < 0.006f) c = Color.Lerp(c, ink, 0.85f * (1f - coast / 0.006f));
                // изобаты
                if (land < 0)
                {
                    float depth = -land;
                    for (int k = 1; k <= 3; k++)
                    {
                        float lv = 0.035f * k + (ProcTex.Fbm(u, v, 3, 2, 50 + k) - 0.5f) * 0.01f;
                        float dd = Mathf.Abs(depth - lv);
                        if (dd < 0.0022f && ((int)(u * 160) % 3 != 0)) c = Color.Lerp(c, ink, 0.35f);
                    }
                    // рифы
                    float reef = ReefField(u, v);
                    if (reef > 0) c = Color.Lerp(c, ink, Mathf.Clamp01(reef * 3f) * 0.6f);
                }
                // сетка
                float gu = Mathf.Abs((u * 8f) % 1f), gv = Mathf.Abs((v * 4f) % 1f);
                if (gu < 0.0025f * 8 || gv < 0.0025f * 4 * aspect / 2) c = Color.Lerp(c, Theme.PaperDim, 0.18f);
                c.a = 1;
                return c;
            });
        }

        /// <summary>&gt;0 — суша, &lt;0 — вода; модуль ~ расстояние до берега.</summary>
        static float LandField(float u, float v)
        {
            float n = (ProcTex.Fbm(u, v, 5, 4, 12) - 0.5f) * 0.06f;
            // нижний берег с мысом маяка
            float coastY = 0.11f + n + Mathf.Exp(-Mathf.Pow((u - 0.47f) / 0.06f, 2)) * 0.07f;
            float bottom = coastY - v;
            // правый массив с бухтой
            float right = (u - 0.72f - n * 0.6f) * 0.9f + Mathf.Max(0, v - 0.62f) * -0.6f;
            if (v > 0.62f) right -= (v - 0.62f) * 0.5f;
            float bay = 0.085f - Vector2.Distance(new Vector2(u * 1.8f, v), new Vector2(Harbor.x * 1.8f + 0.02f, Harbor.y));
            float channel = 0.03f - Mathf.Abs(v - Harbor.y - (u - Harbor.x) * 0.1f);
            if (u > 0.7f && u < Harbor.x) bay = Mathf.Max(bay, channel);
            right = Mathf.Min(right, -bay);
            return Mathf.Max(bottom, right);
        }

        static float ReefField(float u, float v)
        {
            float best = -1;
            for (int i = 0; i < 26; i++)
            {
                float ru = 0.18f + ProcTex.Hash(i, 1, 404) * 0.56f;
                float rv = 0.3f + ProcTex.Hash(i, 2, 404) * 0.26f;
                if (Mathf.Abs(ru - Gap.x) < 0.07f) continue; // проход
                float r = 0.006f + ProcTex.Hash(i, 3, 404) * 0.01f;
                float d = r - Vector2.Distance(new Vector2(u * 2.1f, v), new Vector2(ru * 2.1f, rv));
                best = Mathf.Max(best, d);
            }
            return best * 60f;
        }
    }
}
