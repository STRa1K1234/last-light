using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight.Game
{
    public enum Sfx { Click, Hover, BeepShort, BeepLong, Shutter, Stinger, Whisper, Foghorn, Chime, Arrive, Lost, Paper, Squelch, StaticBurst, Thud, Confirm }
    public enum Loop { Sea, Static, Drone, Hum, Teletype, Wind }

    /// <summary>Весь звук синтезируется при старте: без внешних файлов и лицензий.</summary>
    public class SoundBank : MonoBehaviour
    {
        const int Rate = 22050;
        public static SoundBank I { get; private set; }

        readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        readonly Dictionary<Loop, AudioSource> loops = new Dictionary<Loop, AudioSource>();
        readonly Dictionary<Loop, float> targets = new Dictionary<Loop, float>();
        AudioSource oneShot, uiShot;
        public float Master = 1f;

        public static SoundBank Create(GameObject host)
        {
            var b = host.AddComponent<SoundBank>();
            I = b;
            b.Build();
            return b;
        }

        void Build()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            uiShot = gameObject.AddComponent<AudioSource>();
            uiShot.playOnAwake = false;
            uiShot.ignoreListenerPause = true;

            var r = new System.Random(1234);
            clips[Sfx.Click] = Make("click", 0.05f, (t, i) => Noise(r) * Env(t, 0.001f, 0.025f) * 0.5f + Sin(1800, t) * Env(t, 0.001f, 0.015f) * 0.25f);
            clips[Sfx.Hover] = Make("hover", 0.03f, (t, i) => Sin(2400, t) * Env(t, 0.001f, 0.012f) * 0.08f);
            clips[Sfx.BeepShort] = Make("beep_s", 0.3f, (t, i) => Tone(t, 0.28f, 1046) * 0.32f);
            clips[Sfx.BeepLong] = Make("beep_l", 0.88f, (t, i) => Tone(t, 0.85f, 1046) * 0.32f);
            clips[Sfx.Shutter] = Make("shutter", 0.18f, (t, i) => (Noise(r) * 0.6f + Sin(220, t) * 0.4f) * Env(t, 0.002f, 0.06f) * 0.7f
                + Noise(r) * Env(t - 0.09f, 0.002f, 0.04f) * 0.4f);
            clips[Sfx.Stinger] = MakeFiltered("stinger", 3.2f, r);
            clips[Sfx.Whisper] = MakeWhisper("whisper", 1.8f, r);
            clips[Sfx.Foghorn] = Make("foghorn", 3.2f, (t, i) =>
            {
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((3.1f - t) / 0.9f);
                float f = 92 + Mathf.Sin(t * 5) * 0.6f;
                float s = Sin(f, t) * 0.5f + Sin(f * 2, t) * 0.3f + Sin(f * 3, t) * 0.18f + Sin(f * 4.02f, t) * 0.1f;
                return Mathf.Clamp(s * 1.6f, -1, 1) * 0.42f * env;
            });
            clips[Sfx.Chime] = Make("chime", 4f, (t, i) =>
            {
                float e = Mathf.Exp(-t * 1.1f) * Mathf.Clamp01(t / 0.004f);
                return (Sin(523, t) * 0.5f + Sin(523 * 2.76f, t) * 0.22f * Mathf.Exp(-t * 2) + Sin(523 * 5.4f, t) * 0.1f * Mathf.Exp(-t * 4)
                        + Sin(392, t) * 0.3f) * e * 0.3f;
            });
            clips[Sfx.Arrive] = Make("arrive", 3.5f, (t, i) =>
            {
                float e = Mathf.Clamp01(t / 0.6f) * Mathf.Exp(-Mathf.Max(0, t - 0.6f) * 1.2f);
                return (Sin(220, t) + Sin(277.2f, t) * 0.8f + Sin(329.6f, t) * 0.7f + Sin(440, t) * 0.3f) * e * 0.12f;
            });
            clips[Sfx.Lost] = Make("lost", 3.5f, (t, i) =>
            {
                float e = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-t * 1.1f);
                return (Sin(55, t) * 0.6f + Sin(58.3f, t) * 0.5f + Sin(82.4f, t) * 0.25f + Noise(r) * 0.15f * Mathf.Exp(-t * 4)) * e * 0.5f;
            });
            clips[Sfx.Thud] = Make("thud", 0.6f, (t, i) => Sin(60 - t * 40, t) * Env(t, 0.003f, 0.25f) * 0.7f + Noise(r) * Env(t, 0.001f, 0.05f) * 0.2f);
            clips[Sfx.Paper] = MakePaper("paper", 0.35f, r);
            clips[Sfx.Squelch] = Make("squelch", 0.35f, (t, i) => Noise(r) * Env(t, 0.003f, 0.25f) * 0.35f + Sin(1400, t) * Env(t, 0.002f, 0.05f) * 0.15f);
            clips[Sfx.StaticBurst] = MakeBurst("burst", 1.1f, r);
            clips[Sfx.Confirm] = Make("confirm", 0.35f, (t, i) => (Tone(t, 0.12f, 660) + Tone(t - 0.11f, 0.2f, 880)) * 0.22f);

            AddLoop(Loop.Sea, MakeSea(12f, r), 0.55f);
            AddLoop(Loop.Wind, MakeWind(9f, r), 0.18f);
            AddLoop(Loop.Static, MakeStaticLoop(4f, r), 0f);
            AddLoop(Loop.Drone, MakeDrone(8f), 0f);
            AddLoop(Loop.Hum, MakeHum(2f), 0f);
            AddLoop(Loop.Teletype, MakeTeletype(1.6f, r), 0f);

            UI.Clicked += () => Ui(Sfx.Click);
            UI.Hovered += () => Ui(Sfx.Hover, 0.7f);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void AddLoop(Loop l, AudioClip clip, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = vol;
            s.playOnAwake = false;
            s.Play();
            loops[l] = s;
            targets[l] = vol;
        }

        public void Play(Sfx s, float vol = 1f, float pitch = 1f)
        {
            if (!clips.TryGetValue(s, out var c)) return;
            oneShot.pitch = pitch;
            oneShot.PlayOneShot(c, vol * Master);
        }

        /// <summary>Звук интерфейса: слышен и в паузе.</summary>
        public void Ui(Sfx s, float vol = 1f)
        {
            if (clips.TryGetValue(s, out var c)) uiShot.PlayOneShot(c, vol * Master);
        }

        public void SetLoop(Loop l, float volume) => targets[l] = volume;

        public static void Paused(bool on) => AudioListener.pause = on;

        void Update()
        {
            foreach (var kv in loops)
            {
                float target = targets[kv.Key] * Master;
                kv.Value.volume = Mathf.MoveTowards(kv.Value.volume, target, Time.unscaledDeltaTime * 0.8f);
            }
        }

        // ---------- синтез ----------

        static float Sin(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);
        static float Noise(System.Random r) => (float)r.NextDouble() * 2 - 1;
        static float Env(float t, float a, float d) => t < 0 ? 0 : t < a ? t / a : Mathf.Exp(-(t - a) / d);
        static float Tone(float t, float len, float f)
        {
            if (t < 0 || t > len) return 0;
            float e = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((len - t) / 0.03f);
            return (Sin(f, t) * 0.8f + Sin(f * 2, t) * 0.1f) * e;
        }

        static AudioClip Make(string name, float seconds, Func<float, int, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, i), -1, 1);
            return Clip(name, data);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>Фильтр состояния (low/band) для шумовых звуков.</summary>
        struct Svf
        {
            float low, band;
            public float F, Q;
            public Svf(float cutoff, float q)
            {
                low = band = 0;
                F = 2 * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, Rate * 0.2f) / Rate);
                Q = q;
            }
            public void Set(float cutoff) => F = 2 * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, Rate * 0.2f) / Rate);
            public float Low(float x) { Step(x); return low; }
            public float Band(float x) { Step(x); return band; }
            void Step(float x)
            {
                low += F * band;
                float high = x - low - Q * band;
                band += F * high;
            }
        }

        /// <summary>Склейка концов петли кроссфейдом, чтобы не щёлкало.</summary>
        static float[] Seamless(float[] d, int fade)
        {
            int n = d.Length - fade;
            var o = new float[n];
            Array.Copy(d, o, n);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                o[i] = d[i] * k + d[n + i] * (1 - k);
            }
            return o;
        }

        static AudioClip MakeSea(float sec, System.Random r)
        {
            int n = (int)(sec * Rate) + Rate;
            var d = new float[n];
            var lp = new Svf(380, 0.9f);
            var hiss = new Svf(2500, 1.2f);
            float brown = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown + Noise(r) * 0.06f, -1, 1) * 0.996f;
                float swell = 0.45f + 0.35f * Mathf.Sin(t * 0.55f) + 0.2f * Mathf.Sin(t * 1.37f + 1);
                float wash = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 0.55f - 0.6f)), 6);
                lp.Set(260 + swell * 320);
                d[i] = lp.Low(brown) * swell * 1.4f + hiss.Band(Noise(r)) * wash * 0.18f;
            }
            return Clip("sea", Seamless(d, Rate));
        }

        static AudioClip MakeWind(float sec, System.Random r)
        {
            int n = (int)(sec * Rate) + Rate;
            var d = new float[n];
            var bp = new Svf(500, 0.25f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                bp.Set(420 + 260 * Mathf.Sin(t * 0.7f) + 90 * Mathf.Sin(t * 2.3f));
                d[i] = bp.Band(Noise(r)) * (0.25f + 0.15f * Mathf.Sin(t * 0.9f + 2)) * 0.6f;
            }
            return Clip("wind", Seamless(d, Rate));
        }

        static AudioClip MakeStaticLoop(float sec, System.Random r)
        {
            int n = (int)(sec * Rate) + Rate / 2;
            var d = new float[n];
            var bp = new Svf(1800, 0.6f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float crackle = r.NextDouble() < 0.0015 ? Noise(r) * 2.5f : 0;
                float fade = 0.55f + 0.45f * Mathf.Sin(t * 2.1f) * Mathf.Sin(t * 0.77f);
                d[i] = (bp.Band(Noise(r)) * 0.5f * fade + crackle * 0.3f) * 0.5f;
            }
            return Clip("static", Seamless(d, Rate / 2));
        }

        static AudioClip MakeDrone(float sec)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                // Целые числа периодов на длину петли — склейка без шва.
                d[i] = (Sin(55, t) * 0.4f + Sin(55.5f, t) * 0.35f + Sin(82.5f, t) * 0.15f * (0.5f + 0.5f * Sin(0.25f, t))
                        + Sin(116.5f, t) * 0.06f) * 0.55f;
            }
            return Clip("drone", d);
        }

        static AudioClip MakeHum(float sec)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Sin(100, t) * 0.4f + Sin(200, t) * 0.25f + Sin(300, t) * 0.1f + Sin(50, t) * 0.3f) * 0.35f;
            }
            return Clip("hum", d);
        }

        static AudioClip MakeTeletype(float sec, System.Random r)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            float next = 0;
            var hp = new Svf(3000, 0.7f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (t >= next) next = t + 0.05f + (float)r.NextDouble() * 0.07f;
                float since = next - t;
                float tick = Mathf.Exp(-(0.12f - since) * 0f);
                float local = t - (next - 0.05f);
                d[i] = hp.Band(Noise(r)) * Env(local, 0.0005f, 0.006f) * 0.9f * tick;
            }
            return Clip("teletype", d);
        }

        static AudioClip MakeFiltered(string name, float sec, System.Random r)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            var bp = new Svf(300, 0.3f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 1.6f) * Mathf.Clamp01((sec - t) / 1.2f);
                bp.Set(200 + t * 500);
                float cluster = Sin(233, t) + Sin(247, t) * 0.9f + Sin(311, t) * 0.6f + Sin(466 + t * 8, t) * 0.4f;
                d[i] = (cluster * 0.22f + bp.Band(Noise(r)) * 0.8f) * env * 0.45f;
            }
            return Clip(name, d);
        }

        static AudioClip MakeWhisper(string name, float sec, System.Random r)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            var f1 = new Svf(900, 0.15f);
            var f2 = new Svf(2400, 0.15f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float syll = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 7.3f + Mathf.Sin(t * 2.1f) * 2)), 3);
                f1.Set(700 + 500 * Mathf.Sin(t * 5.1f));
                f2.Set(2100 + 700 * Mathf.Sin(t * 3.3f + 1));
                float x = Noise(r);
                float env = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((sec - t) / 0.4f);
                d[i] = (f1.Band(x) * 0.6f + f2.Band(x) * 0.4f) * syll * env * 0.9f;
            }
            return Clip(name, d);
        }

        static AudioClip MakePaper(string name, float sec, System.Random r)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            var bp = new Svf(3500, 0.5f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float grain = r.NextDouble() < 0.08 ? 1f : 0.3f;
                d[i] = bp.Band(Noise(r)) * grain * Mathf.Sin(Mathf.PI * t / sec) * 0.35f;
            }
            return Clip(name, d);
        }

        static AudioClip MakeBurst(string name, float sec, System.Random r)
        {
            int n = (int)(sec * Rate);
            var d = new float[n];
            var bp = new Svf(1500, 0.4f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float gate = Mathf.Sin(t * 60) > -0.2f ? 1 : 0.2f;
                bp.Set(900 + 1600 * (float)r.NextDouble());
                d[i] = (bp.Band(Noise(r)) * 0.8f + Noise(r) * 0.2f) * gate * Env(t, 0.01f, 0.45f) * 0.6f;
            }
            return Clip(name, d);
        }
    }
}
