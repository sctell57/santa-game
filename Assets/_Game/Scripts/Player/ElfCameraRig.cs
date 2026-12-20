using UnityEngine;
using UnityEngine.Rendering;

namespace EvilSanta.Player
{
    /// <summary>
    /// The camera's pivot: follows the elf and turns with look input. A Cinemachine camera tracks it.
    /// First person (default): the pivot sits at the elf's eyes, the Cinemachine camera is hard-locked
    /// to it, the elf always faces where you look, and your own body only casts a shadow.
    /// Third person: the pivot floats above the elf and Cinemachine's Third Person Follow orbits it.
    /// It is a separate object from the elf so ragdolls in Week 3 can't spin the camera.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ElfCameraRig : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] ElfInput input;
        [SerializeField, Tooltip("First person (eyes) or third person (orbit). Rebuild the level after changing.")]
        bool firstPerson = true;
        [SerializeField, Tooltip("First person: eye height above the elf's feet (the 0.55 m elf's eyes are at about 0.44 m).")]
        float eyeHeight = 0.44f;
        [SerializeField, Tooltip("Third person: pivot height above the elf's feet. The camera sits about 1 m up in total.")]
        float pivotHeight = 0.45f;
        [SerializeField, Tooltip("Third person: higher = follows the elf more tightly.")]
        float followSharpness = 18f;
        [SerializeField, Tooltip("Negative looks up. Elves spend a lot of time looking up at furniture.")]
        float minPitch = -80f;
        [SerializeField] float maxPitch = 80f;
        [SerializeField] float startPitch = 0f;

        float yaw, pitch;

        // Screen shake (Santa's footsteps). Shared by every rig; only your own camera exists anyway.
        static float shakeAmount, shakeSeconds = 1f, shakeUntil;
        static float ShakeNow => Time.time >= shakeUntil ? 0f : shakeAmount * (shakeUntil - Time.time) / shakeSeconds;

        /// <summary>
        /// Shake the camera. amount 1 = a hard jolt (about 2.5 degrees and 3 cm), fading out over seconds.
        /// A stronger shake replaces a weaker one; a weaker one never cuts a strong one short.
        /// </summary>
        public static void Shake(float amount, float seconds)
        {
            if (amount <= 0f || seconds <= 0f || amount < ShakeNow) return;
            shakeAmount = amount;
            shakeSeconds = seconds;
            shakeUntil = Time.time + seconds;
        }

        /// <summary>Camera heading in degrees. Movement is relative to this.</summary>
        public float Yaw => yaw;
        /// <summary>Camera pitch in degrees (negative looks up).</summary>
        public float Pitch => pitch;
        public Vector3 FlatForward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        /// <summary>Where the camera looks, pitch included.</summary>
        public Vector3 LookForward => Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
        public bool FirstPerson => firstPerson;

        void Awake()
        {
            pitch = startPitch;
            if (target != null) Bind(target, input);
        }

        public void Bind(Transform newTarget, ElfInput newInput)
        {
            target = newTarget;
            input = newInput;
            if (target == null) return;
            yaw = target.eulerAngles.y;
            transform.SetPositionAndRotation(Goal(), Quaternion.Euler(pitch, yaw, 0f));
            if (firstPerson) HideOwnBody(target);
        }

        Vector3 Goal() => target.position + Vector3.up * (firstPerson ? eyeHeight : pivotHeight);

        /// <summary>Your own body would fill the screen; keep only its shadow.</summary>
        static void HideOwnBody(Transform elf)
        {
            foreach (Renderer r in elf.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        void LateUpdate()
        {
            if (target == null) return;

            if (input != null)
            {
                Vector2 look = input.LookDelta;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 jolt = Vector3.zero;
            float s = ShakeNow;
            if (s > 0f)
            {
                float n = Time.time * 28f;
                float N(float seed) => Mathf.PerlinNoise(seed, n) * 2f - 1f;
                rotation *= Quaternion.Euler(N(1.3f) * 2.5f * s, N(7.1f) * 1.5f * s, N(4.7f) * 1.2f * s);
                jolt = new Vector3(0f, N(9.9f) * 0.03f * s, 0f);
            }
            if (firstPerson)
            {
                transform.SetPositionAndRotation(Goal() + jolt, rotation);
                return;
            }
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, Goal(), t) + jolt, rotation);
        }
    }
}
