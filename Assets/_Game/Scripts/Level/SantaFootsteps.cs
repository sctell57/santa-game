using System;
using System.Collections;
using EvilSanta.Player;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Santa walking somewhere you can't see him. Every step is a slow, deep thud the whole level feels:
    /// the camera jolts, dust falls from the ceiling, and anything with a ShakeSwing sways or rattles.
    /// Steps are strongest near him and never fade to nothing, so the whole level shakes.
    /// This only plays the effect on this machine. For co-op, start it on everyone at once
    /// (SantaWalkTrigger does that with an Rpc). Reusable: a wing can use the same call for a
    /// "run and hide while he walks past" moment.
    /// </summary>
    public class SantaFootsteps : MonoBehaviour
    {
        /// <summary>Raised on every step with the step's position and how hard this player feels it (0-1).</summary>
        public static event Action<Vector3, float> Step;

        /// <summary>Dust that falls from the ceiling on each step. Set by whoever starts a walk.</summary>
        public static Material DustMaterial;

        static SantaFootsteps runner;
        ParticleSystem dust;

        /// <summary>
        /// Walk from one point to another in a straight line, one step every interval seconds.
        /// Returns how long the walk takes.
        /// </summary>
        public static float Play(Vector3 from, Vector3 to, int steps, float interval, float nearDistance = 6f, float farDistance = 40f)
        {
            if (runner == null) runner = new GameObject("Santa Footsteps").AddComponent<SantaFootsteps>();
            steps = Mathf.Max(1, steps);
            runner.StartCoroutine(runner.Walk(from, to, steps, interval, nearDistance, farDistance));
            return steps * interval;
        }

        IEnumerator Walk(Vector3 from, Vector3 to, int steps, float interval, float near, float far)
        {
            for (int i = 0; i < steps; i++)
            {
                Vector3 pos = Vector3.Lerp(from, to, steps == 1 ? 0f : i / (steps - 1f));
                Camera cam = Camera.main;
                Vector3 listener = cam != null ? cam.transform.position : pos;
                float d = Vector3.Distance(listener, pos);
                // Close = 1, far = 0.3. Never zero: the whole level feels him.
                float strength = Mathf.Lerp(1f, 0.3f, Mathf.InverseLerp(near, far, d));

                AudioClip thud = ProceduralSfx.Thud;
                // Mostly heard everywhere at once (spatial 0.35), so it feels like the building, not a speaker.
                ProceduralSfx.Play(thud, pos, Mathf.Lerp(0.45f, 1f, strength), UnityEngine.Random.Range(0.92f, 1.02f), 0.35f, far);
                ElfCameraRig.Shake(strength, 0.45f);
                Dust(cam, strength);
                Step?.Invoke(pos, strength);
                yield return new WaitForSeconds(interval);
            }
        }

        void Dust(Camera cam, float strength)
        {
            if (cam == null || DustMaterial == null) return;
            if (dust == null) dust = BuildDust(DustMaterial);
            Vector3 eye = cam.transform.position;
            float up = Physics.Raycast(eye, Vector3.up, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance - 0.05f : 3f;
            Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            dust.transform.position = eye + Vector3.up * up + ahead * 1.2f;
            dust.Emit(Mathf.RoundToInt(15f + 45f * strength));
        }

        static ParticleSystem BuildDust(Material mat)
        {
            var go = new GameObject("Ceiling Dust");
            go.SetActive(false); // configure before it can play
            var ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
            main.gravityModifier = 0.06f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3f, 0.05f, 3f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(true);
            return ps;
        }

        void OnDestroy()
        {
            if (runner == this) runner = null;
        }
    }
}
