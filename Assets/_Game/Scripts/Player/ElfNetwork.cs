using EvilSanta.Level;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>
    /// The networked side of one player's elf. Every player has one elf, spawned by the
    /// NetworkManager when they join (the Elf prefab is the player prefab).
    ///
    /// Your own elf (IsOwner): input, movement, grabbing and interacting run here on your machine
    /// (owner-authoritative movement, so it feels instant), and a NetworkTransform in Owner mode
    /// sends your position to everyone. Other players' elves on your screen are just puppets.
    ///
    /// Also holds the small bits of per-elf state everyone needs to see: player slot (Elf 1-4,
    /// hat colour, spawn spot), bracing for a boost, and the flashlight.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(ElfMotor))]
    public class ElfNetwork : NetworkBehaviour
    {
        public const int MaxPlayers = 4;

        /// <summary>Hat-tip colours per slot, so you can tell elves apart in the dark: teal, gold, red, violet.</summary>
        public static readonly Color[] SlotColors =
        {
            new Color(0.094f, 0.78f, 0.722f), // Elf Teal #18C7B8
            new Color(1f, 0.71f, 0.122f),     // Present Gold #FFB51F
            new Color(0.91f, 0.263f, 0.294f), // Present Red #E8434B
            new Color(0.62f, 0.45f, 0.95f),   // Violet
        };

        /// <summary>The elf this player controls (null until you've joined).</summary>
        public static ElfNetwork Local { get; private set; }

        readonly NetworkVariable<int> slot = new(-1);
        readonly NetworkVariable<bool> hasFlashlight = new();
        readonly NetworkVariable<bool> jailed = new();
        readonly NetworkVariable<bool> bracing = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> flashlightOn = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> lookPitch = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        ElfInput input;
        ElfGrabber grabber;
        ElfInteractor interactor;
        ElfFlashlight flashlight;
        CapsuleCollider capsule;
        Transform visual;
        float standHeight;
        float nextPitchSend;
        GUIStyle tagStyle;

        public ElfMotor Motor { get; private set; }
        public int Slot => slot.Value;
        public string DisplayName => slot.Value >= 0 ? $"Elf {slot.Value + 1}" : "Elf";
        public Color SlotColor => SlotColors[Mathf.Clamp(slot.Value, 0, SlotColors.Length - 1)];
        public bool IsBracing => bracing.Value;
        public bool HasFlashlight => hasFlashlight.Value;
        public bool FlashlightOn => flashlightOn.Value;
        public float LookPitch => lookPitch.Value;
        /// <summary>Caught and locked in the holding cell until a teammate (or a long solo lockpick) frees them.</summary>
        public bool IsJailed => jailed.Value;

        void Awake()
        {
            Motor = GetComponent<ElfMotor>();
            input = GetComponent<ElfInput>();
            grabber = GetComponent<ElfGrabber>();
            interactor = GetComponent<ElfInteractor>();
            flashlight = GetComponent<ElfFlashlight>();
            capsule = GetComponent<CapsuleCollider>();
            visual = transform.Find("Visual");
            standHeight = capsule != null ? capsule.height : 0.55f;
        }

        public override void OnNetworkSpawn()
        {
            bool mine = IsOwner;
            // Only your own elf reads devices and drives physics. The prefab has these switched off.
            if (input != null) input.enabled = mine;
            if (Motor != null) Motor.enabled = mine;
            if (grabber != null) grabber.enabled = mine;
            if (interactor != null) interactor.enabled = mine;

            if (IsServer) slot.Value = FreeSlot();

            slot.OnValueChanged += OnSlotChanged;
            bracing.OnValueChanged += OnBracingChanged;
            flashlightOn.OnValueChanged += OnFlashlightChanged;
            ApplySlotColor();
            ApplyBracing(bracing.Value);
            if (flashlight != null) flashlight.SetBeam(flashlightOn.Value);

            if (mine)
            {
                Local = this;
                Motor.BindCamera(FindAnyObjectByType<ElfCameraRig>());
                if (slot.Value >= 0) PlaceAtSpawn();
            }
            gameObject.name = $"{DisplayName}{(mine ? " (you)" : "")}";
        }

        public override void OnNetworkDespawn()
        {
            slot.OnValueChanged -= OnSlotChanged;
            bracing.OnValueChanged -= OnBracingChanged;
            flashlightOn.OnValueChanged -= OnFlashlightChanged;
            if (Local == this) Local = null;
        }

        /// <summary>Lowest slot (0-3) no other elf is using.</summary>
        int FreeSlot()
        {
            ElfNetwork[] all = FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None);
            for (int s = 0; s < MaxPlayers; s++)
            {
                bool used = false;
                foreach (ElfNetwork e in all)
                    if (e != this && e.IsSpawned && e.slot.Value == s) { used = true; break; }
                if (!used) return s;
            }
            return (int)(OwnerClientId % MaxPlayers);
        }

        void OnSlotChanged(int previous, int current)
        {
            ApplySlotColor();
            gameObject.name = $"{DisplayName}{(IsOwner ? " (you)" : "")}";
            if (IsOwner && previous < 0 && current >= 0) PlaceAtSpawn();
        }

        void PlaceAtSpawn()
        {
            Pose p = PlayerSpawnPoints.Get(slot.Value, transform);
            Motor.SetSpawnPoint(p.position, p.rotation);
            Motor.Respawn();
            Motor.BindCamera(Motor.CameraRig); // re-aim the camera at the new facing
        }

        void ApplySlotColor()
        {
            if (slot.Value < 0 || visual == null) return;
            Transform tip = visual.Find("HatTip");
            if (tip == null || !tip.TryGetComponent(out Renderer r)) return;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", SlotColor);
            block.SetColor("_EmissionColor", SlotColor * 2f);
            r.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------ boost (bracing)

        /// <summary>Owner only: crouch and cup your hands so a teammate can jump off them.</summary>
        public void SetBracing(bool on)
        {
            if (!IsSpawned || !IsOwner || bracing.Value == on) return;
            bracing.Value = on;
        }

        void OnBracingChanged(bool _, bool on) => ApplyBracing(on);

        /// <summary>Squash the elf (collider and body) while bracing, on every screen.</summary>
        void ApplyBracing(bool on)
        {
            if (capsule != null)
            {
                capsule.height = on ? standHeight * 0.62f : standHeight;
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            }
            if (visual != null) visual.localScale = on ? new Vector3(1.12f, 0.62f, 1.12f) : Vector3.one;
        }

        // ------------------------------------------------------------ flashlight

        /// <summary>Host only.</summary>
        public void GiveFlashlight()
        {
            if (IsServer) hasFlashlight.Value = true;
        }

        /// <summary>Owner only.</summary>
        public void SetFlashlight(bool on)
        {
            if (IsSpawned && IsOwner && hasFlashlight.Value) flashlightOn.Value = on;
        }

        void OnFlashlightChanged(bool _, bool on)
        {
            if (flashlight != null) flashlight.SetBeam(on);
        }

        void LateUpdate()
        {
            // Send where you're looking (a few times a second) so other players see your flashlight aim.
            if (!IsSpawned || !IsOwner || Motor.CameraRig == null || Time.time < nextPitchSend) return;
            float pitch = Motor.CameraRig.Pitch;
            if (Mathf.Abs(pitch - lookPitch.Value) < 2f) return;
            lookPitch.Value = pitch;
            nextPitchSend = Time.time + 0.1f;
        }

        // ------------------------------------------------------------ host requests and events

        /// <summary>Owner: ask the host to use something (it checks, then runs it).</summary>
        public void RequestInteract(Interactable target) => InteractRpc(target);

        [Rpc(SendTo.Server)]
        void InteractRpc(NetworkBehaviourReference target, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!target.TryGet(out Interactable it) || it == null || interactor == null) return;
            if (!it.IsAvailable || !it.CanInteract(interactor)) return;
            // Loose sanity check: you have to be roughly next to it.
            if ((it.transform.position - transform.position).sqrMagnitude > 3f * 3f) return;
            it.Interact(interactor);
        }

        /// <summary>
        /// Host only: the guard got this elf. With a JailSystem in the level they wake up in the holding
        /// cell and the team has to come and free them; without one, back to their last checkpoint.
        /// </summary>
        public void Catch()
        {
            if (!IsServer || jailed.Value) return;
            if (JailSystem.Instance != null && JailSystem.Instance.IsSpawned)
            {
                JailSystem.Instance.SendToJail(this);
                return;
            }
            CaughtRpc();
            LevelNet.ToastAll($"The guard caught {DisplayName}!", 2.5f);
        }

        [Rpc(SendTo.Owner)]
        void CaughtRpc()
        {
            LevelHud.Banner("CAUGHT!\nThe guard drags you back by the collar.", 2.5f);
            SetBracing(false);
            Motor.Respawn();
        }

        /// <summary>Host only. Use JailSystem rather than calling this directly.</summary>
        public void SetJailed(bool value)
        {
            if (IsServer) jailed.Value = value;
        }

        /// <summary>
        /// Host only: tell this elf's player to use a new respawn spot, and optionally go there now
        /// (teleport). Banner and fade are optional. Movement is owner-authoritative, so the owner moves.
        /// </summary>
        public void SendToSpot(Vector3 position, Quaternion rotation, bool teleport, string banner = "", float fadeSeconds = 0f)
        {
            if (IsServer) SpotRpc(position, rotation, teleport, banner ?? "", fadeSeconds);
        }

        [Rpc(SendTo.Owner)]
        void SpotRpc(Vector3 position, Quaternion rotation, bool teleport, string banner, float fadeSeconds)
        {
            Motor.SetSpawnPoint(position, rotation);
            if (teleport)
            {
                SetBracing(false);
                Motor.Respawn();
                Motor.BindCamera(Motor.CameraRig); // face the new way
            }
            if (fadeSeconds > 0f) LevelHud.FadeFromBlack(fadeSeconds);
            if (!string.IsNullOrEmpty(banner)) LevelHud.Banner(banner, 3.5f);
        }

        /// <summary>Host only: a toast just for this elf's player.</summary>
        public void ToastOwner(string text, float seconds = 3f)
        {
            if (IsServer) ToastOwnerRpc(text, seconds);
        }

        [Rpc(SendTo.Owner)]
        void ToastOwnerRpc(string text, float seconds) => LevelHud.Toast(text, seconds);

        // ------------------------------------------------------------ helpers

        /// <summary>True if this rigidbody is the elf controlled on this machine.</summary>
        public static bool IsLocalElf(Rigidbody rb, out ElfNetwork elf)
        {
            elf = null;
            return rb != null && rb.TryGetComponent(out elf) && elf.IsSpawned && elf.IsOwner;
        }

        /// <summary>"Elf 2" for a client id (host side).</summary>
        public static string NameOf(ulong clientId)
        {
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
                if (e.IsSpawned && e.OwnerClientId == clientId) return e.DisplayName;
            return "An elf";
        }

        // Name tag over other players' elves, in their hat colour. Throwaway IMGUI like the rest of the HUD.
        void OnGUI()
        {
            if (!IsSpawned || IsOwner || slot.Value < 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 head = transform.position + Vector3.up * 0.75f;
            Vector3 sp = cam.WorldToScreenPoint(head);
            if (sp.z <= 0f || sp.z > 10f) return;
            tagStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            tagStyle.fontSize = Mathf.RoundToInt(Screen.height / 1080f * 20f);
            Color c = SlotColor;
            c.a = Mathf.Clamp01(1.2f - sp.z / 10f);
            tagStyle.normal.textColor = c;
            string label = IsJailed ? $"{DisplayName}  (jailed)" : IsBracing ? $"{DisplayName}  (boost!)" : DisplayName;
            Vector2 size = tagStyle.CalcSize(new GUIContent(label));
            GUI.Label(new Rect(sp.x - size.x * 0.5f, Screen.height - sp.y - size.y * 0.5f, size.x, size.y), label, tagStyle);
        }
    }
}
