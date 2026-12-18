using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Finds the Interactable you're looking at (first person: a short ray from your eyes;
    /// third person: the nearest one in front of the elf), shows its prompt on the HUD,
    /// and uses it on Interact (E / Y). Hold-to-use interactables fill a progress bar.
    /// While a document is open, Interact puts it down instead.
    /// Only runs for your own elf. Using something asks the host (see Interactable).
    /// </summary>
    [RequireComponent(typeof(ElfInput))]
    public class ElfInteractor : MonoBehaviour
    {
        [SerializeField, Tooltip("How far in front of the elf things can be used (m).")]
        float reach = 0.7f;
        [SerializeField, Tooltip("Height of the search centre above the feet (m).")]
        float searchHeight = 0.3f;
        [SerializeField, Tooltip("First person: how far from your eyes you can use things (m).")]
        float lookReach = 1.1f;
        [SerializeField, Tooltip("First person: thickness of the look ray, so small things are easy to hit (m).")]
        float lookRadius = 0.08f;

        readonly RaycastHit[] lookHits = new RaycastHit[16];

        ElfInput input;
        readonly Collider[] overlap = new Collider[24];
        Interactable focus;
        float holdTime;

        public ElfMotor Motor { get; private set; }
        public ElfNetwork Net { get; private set; }
        public bool UsingGamepad => input != null && input.UsingGamepad;

        void Awake()
        {
            input = GetComponent<ElfInput>();
            Motor = GetComponent<ElfMotor>();
            Net = GetComponent<ElfNetwork>();
        }

        void Update()
        {
            bool pressed = input.ConsumeInteract();

            if (LevelHud.IsDocumentOpen)
            {
                if (pressed) LevelHud.CloseDocument();
                return;
            }

            Interactable next = FindFocus();
            if (next != focus) { focus = next; holdTime = 0f; }
            if (focus == null) return;

            string glyph = UsingGamepad ? "[Y]" : "[E]";
            bool can = focus.CanInteract(this);
            float hold = focus.HoldDuration;

            if (pressed && !can)
            {
                string blocked = focus.BlockedMessage(this);
                if (!string.IsNullOrEmpty(blocked)) LevelHud.Toast(blocked);
            }

            if (hold <= 0f)
            {
                LevelHud.SetPrompt($"{glyph}  {focus.Prompt(this)}");
                if (pressed && can) Use(focus);
                return;
            }

            if (can && input.Command.InteractHeld)
            {
                holdTime += Time.deltaTime;
                if (holdTime >= hold)
                {
                    holdTime = 0f;
                    Use(focus);
                    return;
                }
            }
            else holdTime = 0f;

            LevelHud.SetPrompt(can ? $"Hold {glyph}  {focus.Prompt(this)}" : $"{glyph}  {focus.Prompt(this)}",
                               holdTime > 0f ? holdTime / hold : -1f);
        }

        void Use(Interactable it)
        {
            if (it.RunsLocally || !it.IsSpawned || Net == null) it.Interact(this);
            else Net.RequestInteract(it);
        }

        Interactable FindFocus()
        {
            ElfCameraRig rig = Motor != null ? Motor.CameraRig : null;
            if (rig != null && rig.FirstPerson) return FindLookedAt(rig.transform.position, rig.LookForward);

            Vector3 forward = transform.forward;
            Vector3 center = transform.position + Vector3.up * searchHeight + forward * (reach * 0.5f);
            int count = Physics.OverlapSphereNonAlloc(center, reach, overlap, Physics.DefaultRaycastLayers,
                                                      QueryTriggerInteraction.Collide);
            Interactable best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Interactable it = overlap[i].GetComponentInParent<Interactable>();
                if (it == null || !it.isActiveAndEnabled || !it.IsAvailable) continue;

                Vector3 closest = overlap[i].ClosestPoint(transform.position + Vector3.up * searchHeight);
                Vector3 to = closest - transform.position;
                to.y = 0f;
                float facing = to.sqrMagnitude > 0.0001f ? Vector3.Dot(forward, to.normalized) : 1f;
                if (facing < -0.1f) continue; // behind us
                float score = to.magnitude - facing * 0.3f;
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        /// <summary>Nearest Interactable along the look ray. Solid things block it; unrelated triggers don't.</summary>
        Interactable FindLookedAt(Vector3 eye, Vector3 dir)
        {
            int count = Physics.SphereCastNonAlloc(eye, lookRadius, dir, lookHits, lookReach, Physics.DefaultRaycastLayers,
                                                   QueryTriggerInteraction.Collide);
            System.Array.Sort(lookHits, 0, count, HitDistance.Instance);
            Rigidbody own = Motor != null ? Motor.Body : null;
            for (int i = 0; i < count; i++)
            {
                Collider c = lookHits[i].collider;
                if (c == null || (own != null && c.attachedRigidbody == own)) continue;
                if (lookHits[i].distance <= 0f && lookHits[i].point == Vector3.zero) continue; // started inside it
                Interactable it = c.GetComponentInParent<Interactable>();
                if (it != null && it.isActiveAndEnabled && it.IsAvailable) return it;
                if (!c.isTrigger && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic)) return null; // wall, furniture
            }
            return null;
        }

        sealed class HitDistance : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistance Instance = new();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
