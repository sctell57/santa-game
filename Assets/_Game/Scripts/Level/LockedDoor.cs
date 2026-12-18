using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A door that swings open on its hinge (this transform) once the team has the right item(s):
    /// two lockpick parts for the cell, the key for the exit. Scripts on the host can also force it
    /// open and shut again (the guard walking in). Place this on the hinge; the door panel is a child.
    /// Open/closed lives on the host; every player animates the swing themselves.
    /// No required item = no lock (a stuck panel). requiredElves above 1 = a co-op door: that many
    /// different elves have to finish the Interact within a couple of seconds of each other.
    /// </summary>
    public class LockedDoor : Interactable, ISaveState
    {
        [SerializeField] string requiredItem = ItemIds.JailKey;
        [SerializeField, Min(1)] int requiredCount = 1;
        [SerializeField, Tooltip("Use up the items (lockpicks break, keys don't).")]
        bool consumeItems;
        [SerializeField, Tooltip("Prompt when the team has what it takes, e.g. \"Pick the lock\".")]
        string actionPrompt = "Unlock door";
        [SerializeField, Tooltip("Prompt when it doesn't, e.g. \"Cell door (locked)\".")]
        string lockedPrompt = "Door (locked)";
        [SerializeField, TextArea] string lockedMessage = "It's locked.";
        [SerializeField, TextArea] string openedMessage = "";
        [SerializeField, Tooltip("Degrees around Y when fully open.")]
        float openAngle = -100f;
        [SerializeField] float swingSeconds = 0.7f;
        [SerializeField, Min(1), Tooltip("Different elves who must pull at the same time (co-op door).")]
        int requiredElves = 1;
        [SerializeField, Tooltip("Seconds between the first and last elf's pull.")]
        float teamWindow = 2.5f;
        [SerializeField, Tooltip("Remembered by save points (put back on a team wipe).")]
        bool saveTracked = true;

        readonly Dictionary<ulong, float> pulls = new();

        readonly NetworkVariable<bool> open = new();
        Quaternion closedRotation;
        Coroutine swing;
        bool busy;

        public bool IsOpen => open.Value;

        Quaternion OpenRotation => closedRotation * Quaternion.Euler(0f, openAngle, 0f);

        void Awake() => closedRotation = transform.localRotation;

        public override void OnNetworkSpawn()
        {
            open.OnValueChanged += OnOpenChanged;
            if (open.Value) transform.localRotation = OpenRotation; // joined late
        }

        public override void OnNetworkDespawn() => open.OnValueChanged -= OnOpenChanged;

        /// <summary>Used by the level builder.</summary>
        public void Configure(string requiredItem, int requiredCount, bool consumeItems, float holdSeconds,
                              string actionPrompt, string lockedPrompt, string lockedMessage, string openedMessage,
                              float openAngle = -100f)
        {
            this.requiredItem = requiredItem;
            this.requiredCount = Mathf.Max(1, requiredCount);
            this.consumeItems = consumeItems;
            holdDuration = holdSeconds;
            this.actionPrompt = actionPrompt;
            this.lockedPrompt = lockedPrompt;
            this.lockedMessage = lockedMessage;
            this.openedMessage = openedMessage;
            this.openAngle = openAngle;
        }

        /// <summary>Used by the level builder: how many elves it takes (2 = two elves pull together).</summary>
        public void ConfigureTeam(int elves, float windowSeconds = 2.5f)
        {
            requiredElves = Mathf.Max(1, elves);
            teamWindow = windowSeconds;
        }

        /// <summary>Used by the level builder: false for doors that aren't progress (the holding cell).</summary>
        public void ConfigureSave(bool tracked) => saveTracked = tracked;

        public override bool IsAvailable => !IsOpen && !busy;

        bool Unlocked => string.IsNullOrEmpty(requiredItem) || TeamInventory.Has(requiredItem, requiredCount);

        public override bool CanInteract(ElfInteractor who) => Unlocked;

        public override string Prompt(ElfInteractor who)
        {
            if (!CanInteract(who)) return lockedPrompt;
            return requiredElves > 1 ? $"{actionPrompt}  (needs {requiredElves} elves)" : actionPrompt;
        }

        public bool TryCaptureSave(out int state)
        {
            state = open.Value ? 1 : 0;
            return saveTracked;
        }

        public void RestoreSave(int state)
        {
            if (!IsServer) return;
            pulls.Clear();
            if (state == 1) Open();
            else if (open.Value) open.Value = false; // quietly, the team is waking up elsewhere
        }

        public override string BlockedMessage(ElfInteractor who) => lockedMessage;

        public override void Interact(ElfInteractor who)
        {
            if (IsOpen || !CanInteract(who)) return;
            if (requiredElves > 1 && !EnoughPullers(who)) return;
            if (consumeItems) TeamInventory.Remove(requiredItem, requiredCount);
            LevelNet.SfxAll(Sfx.Click, transform.position, 0.9f);
            if (!string.IsNullOrEmpty(openedMessage)) LevelNet.ToastAll(openedMessage, 4f);
            Open();
        }

        /// <summary>Host: count this elf's pull. True once enough different elves pulled within the window.</summary>
        bool EnoughPullers(ElfInteractor who)
        {
            float now = Time.time;
            ulong id = who.Net != null ? who.Net.OwnerClientId : 0;
            pulls[id] = now;
            var stale = new List<ulong>();
            foreach (KeyValuePair<ulong, float> kv in pulls)
                if (now - kv.Value > teamWindow) stale.Add(kv.Key);
            foreach (ulong s in stale) pulls.Remove(s);
            if (pulls.Count >= requiredElves) { pulls.Clear(); return true; }

            LevelNet.SfxAll(Sfx.Rattle, transform.position, 0.6f, 0.7f);
            int missing = requiredElves - pulls.Count;
            LevelNet.ToastAll($"{who.Net.DisplayName} pulls. It shifts a little, then sticks. " +
                              $"It needs {missing} more {(missing > 1 ? "elves" : "elf")} pulling at the same time.", 3f);
            return false;
        }

        /// <summary>Host only: swing open without a key (scripted events).</summary>
        public void Open()
        {
            if (!IsServer || IsOpen) return;
            open.Value = true;
        }

        /// <summary>Host only: swing shut. It stays locked until someone uses the item again.</summary>
        public void CloseAndLock()
        {
            if (!IsServer || !IsOpen) return;
            open.Value = false;
            LevelNet.SfxAll(Sfx.Click, transform.position, 0.7f, 0.8f);
        }

        void OnOpenChanged(bool _, bool nowOpen) => SwingTo(nowOpen ? OpenRotation : closedRotation);

        void SwingTo(Quaternion goal)
        {
            if (swing != null) StopCoroutine(swing);
            swing = StartCoroutine(Swing(goal));
        }

        IEnumerator Swing(Quaternion goal)
        {
            busy = true;
            Quaternion start = transform.localRotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, swingSeconds))
            {
                transform.localRotation = Quaternion.Slerp(start, goal, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.localRotation = goal;
            busy = false;
            swing = null;
        }
    }
}
