using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Hold Interact to search something once: an incapacitated elf's pockets, a cot, a bucket.
    /// It may hold one item (for example a lockpick part, which goes in the team's pockets) or
    /// nothing but a creepy line of text. Everyone sees what was found.
    /// </summary>
    public class Searchable : Interactable, ISaveState
    {
        [SerializeField] string displayName = "pockets";
        [SerializeField, Tooltip("Leave empty if there's nothing useful here.")]
        string itemId = "";
        [SerializeField] string itemName = "";
        [SerializeField, TextArea] string message = "Nothing useful.";

        readonly NetworkVariable<bool> searched = new();

        void Reset() => holdDuration = 1.2f;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string displayName, string itemId, string itemName, string message, float holdSeconds = 1.2f)
        {
            this.displayName = displayName;
            this.itemId = itemId ?? "";
            this.itemName = itemName ?? "";
            this.message = message;
            holdDuration = holdSeconds;
        }

        public override bool IsAvailable => !searched.Value;

        public bool TryCaptureSave(out int state) { state = searched.Value ? 1 : 0; return true; }

        public void RestoreSave(int state) => searched.Value = state == 1;

        public override string Prompt(ElfInteractor who) => $"Search {displayName}";

        public override void Interact(ElfInteractor who)
        {
            if (searched.Value) return;
            searched.Value = true;
            if (!string.IsNullOrEmpty(itemId))
            {
                TeamInventory.Add(itemId, itemName);
                LevelNet.SfxAll(Sfx.Pickup, transform.position, 0.6f);
            }
            else LevelNet.SfxAll(Sfx.Rustle, transform.position, 0.5f);
            LevelNet.ToastAll($"{who.Net.DisplayName}: {message}", 4.5f);
        }
    }
}
