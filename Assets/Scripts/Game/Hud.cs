using System;
using LastLight.Core;
using TMPro;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Верхняя панель: ночь, номер контакта, топливо, гавань, пауза. Плюс плашка подсказок обучения.</summary>
    public class Hud : MonoBehaviour
    {
        public event Action PausePressed;

        NightManager m;
        TextMeshProUGUI night, contact, fuelText, harborText;
        UIBar fuel, harbor;
        TextMeshProUGUI hintText;
        Fader hintFader;
        Fader fader;
        float lastFuel = -1, lastHarbor = -1;
        float fuelWarn;

        public static Hud Create(RectTransform stage)
        {
            var root = UI.Node("Hud", stage).At(0, 0, 1920, 60);
            var h = root.gameObject.AddComponent<Hud>();
            h.Build(root, stage);
            return h;
        }

        void Build(RectTransform root, RectTransform stage)
        {
            var bg = UI.Image(root, "Bg", Theme.A(Theme.Ink, 0.96f));
            bg.rectTransform.Stretch();
            var line = UI.Image(root, "Edge", Theme.A(Theme.Edge, 0.9f));
            line.rectTransform.At(0, 58, 1920, 2);

            var logo = UI.Text(root, "Logo", "ПОСЛЕДНИЙ СВЕТ", Theme.Mono, 15, Theme.Faint, TextAlignmentOptions.MidlineLeft);
            logo.rectTransform.At(24, 0, 200, 60);
            logo.characterSpacing = 6;

            night = UI.Text(root, "Night", "", Theme.Serif, 25, Theme.Text, TextAlignmentOptions.MidlineLeft);
            night.rectTransform.At(250, 0, 520, 60);
            night.textWrappingMode = TextWrappingModes.NoWrap;

            contact = UI.Text(root, "Contact", "", Theme.Mono, 18, Theme.Dim, TextAlignmentOptions.MidlineLeft);
            contact.rectTransform.At(790, 0, 220, 60);

            var fl = UI.Text(root, "FuelL", "ТОПЛИВО", Theme.Mono, 15, Theme.Dim, TextAlignmentOptions.MidlineRight);
            fl.rectTransform.At(1010, 0, 110, 60);
            fuel = UIBar.Create(root, Theme.Amber, Theme.A(Theme.PanelHi, 1f), false);
            fuel.GetComponent<RectTransform>().At(1132, 20, 200, 20);
            fuelText = UI.Text(root, "FuelV", "", Theme.Mono, 19, Theme.Amber, TextAlignmentOptions.MidlineLeft);
            fuelText.rectTransform.At(1342, 0, 70, 60);

            var hl = UI.Text(root, "HarborL", "ГАВАНЬ", Theme.Mono, 15, Theme.Dim, TextAlignmentOptions.MidlineRight);
            hl.rectTransform.At(1410, 0, 90, 60);
            harbor = UIBar.Create(root, Theme.Cold, Theme.A(Theme.PanelHi, 1f), false);
            harbor.GetComponent<RectTransform>().At(1512, 20, 200, 20);
            harborText = UI.Text(root, "HarborV", "", Theme.Mono, 19, Theme.Cold, TextAlignmentOptions.MidlineLeft);
            harborText.rectTransform.At(1722, 0, 64, 60);

            var pause = UI.Button(root, "Пауза", BtnStyle.Ghost, () => PausePressed?.Invoke(), 18);
            pause.GetComponent<RectTransform>().At(1792, 12, 108, 36);

            // Плашка подсказки — внизу окна на море.
            var hint = UI.Node("Hint", stage).At(140, 574, 928, 50);
            var hb = UI.Image(hint, "Bg", new Color(0.02f, 0.03f, 0.04f, 0.82f), Theme.Round, true);
            hb.rectTransform.Stretch();
            var hf = UI.Image(hint, "Frame", Theme.A(Theme.Amber, 0.45f), Theme.RoundOutline, true);
            hf.rectTransform.Stretch();
            hintText = UI.Text(hint, "Text", "", Theme.Serif, 20, Theme.Beam, TextAlignmentOptions.Center);
            hintText.rectTransform.Stretch(18, 2, 18, 2);
            hintText.enableAutoSizing = true;
            hintText.fontSizeMax = 20;
            hintText.fontSizeMin = 14;
            hintFader = Fader.On(hint);
            hintFader.Group.blocksRaycasts = false;

            fader = Fader.On(root, false);
        }

        public void Bind(NightManager manager)
        {
            m = manager;
            lastFuel = lastHarbor = -1;
        }

        public void SetVisible(bool on)
        {
            if (on && !fader.Visible) fader.Show();
            else if (!on && fader.Visible) fader.Hide();
        }

        /// <summary>Подсказка обучения; null или пустая строка — спрятать.</summary>
        public void SetHint(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                if (hintFader.Visible) hintFader.Hide();
                return;
            }
            if (hintText.text != text) hintText.text = text;
            if (!hintFader.Visible) hintFader.Show();
            hintFader.Group.blocksRaycasts = false;
        }

        void Update()
        {
            if (m == null || m.Night == null) return;
            var n = m.Night;
            string nt = $"<color={Theme.Rgb(Theme.Amber)}>НОЧЬ {n.number}</color>  <color={Theme.Rgb(Theme.Dim)}>·</color>  {n.title}";
            if (night.text != nt) night.text = nt;

            bool inNight = m.Phase == Phase.AwaitContact || m.Phase == Phase.Contact || m.Phase == Phase.Guiding || m.Phase == Phase.VesselResult;
            string ct = inNight ? $"КОНТАКТ {m.ContactNumber} / {Rules.VesselsPerNight}" : "";
            if (contact.text != ct) contact.text = ct;

            var r = m.Resources;
            if (lastFuel >= 0 && Mathf.Abs(r.Fuel - lastFuel) > 0.5f && m.Phase != Phase.Guiding) fuel.Flash();
            if (lastHarbor >= 0 && Mathf.Abs(r.Harbor - lastHarbor) > 0.5f) harbor.Flash();
            lastFuel = r.Fuel;
            lastHarbor = r.Harbor;

            fuel.Target = r.Fuel / Rules.MaxFuel;
            harbor.Target = r.Harbor / Rules.MaxHarbor;
            bool lowFuel = r.Fuel < Rules.GuideMinFuel;
            fuelWarn += UI.Dt;
            float blink = lowFuel ? Mathf.Sin(fuelWarn * 6f) * 0.5f + 0.5f : 0;
            var fc = lowFuel ? Color.Lerp(Theme.Danger, Theme.Amber, blink * 0.4f) : Theme.Amber;
            fuel.SetColor(fc);
            fuelText.color = fc;
            fuelText.text = Mathf.CeilToInt(r.Fuel - 0.001f).ToString();
            var hc = r.Harbor <= Rules.MimicDamage ? Theme.Danger : Theme.Cold;
            harbor.SetColor(hc);
            harborText.color = hc;
            harborText.text = Mathf.RoundToInt(r.Harbor).ToString();
        }
    }
}
