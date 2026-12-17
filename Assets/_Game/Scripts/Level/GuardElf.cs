using System;
using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Placeholder security guard elf. Waits offstage until BeginEntrance, walks in along the
    /// entry path, then loops a patrol. Noises within earshot pull him over to look around.
    /// If he sees an elf in his view cone (or bumps into one) that elf is caught and goes back
    /// to their last checkpoint.
    /// Moves on rails (kinematic, straight lines between points), so keep routes clear of
    /// furniture. Swap for a NavMeshAgent once the AI Navigation package is in.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GuardElf : MonoBehaviour
    {
        public enum State { Offstage, Entering, Patrol, Investigate }

        [SerializeField] Transform[] entryPath = Array.Empty<Transform>();
        [SerializeField] Transform[] patrolPoints = Array.Empty<Transform>();
        [SerializeField] float walkSpeed = 1.1f;
        [SerializeField] float investigateSpeed = 1.7f;
        [SerializeField] float turnSpeed = 220f;
        [SerializeField] float pauseAtPoint = 1f;

        [Header("Senses")]
        [SerializeField] float viewDistance = 4.5f;
        [SerializeField, Range(5f, 90f)] float viewHalfAngle = 38f;
        [SerializeField, Tooltip("Bumping into him at this distance always gets you caught.")]
        float catchDistance = 0.45f;
        [SerializeField] float eyeHeight = 0.5f;
        [SerializeField, Tooltip("Scales every noise's radius for this guard.")]
        float hearing = 1f;
        [SerializeField] float lookAroundSeconds = 2.5f;
        [SerializeField, Tooltip("After a catch, seconds before he can catch anyone again.")]
        float graceSeconds = 3f;

        [Header("Lights (off while offstage)")]
        [SerializeField] Light[] lights = Array.Empty<Light>();

        Rigidbody body;
        State state = State.Offstage;
        int index;
        float waitUntil;
        float graceUntil;
        bool arrivedAtNoise;
        Vector3 noisePosition;
        ElfMotor[] elves = Array.Empty<ElfMotor>();
        float nextElfRefresh;

        public State Current => state;
        public event Action EntranceFinished;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Transform[] entryPath, Transform[] patrolPoints, Light[] lights)
        {
            this.entryPath = entryPath;
            this.patrolPoints = patrolPoints;
            this.lights = lights;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            SetLights(false);
        }

        void OnEnable() => NoiseSystem.Heard += OnNoise;
        void OnDisable() => NoiseSystem.Heard -= OnNoise;

        public void BeginEntrance()
        {
            if (state != State.Offstage) return;
            SetLights(true);
            index = 0;
            state = entryPath.Length > 0 ? State.Entering : State.Patrol;
        }

        void OnNoise(NoiseEvent e)
        {
            if (state != State.Patrol && state != State.Investigate) return;
            if ((e.Position - body.position).sqrMagnitude > e.Radius * e.Radius * hearing * hearing) return;
            bool wasCalm = state == State.Patrol;
            noisePosition = e.Position;
            arrivedAtNoise = false;
            state = State.Investigate;
            if (wasCalm) LevelHud.Toast("The guard heard that...", 2f);
        }

        void FixedUpdate()
        {
            if (state == State.Offstage) return;
            float now = Time.time;

            switch (state)
            {
                case State.Entering:
                    if (MoveTo(entryPath[index].position, walkSpeed))
                    {
                        index++;
                        if (index >= entryPath.Length)
                        {
                            state = State.Patrol;
                            index = NearestPatrolPoint();
                            EntranceFinished?.Invoke();
                        }
                    }
                    break;

                case State.Patrol:
                    if (patrolPoints.Length == 0 || now < waitUntil) break;
                    if (MoveTo(patrolPoints[index].position, walkSpeed))
                    {
                        index = (index + 1) % patrolPoints.Length;
                        waitUntil = now + pauseAtPoint;
                    }
                    break;

                case State.Investigate:
                    if (!arrivedAtNoise)
                    {
                        if (MoveTo(noisePosition, investigateSpeed, stopShort: 0.5f))
                        {
                            arrivedAtNoise = true;
                            waitUntil = now + lookAroundSeconds;
                        }
                    }
                    else if (now < waitUntil)
                    {
                        // Look around: sweep left and right.
                        float yaw = Mathf.Sin((waitUntil - now) * 2.2f) * 70f * Time.fixedDeltaTime;
                        body.MoveRotation(body.rotation * Quaternion.Euler(0f, yaw, 0f));
                    }
                    else
                    {
                        state = State.Patrol;
                        index = NearestPatrolPoint();
                    }
                    break;
            }

            if (now >= graceUntil) LookForElves(now);
        }

        /// <summary>Walk toward a point on the floor. True once there.</summary>
        bool MoveTo(Vector3 target, float speed, float stopShort = 0.05f)
        {
            Vector3 pos = body.position;
            Vector3 to = target - pos;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance <= stopShort) return true;

            Vector3 dir = to / distance;
            Quaternion facing = Quaternion.LookRotation(dir, Vector3.up);
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeed * Time.fixedDeltaTime));
            // Shuffle slowly while still turning to face the way.
            float alignment = Mathf.Clamp01(Vector3.Dot(body.rotation * Vector3.forward, dir));
            float step = Mathf.Min(speed * Mathf.Lerp(0.2f, 1f, alignment) * Time.fixedDeltaTime, distance - stopShort);
            body.MovePosition(pos + dir * step);
            return false;
        }

        int NearestPatrolPoint()
        {
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                float sq = (patrolPoints[i].position - body.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }

        void LookForElves(float now)
        {
            if (now >= nextElfRefresh)
            {
                elves = FindObjectsByType<ElfMotor>(FindObjectsSortMode.None);
                nextElfRefresh = now + 2f;
            }

            Vector3 eye = body.position + Vector3.up * eyeHeight;
            Vector3 forward = body.rotation * Vector3.forward;
            foreach (ElfMotor elf in elves)
            {
                if (elf == null) continue;
                Vector3 target = elf.Body.position + Vector3.up * 0.3f;
                Vector3 to = target - eye;
                float distance = to.magnitude;

                Vector3 flat = elf.Body.position - body.position;
                float height = flat.y;
                flat.y = 0f;
                if (flat.magnitude <= catchDistance + 0.15f && Mathf.Abs(height) < 0.4f) { Catch(elf, now); return; }

                if (distance > viewDistance) continue;
                if (Vector3.Angle(forward, to) > viewHalfAngle) continue;
                if (Physics.Raycast(eye, to / distance, out RaycastHit hit, distance, Physics.DefaultRaycastLayers,
                                    QueryTriggerInteraction.Ignore) && hit.rigidbody != elf.Body)
                    continue; // something's in the way
                Catch(elf, now);
                return;
            }
        }

        void Catch(ElfMotor elf, float now)
        {
            graceUntil = now + graceSeconds;
            ProceduralSfx.Play(ProceduralSfx.Jingle, body.position, 0.8f, 0.6f);
            LevelHud.Banner("CAUGHT!\nThe guard drags you back by the collar.", 2.5f);
            elf.Respawn();
            if (state == State.Investigate) { state = State.Patrol; index = NearestPatrolPoint(); }
        }

        void SetLights(bool on)
        {
            foreach (Light l in lights) if (l != null) l.enabled = on;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.56f, 0.65f, 0.88f, 0.8f);
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 l = Quaternion.Euler(0f, -viewHalfAngle, 0f) * transform.forward * viewDistance;
            Vector3 r = Quaternion.Euler(0f, viewHalfAngle, 0f) * transform.forward * viewDistance;
            Gizmos.DrawLine(eye, eye + l);
            Gizmos.DrawLine(eye, eye + r);
            Gizmos.DrawLine(eye + l, eye + r);
            Gizmos.color = Color.yellow;
            for (int i = 0; i < patrolPoints.Length; i++)
                if (patrolPoints[i] != null && patrolPoints[(i + 1) % patrolPoints.Length] != null)
                    Gizmos.DrawLine(patrolPoints[i].position, patrolPoints[(i + 1) % patrolPoints.Length].position);
        }
    }
}
