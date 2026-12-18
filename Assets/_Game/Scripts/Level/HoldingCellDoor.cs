using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// The door of the holding cell, where caught elves wake up (see JailSystem).
    /// From outside: hold Interact to lift the latch, a few seconds, longer each time the jail's
    /// security goes up. From inside, a jailed elf can work the lock alone, one pin at a time
    /// (about 3 minutes in total), so nobody is ever stuck forever. Pins already set stay set.
    /// It slams shut by itself whenever someone new is thrown in.
    /// </summary>
    public class HoldingCellDoor : LockedDoor
    {
        [SerializeField, Tooltip("Seconds to lift the latch from outside at security level 0.")]
        float latchSeconds = 1.5f;
        [SerializeField, Tooltip("Extra seconds per security level (each rescue adds one).")]
        float latchSecondsPerLevel = 1.25f;
        [SerializeField] float maxLatchSeconds = 6f;
        [SerializeField, Tooltip("Pins to set when picking it alone from inside.")]
        int soloPins = 12;
        [SerializeField, Tooltip("Seconds of holding Interact per pin (12 x 15 s = 3 minutes).")]
        float secondsPerPin = 15f;

        readonly NetworkVariable<int> pinsSet = new();

        public int PinsSet => pinsSet.Value;
        public int SoloPins => soloPins;

        /// <summary>Used by the level builder.</summary>
        public void ConfigureCell(float latchSeconds, float latchSecondsPerLevel, int soloPins, float secondsPerPin)
        {
            this.latchSeconds = latchSeconds;
            this.latchSecondsPerLevel = latchSecondsPerLevel;
            this.soloPins = Mathf.Max(1, soloPins);
            this.secondsPerPin = secondsPerPin;
        }

        static bool Inside(ElfInteractor who) => who != null && who.Net != null && who.Net.IsJailed;

        float LatchSeconds
        {
            get
            {
                int level = JailSystem.Instance != null ? JailSystem.Instance.Security : 0;
                return Mathf.Min(maxLatchSeconds, latchSeconds + latchSecondsPerLevel * level);
            }
        }

        // Read by your own ElfInteractor to size the hold bar.
        public override float HoldDuration =>
            ElfNetwork.Local != null && ElfNetwork.Local.IsJailed ? secondsPerPin : LatchSeconds;

        public override bool CanInteract(ElfInteractor who) => true;

        public override string Prompt(ElfInteractor who)
        {
            if (Inside(who)) return $"Work the lock alone  (pin {pinsSet.Value + 1} of {soloPins})";
            int n = JailSystem.Instance != null ? JailSystem.Instance.JailedCount : 0;
            return n switch
            {
                0 => "Lift the latch",
                1 => "Lift the latch  (free 1 elf)",
                _ => $"Lift the latch  (free {n} elves)",
            };
        }

        public override string BlockedMessage(ElfInteractor who) => null;

        public override void Interact(ElfInteractor who)
        {
            if (IsOpen || JailSystem.Instance == null) return;
            if (!Inside(who))
            {
                JailSystem.Instance.FreeAll(who.Net);
                return;
            }

            pinsSet.Value++;
            LevelNet.SfxAll(Sfx.Click, transform.position, 0.5f, 1.2f + 0.05f * pinsSet.Value);
            if (pinsSet.Value >= soloPins)
            {
                JailSystem.Instance.FreeAll(null);
                return;
            }
            who.Net.ToastOwner($"A pin clicks into place. {soloPins - pinsSet.Value} to go.", 2.5f);
        }

        /// <summary>Host only: the lock is reset (new prisoner, or a rescue opened it).</summary>
        public void ResetPins()
        {
            if (IsServer) pinsSet.Value = 0;
        }
    }
}
