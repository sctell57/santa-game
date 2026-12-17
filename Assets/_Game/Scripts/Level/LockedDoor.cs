using System.Collections;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// A door that swings open on its hinge (this transform) once an elf has the right item(s):
    /// two lockpick parts for the cell, the key for the exit. Scripts can also force it open and
    /// shut again (the guard walking in). Place this on the hinge; the door panel is a child.
    /// </summary>
    public class LockedDoor : Interactable
    {
        [SerializeField] string requiredItem = ItemIds.JailKey;
        [SerializeField, Min(1)] int requiredCount = 1;
        [SerializeField, Tooltip("Use up the items (lockpicks break, keys don't).")]
        bool consumeItems;
        [SerializeField, Tooltip("Prompt when you have what it takes, e.g. \"Pick the lock\".")]
        string actionPrompt = "Unlock door";
        [SerializeField, Tooltip("Prompt when you don't, e.g. \"Cell door (locked)\".")]
        string lockedPrompt = "Door (locked)";
        [SerializeField, TextArea] string lockedMessage = "It's locked.";
        [SerializeField, TextArea] string openedMessage = "";
        [SerializeField, Tooltip("Degrees around Y when fully open.")]
        float openAngle = -100f;
        [SerializeField] float swingSeconds = 0.7f;

        Quaternion closedRotation;
        Coroutine swing;
        bool busy;

        public bool IsOpen { get; private set; }

        void Awake() => closedRotation = transform.localRotation;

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

        public override bool IsAvailable => !IsOpen && !busy;

        public override bool CanInteract(ElfInteractor who) => who.Inventory.Has(requiredItem, requiredCount);

        public override string Prompt(ElfInteractor who) => CanInteract(who) ? actionPrompt : lockedPrompt;

        public override string BlockedMessage(ElfInteractor who) => lockedMessage;

        public override void Interact(ElfInteractor who)
        {
            if (!CanInteract(who)) return;
            if (consumeItems) who.Inventory.Remove(requiredItem, requiredCount);
            ProceduralSfx.Play(ProceduralSfx.Click, transform.position, 0.9f);
            if (!string.IsNullOrEmpty(openedMessage)) LevelHud.Toast(openedMessage, 4f);
            Open();
        }

        /// <summary>Swing open without a key (scripted events).</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            SwingTo(closedRotation * Quaternion.Euler(0f, openAngle, 0f));
        }

        /// <summary>Swing shut. It stays locked until someone uses the item again.</summary>
        public void CloseAndLock()
        {
            if (!IsOpen) return;
            IsOpen = false;
            SwingTo(closedRotation);
            ProceduralSfx.Play(ProceduralSfx.Click, transform.position, 0.7f, 0.8f);
        }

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
