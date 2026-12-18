using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// The host's loudspeaker. Level logic runs on the host; when it wants every player to see a
    /// toast or banner, hear a sound or see the NOISE flash, it calls these and they're sent to all.
    /// If the level isn't online (no session yet) they just happen locally.
    /// One per level, on the "Level Network" object.
    /// </summary>
    public class LevelNet : NetworkBehaviour
    {
        static LevelNet instance;

        static bool Online => instance != null && instance.IsSpawned;

        public override void OnNetworkSpawn() => instance = this;

        public override void OnNetworkDespawn()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Host only: a toast for everyone.</summary>
        public static void ToastAll(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!Online) { LevelHud.Toast(text, seconds); return; }
            if (instance.IsServer) instance.ToastRpc(text, seconds);
        }

        /// <summary>Host only: a big centre banner for everyone.</summary>
        public static void BannerAll(string text, float seconds = 3f)
        {
            if (!Online) { LevelHud.Banner(text, seconds); return; }
            if (instance.IsServer) instance.BannerRpc(text, seconds);
        }

        /// <summary>Host only: a placeholder sound at a point, for everyone.</summary>
        public static void SfxAll(Sfx id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (!Online) { ProceduralSfx.Play(id, position, volume, pitch); return; }
            if (instance.IsServer) instance.SfxRpc(id, position, volume, pitch);
        }

        /// <summary>Host only: flash NOISE on everyone's HUD.</summary>
        public static void NoiseFeedbackAll(Vector3 position)
        {
            if (!Online) { NoiseSystem.RaiseFeedback(position); return; }
            if (instance.IsServer) instance.NoiseRpc(position);
        }

        [Rpc(SendTo.Everyone)]
        void ToastRpc(string text, float seconds) => LevelHud.Toast(text, seconds);

        [Rpc(SendTo.Everyone)]
        void BannerRpc(string text, float seconds) => LevelHud.Banner(text, seconds);

        [Rpc(SendTo.Everyone)]
        void SfxRpc(Sfx id, Vector3 position, float volume, float pitch) => ProceduralSfx.Play(id, position, volume, pitch);

        [Rpc(SendTo.Everyone)]
        void NoiseRpc(Vector3 position) => NoiseSystem.RaiseFeedback(position);
    }
}
