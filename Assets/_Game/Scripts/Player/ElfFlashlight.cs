using EvilSanta.Level;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>
    /// Toggles the elf's flashlight (Q / D-pad up) once they've picked one up.
    /// The beam is a shadowed spot light, so count it in the 4-shadowed-lights budget.
    /// </summary>
    [RequireComponent(typeof(ElfInput))]
    public class ElfFlashlight : MonoBehaviour
    {
        [SerializeField] Light beam;

        ElfInput input;
        ElfInventory inventory;
        ElfMotor motor;

        public bool IsOn => beam != null && beam.enabled;

        void Awake()
        {
            input = GetComponent<ElfInput>();
            inventory = GetComponent<ElfInventory>();
            motor = GetComponent<ElfMotor>();
            if (beam != null) beam.enabled = false;
        }

        // In first person the beam points where you look.
        void LateUpdate()
        {
            if (beam == null || !beam.enabled || motor == null || motor.CameraRig == null || !motor.CameraRig.FirstPerson) return;
            beam.transform.rotation = motor.CameraRig.transform.rotation;
        }

        void Update()
        {
            if (!input.ConsumeFlashlight()) return;
            if (inventory == null || !inventory.Has(ItemIds.Flashlight))
            {
                LevelHud.Toast("You don't have a flashlight.", 2f);
                return;
            }
            if (beam == null) return;
            beam.enabled = !beam.enabled;
            ProceduralSfx.Play(ProceduralSfx.Click, transform.position, 0.4f, 1.6f);
        }
    }
}
