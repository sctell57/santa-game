using System;
using EvilSanta.Player;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Placeholder security guard elf. Waits offstage until BeginEntrance, walks in along the
    /// entry path, then loops a patrol. Noises within earshot pull him over to look around.
    /// If he sees an elf in his view cone (or bumps into one) that elf is caught and goes back
    /// to their last checkpoint.
    /// Moves on rails (straight lines between points, by moving the transform each frame; the
    /// kinematic Rigidbody just follows), so keep routes clear of furniture. If he makes no progress
    /// for a while he skips to the next point and says so in the Console. Swap for a NavMeshAgent
    /// once the AI Navigation package is in.
    ///
    /// Online: the brain runs on the host only. A NetworkTransform sends his position to everyone,
    /// and his lights follow a synced on/off value. He watches every player's elf.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GuardElf : NetworkBehaviour
    {
        public enum State { Offstage, Entering, Patrol, Investigate }

        [SerializeField] Transform[] entryPath = Array.Empty<Transform>();
        [SerializeField] Transform[] patrolPoints = Array.Empty<Transform>();
        [SerializeField] float walkSpeed = 1.1f;
        [SerializeField] float investigateSpeed = 1.7f;
        [SerializeField] float turnSpeed = 220f;
        [SerializeField] float pauseAtPoint = 1f;
        [SerializeField, Tooltip("Start patrolling as soon as the level starts (no scripted entrance).")]
        bool patrolFromStart;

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
        ElfNetwork[] elves = Array.Empty<ElfNetwork>();
        readonly NetworkVariable<bool> lightsOn = new();
        float nextElfRefresh;
        Vector3 progressCheckPos;
        float progressCheckTime;

        [SerializeField, Tooltip("Log state changes to the Console.")]
        bool debugLog = true;

        public State Current => state;
        public event Action EntranceFinished;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Transform[] entryPath, Transform[] patrolPoints, Light[] lights, bool patrolFromStart = false)
        {
            this.entryPath = entryPath;
            this.patrolPoints = patrolPoints;
            this.lights = lights;
            this.patrolFromStart = patrolFromStart;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None; // we move the transform ourselves
            ApplyLights(false);
        }

        public override void OnNetworkSpawn()
        {
            lightsOn.OnValueChanged += OnLightsChanged;
            ApplyLights(lightsOn.Value);
            if (IsServer && patrolFromStart) BeginEntrance();
        }

        /// <summary>
        /// Host only, after a team wipe: if he's on the floor, drop whatever he was investigating and
        /// pick his patrol back up, with a few seconds' grace so nobody is caught while waking up.
        /// </summary>
        public void ResetAfterWipe()
        {
            if (!IsServer || state == State.Offstage) return;
            graceUntil = Time.time + 5f;
            if (patrolPoints.Length == 0) return;
            SetState(State.Patrol);
            index = NearestPatrolPoint();
            waitUntil = Time.time + pauseAtPoint;
        }

        public override void OnNetworkDespawn() => lightsOn.OnValueChanged -= OnLightsChanged;

        void OnLightsChanged(bool _, bool on) => ApplyLights(on);

        void OnEnable() => NoiseSystem.Heard += OnNoise;
        void OnDisable() => NoiseSystem.Heard -= OnNoise;

        /// <summary>Host only.</summary>
        public void BeginEntrance()
        {
            if (!IsServer || state != State.Offstage) return;
            SetLights(true);
            index = 0;
            SetState(entryPath.Length > 0 ? State.Entering : State.Patrol);
            if (patrolPoints.Length == 0) Debug.LogWarning("[Evil Santa] Guard has no patrol points.", this);
        }

        void OnNoise(NoiseEvent e)
        {
            if (!IsServer || (state != State.Patrol && state != State.Investigate)) return;
            if ((e.Position - transform.position).sqrMagnitude > e.Radius * e.Radius * hearing * hearing) return;
            bool wasCalm = state == State.Patrol;
            noisePosition = e.Position;
            arrivedAtNoise = false;
            SetState(State.Investigate);
            if (wasCalm) LevelNet.ToastAll("The guard heard that...", 2f);
        }

        void Update()
        {
            if (!IsServer || state == State.Offstage) return;
            float now = Time.time;
            float dt = Time.deltaTime;

            switch (state)
            {
                case State.Entering:
                    if (MoveTo(entryPath[index].position, walkSpeed, dt))
                    {
                        index++;
                        if (index >= entryPath.Length)
                        {
                            SetState(State.Patrol);
                            index = 0; // first patrol point is the one by the door
                            EntranceFinished?.Invoke();
                        }
                    }
                    break;

                case State.Patrol:
                    if (patrolPoints.Length == 0 || now < waitUntil) break;
                    if (MoveTo(patrolPoints[index].position, walkSpeed, dt))
                    {
                        index = (index + 1) % patrolPoints.Length;
                        waitUntil = now + pauseAtPoint;
                    }
                    break;

                case State.Investigate:
                    if (!arrivedAtNoise)
                    {
                        if (MoveTo(noisePosition, investigateSpeed, dt, stopShort: 0.5f))
                        {
                            arrivedAtNoise = true;
                            waitUntil = now + lookAroundSeconds;
                        }
                    }
                    else if (now < waitUntil)
                    {
                        // Look around: sweep left and right.
                        float yaw = Mathf.Sin((waitUntil - now) * 2.2f) * 70f * dt;
                        transform.rotation *= Quaternion.Euler(0f, yaw, 0f);
                    }
                    else
                    {
                        SetState(State.Patrol);
                        index = NearestPatrolPoint();
                    }
                    break;
            }

            CheckProgress(now);

            if (now >= graceUntil) LookForElves(now);
        }

        /// <summary>Walk toward a point on the floor. True once there.</summary>
        bool MoveTo(Vector3 target, float speed, float dt, float stopShort = 0.05f)
        {
            Vector3 pos = transform.position;
            Vector3 to = target - pos;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance <= stopShort) return true;

            Vector3 dir = to / distance;
            Quaternion facing = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * dt);
            // Shuffle slowly while still turning to face the way.
            float alignment = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            float step = Mathf.Min(speed * Mathf.Lerp(0.3f, 1f, alignment) * dt, distance - stopShort);
            transform.position = pos + dir * step;
            return false;
        }

        /// <summary>Watchdog: if he hasn't moved 5 cm in 2 s while walking, skip to the next point.</summary>
        void CheckProgress(float now)
        {
            bool walking = state == State.Entering || (state == State.Patrol && now >= waitUntil) ||
                           (state == State.Investigate && !arrivedAtNoise);
            if (!walking || (transform.position - progressCheckPos).sqrMagnitude > 0.0025f)
            {
                progressCheckPos = transform.position;
                progressCheckTime = now;
                return;
            }
            if (now - progressCheckTime < 2f) return;
            progressCheckTime = now;
            Debug.LogWarning($"[Evil Santa] Guard stuck at {transform.position} in {state}; skipping ahead.", this);
            if (state == State.Entering) { index++; if (index >= entryPath.Length) { SetState(State.Patrol); index = 0; } }
            else if (state == State.Patrol && patrolPoints.Length > 0) index = (index + 1) % patrolPoints.Length;
            else { SetState(State.Patrol); index = NearestPatrolPoint(); }
        }

        void SetState(State next)
        {
            if (debugLog && next != state) Debug.Log($"[Evil Santa] Guard: {state} -> {next}", this);
            state = next;
        }

        int NearestPatrolPoint()
        {
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                float sq = (patrolPoints[i].position - transform.position).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }

        void LookForElves(float now)
        {
            if (now >= nextElfRefresh)
            {
                elves = FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None);
                nextElfRefresh = now + 1f;
            }

            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 forward = transform.forward;
            foreach (ElfNetwork elf in elves)
            {
                if (elf == null || !elf.IsSpawned || elf.IsJailed) continue; // already locked up
                // Transform, not Rigidbody: other players' elves are moved by their NetworkTransform.
                Vector3 elfPos = elf.transform.position;
                Vector3 target = elfPos + Vector3.up * 0.3f;
                Vector3 to = target - eye;
                float distance = to.magnitude;

                Vector3 flat = elfPos - transform.position;
                float height = flat.y;
                flat.y = 0f;
                if (flat.magnitude <= catchDistance + 0.15f && Mathf.Abs(height) < 0.4f) { Catch(elf, now); return; }

                if (distance > viewDistance) continue;
                if (Vector3.Angle(forward, to) > viewHalfAngle) continue;
                if (Physics.Raycast(eye, to / distance, out RaycastHit hit, distance, Physics.DefaultRaycastLayers,
                                    QueryTriggerInteraction.Ignore) && hit.rigidbody != elf.Motor.Body)
                    continue; // something's in the way
                Catch(elf, now);
                return;
            }
        }

        void Catch(ElfNetwork elf, float now)
        {
            graceUntil = now + graceSeconds;
            LevelNet.SfxAll(Sfx.Jingle, transform.position, 0.8f, 0.6f);
            elf.Catch();
            if (state == State.Investigate) { SetState(State.Patrol); index = NearestPatrolPoint(); }
        }

        void SetLights(bool on)
        {
            if (IsServer) lightsOn.Value = on;
            ApplyLights(on);
        }

        void ApplyLights(bool on)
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
