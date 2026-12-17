using System;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>Press Interact to put an item in your pockets (key, flashlight). The object disappears.</summary>
    public class ItemPickup : Interactable
    {
        [SerializeField] string itemId = "";
        [SerializeField] string itemName = "thing";
        [SerializeField, TextArea] string message = "";

        bool taken;

        /// <summary>Fired once, when an elf takes this.</summary>
        public event Action<ElfInteractor> Taken;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string itemId, string itemName, string message)
        {
            this.itemId = itemId;
            this.itemName = itemName;
            this.message = message;
        }

        public override bool IsAvailable => !taken;

        public override string Prompt(ElfInteractor who) => $"Take {itemName}";

        public override void Interact(ElfInteractor who)
        {
            if (taken) return;
            taken = true;
            who.Inventory.Add(itemId, itemName);
            ProceduralSfx.Play(ProceduralSfx.Pickup, transform.position, 0.7f);
            LevelHud.Toast(string.IsNullOrEmpty(message) ? $"Took the {itemName}." : message, 4.5f);
            Taken?.Invoke(who);
            gameObject.SetActive(false);
        }
    }
}
