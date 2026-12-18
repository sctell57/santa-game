using System.Collections;
using System.Collections.Generic;
using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Something whose state a save point remembers and a team wipe puts back: a key that was taken,
    /// a spot that was searched, a door that was opened. Host side only.
    /// </summary>
    public interface ISaveState
    {
        /// <summary>False to opt out (the holding cell door isn't progress).</summary>
        bool TryCaptureSave(out int state);

        void RestoreSave(int state);
    }

    /// <summary>
    /// Save points and team wipes, from the design doc's "Death, rescue and save points":
    /// - Saving (Wick's candles, autosave zones after a main mission) remembers the team's pockets,
    ///   the state of every ISaveState in the level, and where everyone wakes up.
    /// - If every elf is in the cells at the same time, that's a team wipe: the screen goes dark and
    ///   everything goes back to the last save. Items picked up since then are lost; notes, lit
    ///   candles and story beats are kept (they don't implement ISaveState).
    /// - Saving also resets the jail's extra security.
    /// The level start is saved automatically. Runs on the host. One per level, on the Level Network object.
    /// </summary>
    public class SaveSystem : NetworkBehaviour
    {
        [SerializeField, Tooltip("Seconds of black between the wipe and waking up.")]
        float wipeSeconds = 3f;

        public static SaveSystem Instance { get; private set; }

        readonly Dictionary<NetworkBehaviour, int> savedStates = new();
        List<TeamItem> savedItems = new();
        Pose[] savedSpawns = System.Array.Empty<Pose>();
        string savedLabel = "the cell";
        bool wiping;
        float nextWipeCheck;

        public string LastSaveLabel => savedLabel;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;
            // The level start counts as the first save (everyone in the cell, nothing found yet).
            savedSpawns = PlayerSpawnPoints.All();
            StartCoroutine(SaveStartNextFrame());
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator SaveStartNextFrame()
        {
            yield return null; // let every other level object spawn first
            Capture();
        }

        /// <summary>Host only: save now. Spawns are where everyone wakes up after a wipe (4 for Elf 1-4).</summary>
        public void Save(string label, Pose[] spawns, bool announce = true)
        {
            if (!IsServer || wiping) return;
            savedLabel = string.IsNullOrEmpty(label) ? "the last save point" : label;
            if (spawns != null && spawns.Length > 0) savedSpawns = spawns;
            Capture();
            if (JailSystem.Instance != null) JailSystem.Instance.ResetSecurity();
            if (announce) LevelNet.ToastAll($"<b>Progress saved</b>  ({savedLabel})", 3f);
        }

        void Capture()
        {
            savedItems = TeamInventory.Snapshot();
            savedStates.Clear();
            foreach (NetworkBehaviour nb in FindObjectsByType<NetworkBehaviour>(FindObjectsSortMode.None))
                if (nb is ISaveState s && nb.IsSpawned && s.TryCaptureSave(out int state))
                    savedStates[nb] = state;
        }

        void Update()
        {
            if (!IsServer || wiping || Time.time < nextWipeCheck) return;
            nextWipeCheck = Time.time + 0.5f;

            // Team wipe: everyone in the game is in the cells at once. Checked on a timer rather than
            // only on a catch, so a free elf quitting (leaving only jailed ones) also counts.
            int total = 0, jailed = 0;
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
            {
                if (!e.IsSpawned) continue;
                total++;
                if (e.IsJailed) jailed++;
            }
            if (total > 0 && jailed == total) StartCoroutine(TeamWipe());
        }

        IEnumerator TeamWipe()
        {
            wiping = true;
            LevelNet.BannerAll("Everyone's been caught.\n<size=30>The bulb flickers out...</size>", wipeSeconds);
            LevelNet.SfxAll(Sfx.Jingle, Vector3.zero, 0.6f, 0.45f);
            yield return new WaitForSeconds(wipeSeconds);

            // Put the world back the way it was at the save.
            TeamInventory.Restore(savedItems);
            foreach (KeyValuePair<NetworkBehaviour, int> kv in savedStates)
                if (kv.Key != null && kv.Key.IsSpawned && kv.Key is ISaveState s)
                    s.RestoreSave(kv.Value);
            foreach (GuardElf g in FindObjectsByType<GuardElf>(FindObjectsSortMode.None)) g.ResetAfterWipe();
            if (JailSystem.Instance != null) JailSystem.Instance.ReleaseAllForWipe();

            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
            {
                if (!e.IsSpawned) continue;
                e.SetJailed(false);
                Pose p = savedSpawns.Length > 0 ? savedSpawns[Mathf.Max(0, e.Slot) % savedSpawns.Length]
                                                : new Pose(e.transform.position, e.transform.rotation);
                e.SendToSpot(p.position, p.rotation, teleport: true,
                             banner: $"You wake up by {savedLabel}.\n<size=28>Whatever you found since then is gone.</size>",
                             fadeSeconds: 2.5f);
            }
            wiping = false;
        }

        /// <summary>Four poses from a parent's children (spawn markers made by the level builder).</summary>
        public static Pose[] PosesFrom(Transform parent)
        {
            if (parent == null) return System.Array.Empty<Pose>();
            var poses = new Pose[parent.childCount];
            for (int i = 0; i < poses.Length; i++)
            {
                Transform c = parent.GetChild(i);
                poses[i] = new Pose(c.position, c.rotation);
            }
            return poses;
        }
    }
}
