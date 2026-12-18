using System.Text;
using EvilSanta.Player;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// The jail-rescue death loop from the design doc. Getting caught never ends the run:
    /// 1. The caught elf's screen goes black and they wake up in the holding cell (the cell next to
    ///    the one you start in). The cell door slams shut. Everyone sees "Elf 2 is back in the cells".
    ///    Team pockets are shared, so nothing is lost; whatever they were carrying drops where they were.
    /// 2. Free teammates sneak back to the jail and lift the latch from outside (a few seconds), or the
    ///    prisoner works the lock alone from inside (about 3 minutes), so nobody is stuck forever.
    /// 3. Each rescue raises the jail's security: the latch takes longer and opening it is louder
    ///    (guards come to look). Saving at a Wick candle or an autosave resets it.
    /// 4. If everyone is in the cells at once, SaveSystem reloads the last save (team wipe).
    /// Runs on the host; the jailed flag lives on each ElfNetwork so every screen knows.
    /// One per level that has a jail, on the Level Network object.
    /// </summary>
    public class JailSystem : NetworkBehaviour
    {
        [SerializeField] HoldingCellDoor door;
        [SerializeField, Tooltip("Where jailed elves wake up, one per player slot.")]
        Transform[] cellSpots = System.Array.Empty<Transform>();
        [SerializeField, Tooltip("Respawn point for freed elves (just outside the holding cell).")]
        Transform freedSpot;
        [SerializeField, Tooltip("Noise radius when the latch is lifted, at security 0.")]
        float latchNoise = 2f;
        [SerializeField, Tooltip("Extra noise radius per security level.")]
        float latchNoisePerLevel = 1.5f;

        readonly NetworkVariable<int> security = new();

        public static JailSystem Instance { get; private set; }

        /// <summary>"In the cells: Elf 2, Elf 4" for the HUD, or empty. Updated a few times a second.</summary>
        public static string StatusLine { get; private set; } = "";

        public int Security => security.Value;
        public int JailedCount { get; private set; }

        float nextStatus;

        /// <summary>Used by the level builder.</summary>
        public void Configure(HoldingCellDoor door, Transform[] cellSpots, Transform freedSpot)
        {
            this.door = door;
            this.cellSpots = cellSpots;
            this.freedSpot = freedSpot;
        }

        public override void OnNetworkSpawn() => Instance = this;

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            StatusLine = "";
        }

        /// <summary>Host only: lock this elf up.</summary>
        public void SendToJail(ElfNetwork elf)
        {
            if (!IsServer || elf == null || elf.IsJailed) return;
            elf.SetJailed(true);
            if (door != null) door.CloseAndLock();

            Transform spot = cellSpots.Length > 0 ? cellSpots[Mathf.Max(0, elf.Slot) % cellSpots.Length] : null;
            Vector3 pos = spot != null ? spot.position : elf.transform.position;
            Quaternion rot = spot != null ? spot.rotation : elf.transform.rotation;
            elf.SendToSpot(pos, rot, teleport: true,
                banner: "CAUGHT\n<size=28>You wake up on cold stone, back in the cells.\n" +
                        "Your team can lift the latch from outside. Or hold Interact on the door to work the lock alone.</size>",
                fadeSeconds: 2.5f);

            LevelNet.SfxAll(Sfx.Jingle, pos, 0.7f, 0.5f);
            LevelNet.ToastAll($"{elf.DisplayName} is back in the cells.", 4f);
        }

        /// <summary>Host only: open the holding cell and free everyone in it. rescuer null = picked alone.</summary>
        public void FreeAll(ElfNetwork rescuer)
        {
            if (!IsServer) return;
            int freed = 0;
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
            {
                if (!e.IsSpawned || !e.IsJailed) continue;
                e.SetJailed(false);
                if (freedSpot != null) e.SendToSpot(freedSpot.position, freedSpot.rotation, teleport: false);
                freed++;
            }

            if (door != null)
            {
                door.ResetPins();
                door.Open();
                LevelNet.SfxAll(Sfx.Click, door.transform.position, 1f, 0.7f);
                // Iron on iron. The more often this happens, the more the guards listen for it.
                NoiseSystem.Emit(door.transform.position, latchNoise + latchNoisePerLevel * security.Value, this);
            }

            if (freed == 0) return;
            if (rescuer != null)
            {
                security.Value++;
                LevelNet.ToastAll($"{rescuer.DisplayName} lifted the latch. Get out, quietly." +
                                  (security.Value > 1 ? "  The jail's getting more careful..." : ""), 4f);
            }
            else LevelNet.ToastAll("The last pin clicks. The holding cell swings open.", 4f);
        }

        /// <summary>Host only (team wipe): nobody is jailed any more; leave the door shut and reset.</summary>
        public void ReleaseAllForWipe()
        {
            if (!IsServer) return;
            if (door != null) door.ResetPins();
            security.Value = 0;
        }

        /// <summary>Host only: a save point resets the extra security.</summary>
        public void ResetSecurity()
        {
            if (IsServer) security.Value = 0;
        }

        void Update()
        {
            // While you're in there, keep the way out on screen (the hint lasts one frame, so every frame).
            ElfNetwork me = ElfNetwork.Local;
            if (me != null && me.IsJailed && door != null && !LevelHud.IsDocumentOpen)
                LevelHud.SetHint($"Waiting for rescue. Or set the pins yourself: {door.PinsSet} of {door.SoloPins}.");

            if (Time.time < nextStatus) return;
            nextStatus = Time.time + 0.25f;

            int count = 0;
            var sb = new StringBuilder();
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.InstanceID))
            {
                if (!e.IsSpawned || !e.IsJailed) continue;
                sb.Append(count == 0 ? "In the cells:  " : ", ").Append(e.IsOwner ? $"{e.DisplayName} (you)" : e.DisplayName);
                count++;
            }
            JailedCount = count;
            StatusLine = count == 0 ? "" : sb.ToString();
        }
    }
}
