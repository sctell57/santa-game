using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A toy on the floor that squeaks, rattles or clatters when an elf bumps it or when it lands
    /// hard (thrown, knocked off a table). Every noise goes out through NoiseSystem, so guards
    /// come to look. Toys are also Grabbable, so players can throw one to make a distraction.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NoisyToy : MonoBehaviour
    {
        public enum Sound { Squeak, Rattle }

        [SerializeField] Sound sound = Sound.Squeak;
        [SerializeField, Tooltip("How far away guards hear it (m).")]
        float noiseRadius = 6f;
        [SerializeField, Tooltip("Impacts slower than this are silent, unless an elf touched it.")]
        float minImpactSpeed = 0.9f;
        [SerializeField] float cooldown = 0.6f;
        [SerializeField, Range(0.5f, 2f)] float pitch = 1f;

        float nextNoiseTime;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Sound sound, float pitch, float noiseRadius = 6f)
        {
            this.sound = sound;
            this.pitch = pitch;
            this.noiseRadius = noiseRadius;
        }

        // Toys settle onto the floor when the level starts; don't count that as noise.
        void Start() => nextNoiseTime = Time.time + 1f;

        void OnCollisionEnter(Collision collision)
        {
            if (Time.time < nextNoiseTime) return;
            Rigidbody other = collision.rigidbody;
            // Guards walk through on rails (kinematic); they don't set off their own alarms.
            if (other != null && other.isKinematic) return;
            bool touchedByElf = other != null && other.CompareTag("Player");
            if (!touchedByElf && collision.relativeVelocity.magnitude < minImpactSpeed) return;
            MakeNoise();
        }

        public void MakeNoise()
        {
            nextNoiseTime = Time.time + cooldown;
            AudioClip clip = sound == Sound.Squeak ? ProceduralSfx.Squeak : ProceduralSfx.Rattle;
            ProceduralSfx.Play(clip, transform.position, 0.9f, pitch);
            NoiseSystem.Emit(transform.position, noiseRadius, this);
        }
    }
}
