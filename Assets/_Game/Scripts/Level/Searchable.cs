using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Hold Interact to search something once: an incapacitated elf's pockets, a cot, a bucket.
    /// It may hold one item (for example a lockpick part) or nothing but a creepy line of text.
    /// </summary>
    public class Searchable : Interactable
    {
        [SerializeField] string displayName = "pockets";
        [SerializeField, Tooltip("Leave empty if there's nothing useful here.")]
        string itemId = "";
        [SerializeField] string itemName = "";
        [SerializeField, TextArea] string message = "Nothing useful.";

        bool searched;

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

        public override bool IsAvailable => !searched;

        public override string Prompt(ElfInteractor who) => $"Search {displayName}";

        public override void Interact(ElfInteractor who)
        {
            searched = true;
            if (!string.IsNullOrEmpty(itemId))
            {
                who.Inventory.Add(itemId, itemName);
                ProceduralSfx.Play(ProceduralSfx.Pickup, transform.position, 0.6f);
            }
            else ProceduralSfx.Play(ProceduralSfx.Rustle, transform.position, 0.5f);
            LevelHud.Toast(message, 4.5f);
        }
    }
}
