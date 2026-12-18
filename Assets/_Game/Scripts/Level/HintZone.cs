using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>Trigger volume that shows your own player a hint the first time your elf walks in.</summary>
    [RequireComponent(typeof(Collider))]
    public class HintZone : MonoBehaviour
    {
        [SerializeField, TextArea] string message = "";
        [SerializeField] float seconds = 6f;

        bool shown;

        public void Configure(string message, float seconds = 6f)
        {
            this.message = message;
            this.seconds = seconds;
        }

        void OnTriggerEnter(Collider other)
        {
            if (shown || !ElfNetwork.IsLocalElf(other.attachedRigidbody, out _)) return;
            shown = true;
            LevelHud.Toast(message, seconds);
        }
    }
}
