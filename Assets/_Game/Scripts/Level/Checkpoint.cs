using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Trigger volume: your elf respawns here from now on (falling, R, getting caught).
    /// Each player tracks their own checkpoint, so a friend reaching it doesn't move you.
    /// The spawn point is this transform's position and facing.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] string message = "";

        bool announced;

        public void Configure(string message) => this.message = message;

        void OnTriggerEnter(Collider other)
        {
            if (!ElfNetwork.IsLocalElf(other.attachedRigidbody, out ElfNetwork elf)) return;
            elf.Motor.SetSpawnPoint(transform.position, transform.rotation);
            if (announced || string.IsNullOrEmpty(message)) return;
            announced = true;
            LevelHud.Toast(message);
        }
    }
}
