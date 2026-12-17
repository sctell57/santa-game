using System;
using UnityEngine;

namespace EvilSanta.Level
{
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        /// <summary>How far away it can be heard (m).</summary>
        public readonly float Radius;
        public readonly UnityEngine.Object Source;

        public NoiseEvent(Vector3 position, float radius, UnityEngine.Object source)
        {
            Position = position;
            Radius = radius;
            Source = source;
        }
    }

    /// <summary>
    /// Anything loud calls Emit; anything with ears (guards, later Evil Santa) listens to Heard.
    /// Local only for now; in Week 2 the host emits and clients just play the sound.
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> Heard;

        public static void Emit(Vector3 position, float radius, UnityEngine.Object source)
        {
            Heard?.Invoke(new NoiseEvent(position, radius, source));
        }

        // Clears listeners between Play sessions when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Heard = null;
    }
}
