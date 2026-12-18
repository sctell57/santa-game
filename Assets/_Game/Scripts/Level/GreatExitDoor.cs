using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// The great exit door at the end of the Great Hall: the goal of Act 1, locked the whole time.
    /// It has a strange brass lock with no ordinary keyhole, only three shaped hollows (a flame, a buckle,
    /// a key shape) for Wick's key, which the team forges much later. Inspecting it the first time
    /// finishes the main mission "The Locked Door" and autosaves.
    /// With the Wick key in the team's pockets it would open (the Act 1 finale isn't built yet).
    /// </summary>
    public class GreatExitDoor : Interactable
    {
        [SerializeField, Tooltip("Where Elf 1-4 wake up after a team wipe once this autosaves.")]
        Transform wakeSpots;
        [SerializeField] Transform leftLeaf, rightLeaf;

        readonly NetworkVariable<bool> inspected = new();
        readonly NetworkVariable<bool> open = new();

        const string LockText =
            "No keyhole. A brass plate with three hollows pressed into it: a flame, a buckle and a key. " +
            "Someone scratched a tiny candle flame beside it.";

        /// <summary>Used by the level builder.</summary>
        public void Configure(Transform wakeSpots, Transform leftLeaf, Transform rightLeaf)
        {
            this.wakeSpots = wakeSpots;
            this.leftLeaf = leftLeaf;
            this.rightLeaf = rightLeaf;
        }

        void Reset() => holdDuration = 0f;

        public override void OnNetworkSpawn()
        {
            open.OnValueChanged += OnOpenChanged;
            if (open.Value) SwingOpen();
        }

        public override void OnNetworkDespawn() => open.OnValueChanged -= OnOpenChanged;

        public override bool IsAvailable => !open.Value;

        public override string Prompt(ElfInteractor who) =>
            TeamInventory.Has(ItemIds.WickKey) ? "Fit Wick's key into the great door" :
            inspected.Value ? "The great door (strange lock)" : "Look at the great door";

        public override void Interact(ElfInteractor who)
        {
            if (open.Value) return;
            if (TeamInventory.Has(ItemIds.WickKey))
            {
                // Placeholder for the Act 1 finale: Santa comes, the team survives, the door opens.
                open.Value = true;
                LevelNet.BannerAll("The great door opens.\n<size=28>(The Act 1 finale goes here.)</size>", 6f);
                return;
            }

            LevelNet.SfxAll(Sfx.Rattle, transform.position, 0.7f, 0.5f);
            if (!inspected.Value)
            {
                inspected.Value = true;
                LevelNet.BannerAll("THE GREAT DOOR\n<size=28>It needs a special key.</size>", 4f);
                LevelNet.ToastAll(LockText, 9f);
                LevelNet.ToastAll("<b>Main mission complete:</b> The Locked Door", 5f);
                if (SaveSystem.Instance != null) SaveSystem.Instance.Save("the great door", SaveSystem.PosesFrom(wakeSpots));
            }
            else LevelNet.ToastAll(LockText, 6f);
        }

        void OnOpenChanged(bool _, bool now) { if (now) SwingOpen(); }

        void SwingOpen()
        {
            if (leftLeaf != null) leftLeaf.localRotation = Quaternion.Euler(0f, -80f, 0f);
            if (rightLeaf != null) rightLeaf.localRotation = Quaternion.Euler(0f, 80f, 0f);
        }
    }
}
