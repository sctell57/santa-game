using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Trigger volume that autosaves the first time any elf walks in, and can announce a finished
    /// main mission ("Jailbreak" when you first reach the Great Hall). Your own elf reports to the
    /// host, which saves once for the whole team.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class AutosaveZone : NetworkBehaviour
    {
        [SerializeField] string label = "autosave";
        [SerializeField, Tooltip("Shown as a banner to everyone, e.g. the finished mission. Optional.")]
        string banner = "";
        [SerializeField, Tooltip("Where Elf 1-4 wake up after a team wipe (children of this).")]
        Transform wakeSpots;

        bool reported, done;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string label, string banner, Transform wakeSpots)
        {
            this.label = label;
            this.banner = banner;
            this.wakeSpots = wakeSpots;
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
            if (done || SaveSystem.Instance == null) return;
            done = true;
            if (!string.IsNullOrEmpty(banner)) LevelNet.BannerAll(banner, 4f);
            SaveSystem.Instance.Save(label, SaveSystem.PosesFrom(wakeSpots));
        }
    }
}
