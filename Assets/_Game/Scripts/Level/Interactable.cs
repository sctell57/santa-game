using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Base for anything an elf can use with the Interact button (E / Y): search a body,
    /// pick up a key, pick a lock, read a paper. ElfInteractor finds the nearest one in front
    /// of the elf through any collider on this object or its children (triggers count).
    /// HoldDuration above 0 means "hold the button this long" (searching, lockpicking).
    ///
    /// Online: the elf's own player does the aiming and the hold timer, then asks the host, and
    /// Interact runs on the host (which tells everyone what happened). RunsLocally = true skips the
    /// host for purely personal things (reading a paper). Needs a NetworkObject on the same object.
    /// </summary>
    public abstract class Interactable : NetworkBehaviour
    {
        [SerializeField, Tooltip("Seconds the button must be held. 0 = a single press.")]
        protected float holdDuration;

        public virtual float HoldDuration => holdDuration;

        /// <summary>True runs Interact on the player who pressed the button instead of on the host.</summary>
        public virtual bool RunsLocally => false;

        /// <summary>False hides the prompt entirely (already searched, already taken, door open).</summary>
        public virtual bool IsAvailable => true;

        /// <summary>Prompt text after the button glyph, e.g. "Search slumped elf".</summary>
        public abstract string Prompt(ElfInteractor who);

        /// <summary>False shows the prompt but pressing only shows BlockedMessage. Checked on both sides.</summary>
        public virtual bool CanInteract(ElfInteractor who) => true;

        public virtual string BlockedMessage(ElfInteractor who) => null;

        /// <summary>Runs on the host (or locally if RunsLocally).</summary>
        public abstract void Interact(ElfInteractor who);
    }
}
