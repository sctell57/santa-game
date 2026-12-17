using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>Trigger volume that ends the level. For the graybox it just shows a banner.</summary>
    [RequireComponent(typeof(Collider))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField, TextArea] string message = "You escaped!";

        bool done;

        public void Configure(string message) => this.message = message;

        void OnTriggerEnter(Collider other)
        {
            if (done) return;
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || !rb.TryGetComponent(out ElfMotor _)) return;
            done = true;
            ProceduralSfx.Play(ProceduralSfx.Jingle, transform.position, 0.5f, 0.75f);
            LevelHud.Banner(message, 8f);
        }
    }
}
