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
    /// Anything loud calls Emit on the host; anything with ears (guards, later Evil Santa) listens to
    /// Heard, which only fires on the host. Every player gets Feedback (the HUD's NOISE flash).
    /// </summary>
    public static class NoiseSystem
    {
        /// <summary>Host only: AI hears this.</summary>
        public static event Action<NoiseEvent> Heard;
        /// <summary>Every player: for HUD and screen effects.</summary>
        public static event Action<Vector3> Feedback;

        /// <summary>Call on the host.</summary>
        public static void Emit(Vector3 position, float radius, UnityEngine.Object source)
        {
            Heard?.Invoke(new NoiseEvent(position, radius, source));
            LevelNet.NoiseFeedbackAll(position);
        }

        public static void RaiseFeedback(Vector3 position) => Feedback?.Invoke(position);

        // Clears listeners between Play sessions when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Heard = null;
            Feedback = null;
        }
    }
}
