using EvilSanta.Level;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>
    /// Toggles the elf's flashlight (Q / D-pad up) once they've picked one up.
    /// The beam is a shadowed spot light, so count it in the 4-shadowed-lights budget
    /// (with 4 players and 2 flashlights that's both beams plus the bulb and the candle).
    /// On/off is synced through ElfNetwork, so everyone sees everyone's beam.
    /// </summary>
    [RequireComponent(typeof(ElfInput))]
    public class ElfFlashlight : MonoBehaviour
    {
        [SerializeField] Light beam;

        ElfInput input;
        ElfMotor motor;
        ElfNetwork net;

        public bool IsOn => beam != null && beam.enabled;

        void Awake()
        {
            input = GetComponent<ElfInput>();
            motor = GetComponent<ElfMotor>();
            net = GetComponent<ElfNetwork>();
            if (beam != null) beam.enabled = false;
        }

        public void SetBeam(bool on)
        {
            if (beam != null) beam.enabled = on;
        }

        // The beam points where its elf looks: your camera for you, the synced pitch for others.
        void LateUpdate()
        {
            if (beam == null || !beam.enabled) return;
            bool mine = net == null || net.IsOwner;
            if (mine && motor != null && motor.CameraRig != null && motor.CameraRig.FirstPerson)
                beam.transform.rotation = motor.CameraRig.transform.rotation;
            else if (!mine)
                beam.transform.rotation = transform.rotation * Quaternion.Euler(net.LookPitch, 0f, 0f);
        }

        void Update()
        {
            if (net == null || !net.IsSpawned || !net.IsOwner || !input.enabled) return;
            if (!input.ConsumeFlashlight()) return;
            if (!net.HasFlashlight)
            {
                LevelHud.Toast("You don't have a flashlight.", 2f);
                return;
            }
            net.SetFlashlight(!net.FlashlightOn);
            ProceduralSfx.Play(Sfx.Click, transform.position, 0.4f, 1.6f);
        }
    }
}
