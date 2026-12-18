using System;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Press Interact to take something (key, flashlight). The object disappears for everyone.
    /// Flashlights are personal (one each, they go to whoever took it); everything else goes in
    /// the team's shared pockets.
    /// </summary>
    public class ItemPickup : Interactable, ISaveState
    {
        [SerializeField] string itemId = "";
        [SerializeField] string itemName = "thing";
        [SerializeField, TextArea] string message = "";

        readonly NetworkVariable<bool> taken = new();

        /// <summary>Fired once, on the host, when an elf takes this.</summary>
        public event Action<ElfInteractor> Taken;

        bool Personal => itemId == ItemIds.Flashlight;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string itemId, string itemName, string message)
        {
            this.itemId = itemId;
            this.itemName = itemName;
            this.message = message;
        }

        public override void OnNetworkSpawn()
        {
            taken.OnValueChanged += OnTakenChanged;
            SetVisible(!taken.Value);
        }

        public override void OnNetworkDespawn() => taken.OnValueChanged -= OnTakenChanged;

        void OnTakenChanged(bool _, bool now) => SetVisible(!now);

        /// <summary>Hidden rather than deactivated: switching off a networked object breaks it.</summary>
        void SetVisible(bool visible)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = visible;
        }

        public override bool IsAvailable => !taken.Value;

        /// <summary>Host only, dev tools: take it for the team without anyone walking there (no Taken event).</summary>
        public void ForceTaken()
        {
            if (!IsServer || taken.Value || Personal) return;
            taken.Value = true;
            TeamInventory.Add(itemId, itemName);
        }

        public bool TryCaptureSave(out int state) { state = taken.Value ? 1 : 0; return true; }

        /// <summary>Team wipe: a pickup taken after the save comes back. (Flashlights stay with whoever has one.)</summary>
        public void RestoreSave(int state)
        {
            if (Personal) return;
            taken.Value = state == 1;
        }

        public override bool CanInteract(ElfInteractor who) => !Personal || !who.Net.HasFlashlight;

        public override string BlockedMessage(ElfInteractor who) => $"You already have a {itemName.ToLowerInvariant()}. Leave it for a friend.";

        public override string Prompt(ElfInteractor who) => $"Take {itemName}";

        public override void Interact(ElfInteractor who)
        {
            if (taken.Value) return;
            taken.Value = true;
            string text = string.IsNullOrEmpty(message) ? $"Took the {itemName}." : message;
            if (Personal)
            {
                who.Net.GiveFlashlight();
                who.Net.ToastOwner(text, 4.5f);
                LevelNet.SfxAll(Sfx.Pickup, transform.position, 0.7f);
            }
            else
            {
                TeamInventory.Add(itemId, itemName);
                LevelNet.SfxAll(Sfx.Pickup, transform.position, 0.7f);
                LevelNet.ToastAll($"{who.Net.DisplayName}: {text}", 4.5f);
            }
            Taken?.Invoke(who);
        }
    }
}
