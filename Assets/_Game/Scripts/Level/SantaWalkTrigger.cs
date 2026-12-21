using System.Collections;
using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A scripted Santa moment: the first time any elf walks in, every player at once sees a light go
    /// dark, then feels Santa's footsteps cross from one point to another (behind a wall, unseen), and
    /// the light comes back later. Nothing can catch you; it's only a tease. Plays once per session.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SantaWalkTrigger : NetworkBehaviour
    {
        [SerializeField] Transform from, to;
        [SerializeField] int steps = 4;
        [SerializeField] float interval = 0.75f;
        [SerializeField, Tooltip("Seconds between the light going out and the first step.")]
        float delay = 1.6f;
        [SerializeField, Tooltip("Optional light that goes dark while he walks (e.g. the light under his door).")]
        Light darkenLight;
        [SerializeField] Renderer darkenGlow;
        [SerializeField, Tooltip("Seconds after the last step before the light comes back.")]
        float lightBackAfter = 20f;
        [SerializeField] Material dustMaterial;

        bool reported, done;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Transform from, Transform to, int steps, float interval, Light darkenLight, Renderer darkenGlow, Material dustMaterial)
        {
            this.from = from;
            this.to = to;
            this.steps = steps;
            this.interval = interval;
            this.darkenLight = darkenLight;
            this.darkenGlow = darkenGlow;
            this.dustMaterial = dustMaterial;
        }

        void OnTriggerEnter(Collider other)
        {
            if (reported || !IsSpawned || !ElfNetwork.IsLocalElf(other.attachedRigidbody, out ElfNetwork elf)) return;
            if (elf.IsJailed) return;
            reported = true;
            EnteredRpc();
        }

        [Rpc(SendTo.Server)]
        void EnteredRpc()
        {
            if (done) return;
            done = true;
            WalkRpc();
        }

        [Rpc(SendTo.Everyone)]
        void WalkRpc()
        {
            reported = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            SetLight(false);
            yield return new WaitForSeconds(delay);
            if (from != null && to != null)
            {
                if (dustMaterial != null) SantaFootsteps.DustMaterial = dustMaterial;
                float seconds = SantaFootsteps.Play(from.position, to.position, steps, interval);
                yield return new WaitForSeconds(seconds + lightBackAfter);
            }
            SetLight(true);
        }

        void SetLight(bool on)
        {
            if (darkenLight != null) darkenLight.enabled = on;
            if (darkenGlow != null) darkenGlow.enabled = on;
        }
    }
}
