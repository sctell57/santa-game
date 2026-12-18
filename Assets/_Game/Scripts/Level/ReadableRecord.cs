using System;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A paper you can read (your criminal record). Interact opens it full screen on your HUD only,
    /// Interact again puts it down. The first time anyone puts it down, PutDown fires on the host
    /// (the guard comes).
    /// </summary>
    public class ReadableRecord : Interactable
    {
        [SerializeField] string itemName = "your criminal record";
        [SerializeField] string title = "CASE FILE";
        [SerializeField, TextArea(6, 20)] string body = "";

        bool putDownOnce;

        /// <summary>Host only.</summary>
        public event Action PutDown;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string itemName, string title, string body)
        {
            this.itemName = itemName;
            this.title = title;
            this.body = body;
        }

        public override bool RunsLocally => true;

        public override string Prompt(ElfInteractor who) => $"Read {itemName}";

        public override void Interact(ElfInteractor who)
        {
            ProceduralSfx.Play(Sfx.Rustle, transform.position, 0.6f, 1.4f);
            string close = who.UsingGamepad ? "[Y]" : "[E]";
            LevelHud.ShowDocument(title, body, $"{close}  Put it down", OnClosed);
        }

        void OnClosed()
        {
            ProceduralSfx.Play(Sfx.Rustle, transform.position, 0.5f, 1.2f);
            if (IsSpawned) PutDownRpc();
        }

        [Rpc(SendTo.Server)]
        void PutDownRpc()
        {
            if (putDownOnce) return;
            putDownOnce = true;
            PutDown?.Invoke();
        }
    }
}
