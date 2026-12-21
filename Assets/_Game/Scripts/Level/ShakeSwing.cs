using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Sways when Santa walks (SantaFootsteps): hanging lanterns swing on their chains, doors shudder
    /// in their frames. Put it on the pivot (the top of a chain, or a door). Purely visual, local.
    /// </summary>
    public class ShakeSwing : MonoBehaviour
    {
        [SerializeField, Tooltip("Degrees it can swing on a full-strength step.")]
        float maxAngle = 8f;
        [SerializeField, Tooltip("Higher = swings back faster.")]
        float stiffness = 14f;
        [SerializeField, Tooltip("Higher = settles sooner.")] float damping = 3f;
        [SerializeField, Tooltip("Rattle on strong steps (doors).")]
        bool rattle;

        Quaternion rest;
        Vector2 angle, velocity;

        /// <summary>Used by the level builder.</summary>
        public void Configure(float maxAngle, bool rattle, float stiffness = 14f)
        {
            this.maxAngle = maxAngle;
            this.rattle = rattle;
            this.stiffness = stiffness;
        }

        void Awake() => rest = transform.localRotation;
        void OnEnable() => SantaFootsteps.Step += Kick;
        void OnDisable() => SantaFootsteps.Step -= Kick;

        void Kick(Vector3 position, float strength)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            velocity += dir * (maxAngle * strength * Mathf.Sqrt(stiffness) * 1.5f);
            if (rattle && strength > 0.45f)
                ProceduralSfx.Play(Sfx.Rattle, transform.position, 0.35f * strength, Random.Range(0.55f, 0.75f));
        }

        void Update()
        {
            if (angle.sqrMagnitude < 1e-4f && velocity.sqrMagnitude < 1e-4f) return;
            float dt = Time.deltaTime;
            velocity += (-angle * stiffness - velocity * damping) * dt;
            angle += velocity * dt;
            angle = Vector2.ClampMagnitude(angle, maxAngle * 1.5f);
            transform.localRotation = rest * Quaternion.Euler(angle.x, 0f, angle.y);
        }
    }
}
