using System;
using System.Collections.Generic;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>What you hear through a wing door: a preview of the wing behind it.</summary>
    public enum WingSound : byte { Snipping, Machinery, Humming, Breathing, Paper, Buzz }

    /// <summary>
    /// A quiet looping sound behind a door, made in code like ProceduralSfx (swap for real clips later).
    /// Only audible within a few metres, so each door has its own voice as you walk the hallway. Local.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class WingAmbience : MonoBehaviour
    {
        [SerializeField] WingSound sound;
        [SerializeField, Range(0f, 1f)] float volume = 0.5f;
        [SerializeField] float hearingDistance = 7f;

        /// <summary>Used by the level builder.</summary>
        public void Configure(WingSound sound, float volume, float hearingDistance = 7f)
        {
            this.sound = sound;
            this.volume = volume;
            this.hearingDistance = hearingDistance;
        }

        void Start()
        {
            var src = GetComponent<AudioSource>();
            src.clip = Clip(sound);
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 0.8f;
            src.maxDistance = hearingDistance;
            src.dopplerLevel = 0f;
            src.time = UnityEngine.Random.Range(0f, src.clip.length * 0.9f);
            src.Play();
        }

        // ---------------------------------------------------------------- clips

        const int Rate = 22050;
        static readonly Dictionary<WingSound, AudioClip> Cache = new();

        static AudioClip Clip(WingSound s)
        {
            if (Cache.TryGetValue(s, out AudioClip c) && c != null) return c;
            float[] data = s switch
            {
                WingSound.Snipping => Snipping(),
                WingSound.Machinery => Machinery(),
                WingSound.Humming => Humming(),
                WingSound.Breathing => Breathing(),
                WingSound.Paper => Paper(),
                _ => Buzz(),
            };
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            c = AudioClip.Create("Wing " + s, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            Cache[s] = c;
            return c;
        }

        static float[] Make(float seconds, Func<float, float> f)
        {
            var d = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate);
            return d;
        }

        static float[] WhiteNoise(float seconds, int seed)
        {
            var rng = new System.Random(seed);
            var d = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            return d;
        }

        /// <summary>One-pole low-pass: higher k = brighter.</summary>
        static float[] LowPass(float[] x, float k)
        {
            var y = new float[x.Length];
            float v = 0f;
            for (int i = 0; i < x.Length; i++) { v += k * (x[i] - v); y[i] = v; }
            return y;
        }

        static float Burst(float t, float start, float decay) => t < start ? 0f : Mathf.Exp(-(t - start) * decay);

        static float Window(float t, float start, float end) =>
            t < start || t > end ? 0f : Mathf.Sin(Mathf.PI * (t - start) / (end - start));

        // Wrapping Room: two scissor snips, then a long ribbon pull.
        static float[] Snipping()
        {
            const float len = 3.2f;
            float[] n = WhiteNoise(len, 5), soft = LowPass(n, 0.15f);
            return Make(len, t =>
            {
                int i = Mathf.Min(n.Length - 1, (int)(t * Rate));
                float snip = (Burst(t, 0.3f, 140f) + Burst(t, 0.62f, 140f)) * n[i] * 0.5f;
                float ribbon = Window(t, 1.4f, 2.4f) * soft[i] * 0.9f;
                return snip + ribbon;
            });
        }

        // Toy Assembly: thump, clank, thump. A machine that never stops.
        static float[] Machinery()
        {
            const float len = 1.5f;
            float[] n = LowPass(WhiteNoise(len, 9), 0.08f);
            return Make(len, t =>
            {
                int i = Mathf.Min(n.Length - 1, (int)(t * Rate));
                float thump = (Burst(t, 0f, 18f) + Burst(t, 0.75f, 18f)) * (Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.6f + n[i] * 2f);
                float u = t - 0.42f;
                float clank = u < 0f ? 0f : Mathf.Exp(-u * 22f) * (Mathf.Sin(2f * Mathf.PI * 820f * u) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1310f * u)) * 0.25f;
                return (thump + clank) * Window(t, -0.02f, len + 0.02f) * 0.8f;
            });
        }

        // Kitchen: someone humming a slow, sad tune.
        static float[] Humming()
        {
            float[] notes = { 392f, 349f, 330f, 294f, 330f, 349f, 330f, 262f, 0f, 0f };
            const float noteLen = 1.1f;
            float len = notes.Length * noteLen;
            return Make(len, t =>
            {
                int k = Mathf.Min(notes.Length - 1, (int)(t / noteLen));
                float f = notes[k];
                if (f <= 0f) return 0f;
                float u = t - k * noteLen;
                float vib = 1f + 0.006f * Mathf.Sin(2f * Mathf.PI * 5f * t);
                float ph = 2f * Mathf.PI * f * vib * t;
                float voice = Mathf.Sin(ph) + 0.35f * Mathf.Sin(2f * ph) + 0.15f * Mathf.Sin(3f * ph);
                return voice * Window(u, 0f, noteLen) * 0.18f;
            });
        }

        // Stables: something big breathing slowly on the other side of the door.
        static float[] Breathing()
        {
            const float len = 4.5f;
            float[] n = LowPass(WhiteNoise(len, 17), 0.05f);
            return Make(len, t =>
            {
                int i = Mathf.Min(n.Length - 1, (int)(t * Rate));
                float inhale = Window(t, 0.1f, 1.7f) * 2.2f;
                float exhale = Window(t, 1.9f, 3.6f) * 3f;
                float snort = Burst(t, 1.9f, 25f) * 2f;
                return n[i] * (inhale + exhale + snort);
            });
        }

        // Mail Room: paper shifting on its own.
        static float[] Paper()
        {
            const float len = 5f;
            float[] n = WhiteNoise(len, 31);
            float[] starts = { 0.4f, 0.55f, 1.9f, 3.1f, 3.25f, 3.4f, 4.2f };
            return Make(len, t =>
            {
                int i = Mathf.Min(n.Length - 1, (int)(t * Rate));
                float env = 0f;
                foreach (float s in starts) env += Window(t, s, s + 0.3f) * (0.6f + 0.4f * Mathf.Sin((t - s) * 90f));
                return n[i] * env * 0.12f;
            });
        }

        // Santa's Study: the faint electric buzz of that green light.
        static float[] Buzz() => Make(2f, t =>
            0.05f * (Mathf.Sin(2f * Mathf.PI * 60f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 180f * t)));
    }
}
