using System;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>Sound ids, so the host can tell every player which placeholder sound to play.</summary>
    public enum Sfx : byte { Squeak, Rattle, Jingle, Click, Rustle, Pickup, Thud }

    /// <summary>
    /// Placeholder sounds generated in code (squeaks, bells, lock clicks) so the graybox has
    /// audio feedback before we buy an SFX library. Swap for real clips later.
    /// </summary>
    public static class ProceduralSfx
    {
        public static AudioClip Get(Sfx id) => id switch
        {
            Sfx.Squeak => Squeak,
            Sfx.Rattle => Rattle,
            Sfx.Jingle => Jingle,
            Sfx.Click => Click,
            Sfx.Rustle => Rustle,
            Sfx.Thud => Thud,
            _ => Pickup,
        };

        public static void Play(Sfx id, Vector3 position, float volume = 1f, float pitch = 1f) =>
            Play(Get(id), position, volume, pitch);

        const int Rate = 44100;
        static AudioClip squeak, rattle, jingle, click, rustle, pickup, thud;
        static readonly float[] JingleStrikes = { 0f, 0.11f, 0.25f, 0.38f, 0.56f, 0.7f };

        public static AudioClip Squeak => Get(ref squeak, "Squeak", 0.22f, () => t =>
        {
            const float d = 0.22f, f0 = 1100f, f1 = 1900f;
            float phase = f0 * t + (f1 - f0) * t * t / (2f * d);
            return 0.35f * Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Sin(Mathf.PI * t / d);
        });

        public static AudioClip Rattle => Get(ref rattle, "Rattle", 0.35f, () => Noise(0.35f, 7, t =>
            Mathf.Exp(-((t * 14f) % 1f) * 6f) * Mathf.Exp(-t * 4f) * 0.4f));

        public static AudioClip Jingle => Get(ref jingle, "Jingle", 1.4f, () => t =>
        {
            float v = 0f;
            foreach (float s in JingleStrikes)
            {
                if (t < s) continue;
                float u = t - s;
                v += Mathf.Exp(-u * 7f) * (Mathf.Sin(2f * Mathf.PI * 2093f * u)
                                           + 0.6f * Mathf.Sin(2f * Mathf.PI * 3136f * u)
                                           + 0.3f * Mathf.Sin(2f * Mathf.PI * 4699f * u));
            }
            return v * 0.12f;
        });

        public static AudioClip Click => Get(ref click, "Click", 0.12f, () => Noise(0.12f, 3, t =>
            (Mathf.Exp(-t * 90f) + 0.6f * (t > 0.06f ? Mathf.Exp(-(t - 0.06f) * 120f) : 0f)) * 0.6f));

        public static AudioClip Rustle => Get(ref rustle, "Rustle", 0.45f, () => Noise(0.45f, 11, t =>
            Mathf.Sin(Mathf.PI * t / 0.45f) * 0.12f * (0.6f + 0.4f * Mathf.Sin(t * 70f))));

        public static AudioClip Pickup => Get(ref pickup, "Pickup", 0.25f, () => t =>
            0.25f * Mathf.Sin(2f * Mathf.PI * (t < 0.1f ? 880f : 1320f) * t) * Mathf.Exp(-t * 12f));

        /// <summary>A huge, slow footstep a long way off: a low boom with a wooden creak on top.</summary>
        public static AudioClip Thud => Get(ref thud, "Thud", 1.6f, () =>
        {
            Func<float, float> creak = Noise(1.6f, 23, t => t > 0.05f && t < 0.6f ? 0.05f * Mathf.Exp(-(t - 0.05f) * 5f) : 0f);
            return t =>
            {
                float drop = 34f + 26f * Mathf.Exp(-t * 9f);
                float boom = Mathf.Sin(2f * Mathf.PI * drop * t) * Mathf.Exp(-t * 3.2f);
                float attack = Mathf.Clamp01(t / 0.012f);
                return 0.9f * boom * attack + creak(t);
            };
        });

        /// <summary>Play a one-shot sound at a position. spatialBlend 0 = heard the same everywhere.</summary>
        public static void Play(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f,
                                float spatialBlend = 1f, float maxDistance = 18f)
        {
            if (clip == null) return;
            var go = new GameObject("SFX " + clip.name);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.spatialBlend = spatialBlend;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f;
            src.maxDistance = maxDistance;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        // Unity-null check (not ??) so clips are rebuilt if Unity unloaded them.
        static AudioClip Get(ref AudioClip cache, string name, float seconds, Func<Func<float, float>> makeSampler)
        {
            if (cache != null) return cache;
            Func<float, float> sample = makeSampler();
            int n = Mathf.CeilToInt(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            cache = AudioClip.Create(name, n, 1, Rate, false);
            cache.SetData(data, 0);
            return cache;
        }

        static Func<float, float> Noise(float seconds, int seed, Func<float, float> envelope)
        {
            var rng = new System.Random(seed);
            var white = new float[Mathf.CeilToInt(Rate * seconds) + 1];
            for (int i = 0; i < white.Length; i++) white[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            return t => white[Mathf.Min(white.Length - 1, (int)(t * Rate))] * envelope(t);
        }
    }
}
