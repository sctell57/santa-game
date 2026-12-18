using System;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// One of Wick's hidden candles: a save point. Hold Interact to light it (first time) or to rest
    /// by it (saves again). Saving remembers the team's progress, resets the jail's security, and sets
    /// where everyone wakes up after a team wipe (the spawn markers next to it).
    /// Lit candles stay lit for everyone, even after a wipe: they're story, not loot.
    /// </summary>
    public class WickCandle : Interactable
    {
        [SerializeField] string label = "Wick's candle";
        [SerializeField, TextArea] string firstLightMessage = "";
        [SerializeField, Tooltip("Where Elf 1-4 wake up after a team wipe (children of this).")]
        Transform wakeSpots;
        [SerializeField] Light flame;
        [SerializeField] Renderer flameRenderer;

        readonly NetworkVariable<bool> lit = new();
        float nextSave;

        public event Action Lit;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string label, string firstLightMessage, Transform wakeSpots, Light flame, Renderer flameRenderer)
        {
            this.label = label;
            this.firstLightMessage = firstLightMessage;
            this.wakeSpots = wakeSpots;
            this.flame = flame;
            this.flameRenderer = flameRenderer;
            holdDuration = 1f;
        }

        void Reset() => holdDuration = 1f;

        void Awake() => Apply(false);

        public override void OnNetworkSpawn()
        {
            lit.OnValueChanged += OnLitChanged;
            Apply(lit.Value);
        }

        public override void OnNetworkDespawn() => lit.OnValueChanged -= OnLitChanged;

        void OnLitChanged(bool _, bool now) => Apply(now);

        void Apply(bool on)
        {
            if (flame != null) flame.enabled = on;
            if (flameRenderer != null) flameRenderer.enabled = on;
        }

        public override string Prompt(ElfInteractor who) =>
            lit.Value ? $"Rest by {label}  (save)" : $"Light {label}";

        public override void Interact(ElfInteractor who)
        {
            if (SaveSystem.Instance == null) return;
            bool first = !lit.Value;
            if (!first && Time.time < nextSave) return; // no spamming saves
            nextSave = Time.time + 3f;

            if (first)
            {
                lit.Value = true;
                LevelNet.SfxAll(Sfx.Click, transform.position, 0.6f, 1.6f);
                if (!string.IsNullOrEmpty(firstLightMessage))
                    LevelNet.ToastAll($"{who.Net.DisplayName}: {firstLightMessage}", 6f);
                Lit?.Invoke();
            }
            SaveSystem.Instance.Save(label, SaveSystem.PosesFrom(wakeSpots));
        }
    }
}
