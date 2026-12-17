using EvilSanta.Player;
using EvilSanta.UI;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Finds the nearest Interactable in front of the elf, shows its prompt on the HUD,
    /// and uses it on Interact (E / Y). Hold-to-use interactables fill a progress bar.
    /// While a document is open, Interact puts it down instead.
    /// </summary>
    [RequireComponent(typeof(ElfInput))]
    public class ElfInteractor : MonoBehaviour
    {
        [SerializeField, Tooltip("How far in front of the elf things can be used (m).")]
        float reach = 0.7f;
        [SerializeField, Tooltip("Height of the search centre above the feet (m).")]
        float searchHeight = 0.3f;

        ElfInput input;
        readonly Collider[] overlap = new Collider[24];
        Interactable focus;
        float holdTime;

        public ElfInventory Inventory { get; private set; }
        public ElfMotor Motor { get; private set; }
        public bool UsingGamepad => input != null && input.UsingGamepad;

        void Awake()
        {
            input = GetComponent<ElfInput>();
            Motor = GetComponent<ElfMotor>();
            Inventory = GetComponent<ElfInventory>();
            if (Inventory == null) Inventory = gameObject.AddComponent<ElfInventory>();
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
                if (pressed && can) focus.Interact(this);
                return;
            }

            if (can && input.Command.InteractHeld)
            {
                holdTime += Time.deltaTime;
                if (holdTime >= hold)
                {
                    holdTime = 0f;
                    Interactable used = focus;
                    used.Interact(this);
                    return;
                }
            }
            else holdTime = 0f;

            LevelHud.SetPrompt(can ? $"Hold {glyph}  {focus.Prompt(this)}" : $"{glyph}  {focus.Prompt(this)}",
                               holdTime > 0f ? holdTime / hold : -1f);
        }

        Interactable FindFocus()
        {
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
    }
}
