using System;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Пользовательские настройки (PlayerPrefs): громкость, режим экрана, скорость текста, отклик луча.</summary>
    public static class Settings
    {
        public static readonly string[] VolumeNames = { "Выкл", "25%", "50%", "75%", "100%" };
        public static readonly string[] TextNames = { "Медленно", "Обычно", "Быстро", "Сразу" };
        public static readonly string[] BeamNames = { "Плавно", "Обычно", "Резко" };

        static readonly float[] TextFactors = { 0.6f, 1f, 1.8f, 0f };
        static readonly float[] BeamRates = { 7f, 14f, 32f };

        /// <summary>Индекс громкости 0..4 (шаг 25%).</summary>
        public static int Volume { get; private set; } = 4;
        public static bool Fullscreen { get; private set; } = true;
        /// <summary>0 медленно, 1 обычно, 2 быстро, 3 сразу.</summary>
        public static int TextSpeed { get; private set; } = 1;
        /// <summary>0 плавно, 1 обычно, 2 резко.</summary>
        public static int Beam { get; private set; } = 1;

        public static event Action Changed;

        public static float VolumeFactor => Volume * 0.25f;
        /// <summary>Множитель скорости печати; 0 — текст сразу целиком.</summary>
        public static float TextFactor => TextFactors[TextSpeed];
        /// <summary>Скорость доводки луча к мыши (1/с).</summary>
        public static float BeamRate => BeamRates[Beam];

        static bool loaded;

        public static void Load()
        {
            Volume = Mathf.Clamp(PlayerPrefs.GetInt("ll.volume", 4), 0, 4);
            Fullscreen = PlayerPrefs.GetInt("ll.fullscreen", Screen.fullScreen ? 1 : 0) == 1;
            TextSpeed = Mathf.Clamp(PlayerPrefs.GetInt("ll.text", 1), 0, 3);
            Beam = Mathf.Clamp(PlayerPrefs.GetInt("ll.beam", 1), 0, 2);
            loaded = true;
            Apply(false);
        }

        public static void SetVolume(int v) { Volume = Mathf.Clamp(v, 0, 4); Commit(false); }
        public static void SetFullscreen(bool on) { Fullscreen = on; Commit(true); }
        public static void SetTextSpeed(int v) { TextSpeed = Mathf.Clamp(v, 0, 3); Commit(false); }
        public static void SetBeam(int v) { Beam = Mathf.Clamp(v, 0, 2); Commit(false); }

        static void Commit(bool screen)
        {
            PlayerPrefs.SetInt("ll.volume", Volume);
            PlayerPrefs.SetInt("ll.fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("ll.text", TextSpeed);
            PlayerPrefs.SetInt("ll.beam", Beam);
            PlayerPrefs.Save();
            Apply(screen);
        }

        static void Apply(bool screen)
        {
            if (!loaded) return;
            if (SoundBank.I != null) SoundBank.I.Master = VolumeFactor;
            if (screen && !Application.isEditor)
            {
                if (Fullscreen)
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    var r = Screen.currentResolution;
                    int w = Mathf.Min(1600, r.width - 160), h = Mathf.RoundToInt(w * 9f / 16f);
                    Screen.SetResolution(w, h, FullScreenMode.Windowed);
                }
            }
            Changed?.Invoke();
        }
    }
}
