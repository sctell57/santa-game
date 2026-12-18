using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A toy on the floor that squeaks, rattles or clatters when an elf bumps it or when it lands
    /// hard (thrown, knocked off a table). Every noise goes out through NoiseSystem, so guards
    /// come to look. Toys are also Grabbable, so players can throw one to make a distraction.
    ///
    /// Online: the player whose elf touched it (or who is simulating the toy, for hard landings)
    /// tells the host; the host plays the sound for everyone and alerts the guard.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NoisyToy : NetworkBehaviour
    {
        public enum Sound { Squeak, Rattle }

        [SerializeField] Sound sound = Sound.Squeak;
        [SerializeField, Tooltip("How far away guards hear it (m).")]
        float noiseRadius = 6f;
        [SerializeField, Tooltip("Impacts slower than this are silent, unless an elf touched it.")]
        float minImpactSpeed = 0.9f;
        [SerializeField] float cooldown = 0.6f;
        [SerializeField, Range(0.5f, 2f)] float pitch = 1f;

        float nextReportTime;
        float nextNoiseTime;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Sound sound, float pitch, float noiseRadius = 6f)
        {
            this.sound = sound;
            this.pitch = pitch;
            this.noiseRadius = noiseRadius;
        }

        // Toys settle onto the floor when the level starts; don't count that as noise.
        void Start() => nextReportTime = Time.time + 1f;

        void OnCollisionEnter(Collision collision)
        {
            if (!IsSpawned || Time.time < nextReportTime) return;
            Rigidbody other = collision.rigidbody;
            // Guards walk through on rails; they don't set off their own alarms.
            if (other != null && other.TryGetComponent(out GuardElf _)) return;

            if (other != null && other.TryGetComponent(out ElfNetwork elf))
            {
                if (!elf.IsOwner) return; // that elf's own player reports it
            }
            else
            {
                if (!IsOwner) return; // whoever simulates the toy reports hard landings
                if (collision.relativeVelocity.magnitude < minImpactSpeed) return;
            }

            nextReportTime = Time.time + cooldown;
            NoiseRpc();
        }

        [Rpc(SendTo.Server)]
        void NoiseRpc() => MakeNoise();

        /// <summary>Host only.</summary>
        public void MakeNoise()
        {
            if (Time.time < nextNoiseTime) return;
            nextNoiseTime = Time.time + cooldown * 0.8f;
            LevelNet.SfxAll(sound == Sound.Squeak ? Sfx.Squeak : Sfx.Rattle, transform.position, 0.9f, pitch);
            NoiseSystem.Emit(transform.position, noiseRadius, this);
        }
    }
}
