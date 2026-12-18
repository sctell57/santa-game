using EvilSanta.Gameplay;
using EvilSanta.UI;
using Unity.Netcode.Components;
using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>
    /// Rigidbody capsule movement: camera-relative walking, sprint, buffered and
    /// coyote-time jumps, snappy falls, and slippery ice via SurfaceProperties.
    /// A Rigidbody (not a CharacterController) so presents, ramps and, later,
    /// the ragdoll and NetworkRigidbody all speak the same physics.
    /// Online, this only runs on your own elf (owner-authoritative); others are puppets.
    /// Co-op boost: hold Brace to crouch and cup your hands; a teammate who jumps while standing on
    /// or right next to you jumps much higher (boostJumpHeight).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class ElfMotor : MonoBehaviour
    {
        [SerializeField] ElfTuning tuning;
        [SerializeField] ElfInput input;
        [SerializeField, Tooltip("Optional. Found automatically if left empty.")]
        ElfCameraRig cameraRig;
        [SerializeField, Tooltip("Fall below this height and you respawn.")]
        float killY = -15f;

        Rigidbody body;
        CapsuleCollider capsule;
        ElfGrabber grabber;
        ElfNetwork net;
        NetworkTransform netTransform;
        readonly RaycastHit[] hits = new RaycastHit[8];
        readonly Collider[] boostOverlap = new Collider[16];

        float lastGroundedTime = float.NegativeInfinity;
        float lastJumpPressTime = float.NegativeInfinity;
        float ignoreGroundUntil;
        Vector3 spawnPosition;
        Quaternion spawnRotation;

        public bool IsGrounded { get; private set; }
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        /// <summary>1 = normal grip, near 0 = ice.</summary>
        public float Traction { get; private set; } = 1f;
        /// <summary>Set by ElfGrabber while carrying something heavy.</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        public Rigidbody Body => body;
        public ElfTuning Tuning => tuning;
        public ElfCameraRig CameraRig => cameraRig;
        /// <summary>A bracing teammate is close enough to jump off (null if not).</summary>
        public ElfNetwork Booster { get; private set; }
        /// <summary>True while you can jump off a bracing teammate (or the dev-tools dummy).</summary>
        public bool HasBooster => Booster != null || dummyBooster != null;
        public string BoosterName => Booster != null ? Booster.DisplayName : dummyBooster != null ? "the practice dummy" : "";
        DummyBracer dummyBooster;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            grabber = GetComponent<ElfGrabber>();
            net = GetComponent<ElfNetwork>();
            netTransform = GetComponent<NetworkTransform>();
            if (input == null) input = GetComponent<ElfInput>();

            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // Speculative works for kinematic bodies too (other players' elves are kinematic on your screen).
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
        }

        /// <summary>Point the scene's camera at this elf. Called for your own elf when it spawns.</summary>
        public void BindCamera(ElfCameraRig rig)
        {
            cameraRig = rig;
            if (cameraRig != null) cameraRig.Bind(transform, input);
        }

        void Start()
        {
            if (tuning == null)
            {
                Debug.LogWarning("[Evil Santa] ElfMotor has no ElfTuning asset; using defaults.", this);
                tuning = ScriptableObject.CreateInstance<ElfTuning>();
            }
        }

        void FixedUpdate()
        {
            float now = Time.time;
            float dt = Time.fixedDeltaTime;
            ElfCommand cmd = input.Command;

            if (input.ConsumeRespawn() || body.position.y < killY) { Respawn(); return; }
            if (input.ConsumeJump()) lastJumpPressTime = now;

            ProbeGround(now);
            if (IsGrounded) lastGroundedTime = now;

            // --- Co-op boost: brace (stand still, hands cupped) or look for a bracing friend ---
            bool bracing = cmd.BraceHeld && IsGrounded && (grabber == null || grabber.Held == null);
            if (net != null) net.SetBracing(bracing);
            dummyBooster = null;
            Booster = bracing ? null : FindBooster(out dummyBooster);
            if (bracing) lastJumpPressTime = float.NegativeInfinity;

            // --- Horizontal movement, relative to the camera heading ---
            float yaw = cameraRig != null ? cameraRig.Yaw : transform.eulerAngles.y;
            Vector2 move = bracing ? Vector2.zero : cmd.Move;
            Vector3 wish = Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y);
            bool hasInput = wish.sqrMagnitude > 0.0025f;

            float speed = (cmd.Sprint ? tuning.sprintSpeed : tuning.walkSpeed) * SpeedMultiplier;
            Vector3 velocity = body.linearVelocity;
            Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);

            float accel = IsGrounded
                ? (hasInput ? tuning.groundAcceleration : tuning.groundDeceleration) * Traction
                : tuning.airAcceleration;
            Vector3 newPlanar = Vector3.MoveTowards(planar, wish * speed, accel * dt);
            body.AddForce(newPlanar - planar, ForceMode.VelocityChange);

            // Stand still on ramps instead of sliding down (but still slide on ice).
            if (IsGrounded && !hasInput)
            {
                Vector3 slopeGravity = Vector3.ProjectOnPlane(Physics.gravity, GroundNormal);
                body.AddForce(-slopeGravity * Traction, ForceMode.Acceleration);
            }

            // --- Jump (buffered + coyote time) ---
            bool jumpBuffered = now - lastJumpPressTime <= tuning.jumpBuffer;
            bool canJump = now - lastGroundedTime <= tuning.coyoteTime;
            if (jumpBuffered && canJump)
            {
                bool booster = IsGrounded && HasBooster;
                float height = booster ? tuning.boostJumpHeight : tuning.jumpHeight;
                float jumpVelocity = Mathf.Sqrt(2f * -Physics.gravity.y * height);
                body.AddForce(Vector3.up * (jumpVelocity - body.linearVelocity.y), ForceMode.VelocityChange);
                if (booster)
                {
                    Vector3 forward = cameraRig != null ? cameraRig.FlatForward : transform.forward;
                    body.AddForce(forward * tuning.boostForwardSpeed, ForceMode.VelocityChange);
                    EvilSanta.Level.ProceduralSfx.Play(EvilSanta.Level.Sfx.Rustle, body.position, 0.7f, 0.8f);
                }
                lastJumpPressTime = float.NegativeInfinity;
                lastGroundedTime = float.NegativeInfinity;
                ignoreGroundUntil = now + 0.1f;
                IsGrounded = false;
            }

            // --- Better gravity: heavier falls, short hops when jump is released ---
            float vy = body.linearVelocity.y;
            if (!IsGrounded)
            {
                if (vy < 0f)
                    body.AddForce(Physics.gravity * (tuning.fallGravityMultiplier - 1f), ForceMode.Acceleration);
                else if (vy > 0f && !cmd.JumpHeld)
                    body.AddForce(Physics.gravity * (tuning.lowJumpGravityMultiplier - 1f), ForceMode.Acceleration);
            }
            if (vy < -tuning.maxFallSpeed)
                body.AddForce(Vector3.up * (-tuning.maxFallSpeed - vy), ForceMode.VelocityChange);

            // --- Facing: first person always faces where you look; third person faces the move direction ---
            if (cameraRig != null && cameraRig.FirstPerson) FaceDirection(cameraRig.FlatForward);
            else if (hasInput) FaceDirection(wish, tuning.turnSpeed * dt);
        }

        /// <summary>Turn toward a flat direction. maxDegrees &lt; 0 snaps instantly.</summary>
        public void FaceDirection(Vector3 direction, float maxDegrees = -1f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            Quaternion goal = Quaternion.LookRotation(direction.normalized, Vector3.up);
            body.MoveRotation(maxDegrees < 0f ? goal : Quaternion.RotateTowards(body.rotation, goal, maxDegrees));
        }

        /// <summary>Where Respawn (and getting caught) puts the elf from now on. Used by checkpoints.</summary>
        public void SetSpawnPoint(Vector3 position, Quaternion rotation)
        {
            spawnPosition = position;
            spawnRotation = rotation;
        }

        public void Respawn()
        {
            if (grabber != null) grabber.Release();
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            // Teleport (not slide) on everyone else's screen too.
            if (netTransform != null && netTransform.IsSpawned && netTransform.CanCommitToTransform)
                netTransform.Teleport(spawnPosition, spawnRotation, transform.localScale);
        }

        void Update()
        {
            // Boost hints for your own elf.
            if (net == null || !net.IsSpawned) return;
            string jump = input.UsingGamepad ? "[A]" : "[Space]";
            string brace = input.UsingGamepad ? "[B]" : "[C]";
            if (net.IsBracing) LevelHud.SetHint("Bracing. A teammate can jump off your hands. Let go to stand up.");
            else if (HasBooster) LevelHud.SetHint($"{jump}  Jump off {BoosterName}'s hands for a boost");
            else if (IsGrounded && NearTeammate()) LevelHud.SetHint($"Hold {brace}  Brace so a teammate can jump off you");
        }

        bool NearTeammate()
        {
            ElfNetwork local = net;
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
                if (e != local && e.IsSpawned && (e.transform.position - transform.position).sqrMagnitude < 1.2f * 1.2f)
                    return true;
            return false;
        }

        /// <summary>A bracing teammate you're standing on or right next to (or the dev-tools practice dummy).</summary>
        ElfNetwork FindBooster(out DummyBracer dummy)
        {
            dummy = null;
            if (!IsGrounded || net == null) return null;
            Vector3 feet = body.position;
            int count = Physics.OverlapSphereNonAlloc(feet + Vector3.up * 0.2f, tuning.boostRadius, boostOverlap,
                                                      Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = boostOverlap[i].attachedRigidbody;
                if (rb == null || rb == body) continue;
                float up = feet.y - rb.position.y; // 0 = side by side, about 0.35 = standing on them
                if (up < -0.15f || up > 0.6f) continue;
                if (rb.TryGetComponent(out DummyBracer d)) { dummy = d; continue; } // a real teammate wins
                if (!rb.TryGetComponent(out ElfNetwork other) || !other.IsBracing) continue;
                dummy = null;
                return other;
            }
            return null;
        }

        void ProbeGround(float now)
        {
            IsGrounded = false;
            GroundNormal = Vector3.up;
            Traction = 1f;
            if (now < ignoreGroundUntil) return;

            float radius = capsule.radius * 0.9f;
            float bottomSphereY = capsule.center.y - capsule.height * 0.5f + capsule.radius;
            const float lift = 0.05f;
            Vector3 origin = body.position + Vector3.up * (bottomSphereY + lift);
            float distance = lift + (capsule.radius - radius) + tuning.groundProbeDistance;

            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, hits, distance,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Rigidbody held = grabber != null && grabber.Held != null ? grabber.Held.Body : null;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                Rigidbody hitBody = hit.collider.attachedRigidbody;
                if (hitBody == body || (held != null && hitBody == held)) continue;
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue; // started overlapping
                if (Vector3.Angle(hit.normal, Vector3.up) > tuning.maxWalkableSlope) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    IsGrounded = true;
                    GroundNormal = hit.normal;
                    Traction = hit.collider.TryGetComponent(out SurfaceProperties surface) ? surface.Traction : 1f;
                }
            }
        }
    }
}
