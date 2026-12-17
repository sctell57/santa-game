using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Trigger volume: elves who walk in respawn here from now on (falling, R, getting caught).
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
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || !rb.TryGetComponent(out ElfMotor motor)) return;
            motor.SetSpawnPoint(transform.position, transform.rotation);
            if (announced || string.IsNullOrEmpty(message)) return;
            announced = true;
            LevelHud.Toast(message);
        }
    }
}
