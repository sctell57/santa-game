using EvilSanta.Player;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EvilSanta.Level
{
    /// <summary>
    /// Playtest shortcuts. Only in the Unity editor and Development builds; a release build never shows them.
    ///   F1  Dev menu: teleport your elf, skip the jail, get caught on purpose, free the cells, and pick
    ///       where every Play starts (remembered between sessions).
    ///   F2  Practice dummy: a bracing elf at your feet (or remove it), to test the boost alone.
    /// Teleports move only your own elf. Skip jail, catch and free run on the host (asked over the network).
    /// One per level, on the Level Network object. Teleport targets are the children of "Dev Teleports".
    /// </summary>
    public class DevTools : NetworkBehaviour
    {
        const string StartPref = "EvilSanta.DevStartAt";

        [SerializeField] Transform teleports;
        [SerializeField] LockedDoor cellDoor;
        [SerializeField] LockedDoor littleDoor;
        [SerializeField] ItemPickup key;
        [SerializeField, Tooltip("Wake spots for the save that Skip jail makes.")]
        Transform skipWakeSpots;

        bool open;
        bool startApplied;
        float startAt = -1f;
        DummyBracer dummy;
        Vector2 scroll;
        GUIStyle titleStyle, buttonStyle, toggleStyle, labelStyle;

        static bool Enabled => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Used by the level builder.</summary>
        public void Configure(Transform teleports, LockedDoor cellDoor, LockedDoor littleDoor, ItemPickup key, Transform skipWakeSpots)
        {
            this.teleports = teleports;
            this.cellDoor = cellDoor;
            this.littleDoor = littleDoor;
            this.key = key;
            this.skipWakeSpots = skipWakeSpots;
        }

        /// <summary>0 = the cell (normal start); otherwise the index of a teleport target + 1.</summary>
        static int StartChoice
        {
            get => PlayerPrefs.GetInt(StartPref, 0);
            set { PlayerPrefs.SetInt(StartPref, value); PlayerPrefs.Save(); }
        }

        void Update()
        {
            if (!Enabled) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!open);
            if (kb != null && kb.f2Key.wasPressedThisFrame) ToggleDummy();
            ApplyStartChoice();
        }

        void SetOpen(bool value)
        {
            open = value;
            ElfInput.KeepCursorFree = open;
        }

        public override void OnNetworkDespawn() => ElfInput.KeepCursorFree = false;

        // ---------------------------------------------------------------- start somewhere else

        /// <summary>Once your elf has spawned: jump to the chosen start (the host skips the jail first).</summary>
        void ApplyStartChoice()
        {
            if (startApplied) return;
            ElfNetwork me = ElfNetwork.Local;
            if (me == null || me.Slot < 0) return;
            int choice = StartChoice;
            if (choice <= 0 || teleports == null || choice > teleports.childCount) { startApplied = true; return; }

            if (startAt < 0f) startAt = Time.time + 0.5f; // let the spawn and the level-start save finish first
            if (Time.time < startAt) return;
            startApplied = true;
            if (IsServer) SkipJailRpc();
            TeleportTo(teleports.GetChild(choice - 1));
        }

        // ---------------------------------------------------------------- local actions

        void TeleportTo(Transform target)
        {
            ElfNetwork me = ElfNetwork.Local;
            if (me == null || target == null) return;
            // Side by side, so four elves don't land on each other.
            Vector3 pos = target.position + target.right * ((Mathf.Max(0, me.Slot) - 1.5f) * 0.4f);
            me.Motor.SetSpawnPoint(pos, target.rotation);
            me.Motor.Respawn();
            me.Motor.BindCamera(me.Motor.CameraRig);
            LevelHud.Toast($"Dev: teleported to {target.name}.", 2f);
        }

        void ToggleDummy()
        {
            if (dummy != null)
            {
                Destroy(dummy.gameObject);
                dummy = null;
                LevelHud.Toast("Dev: practice dummy removed.", 2f);
                return;
            }
            ElfNetwork me = ElfNetwork.Local;
            if (me == null) return;
            Vector3 forward = me.Motor.CameraRig != null ? me.Motor.CameraRig.FlatForward : me.transform.forward;
            Vector3 feet = me.transform.position + forward * 0.45f;
            // Drop it onto whatever is below (floor, table).
            if (Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                feet = hit.point;
            dummy = DummyBracer.Create(feet, Quaternion.LookRotation(-forward, Vector3.up));
            LevelHud.Toast("Dev: practice dummy is bracing. Walk up to it and jump. [F2] removes it.", 4f);
        }

        // ---------------------------------------------------------------- host actions

        [Rpc(SendTo.Server)]
        void SkipJailRpc()
        {
            if (cellDoor != null) cellDoor.Open();
            if (littleDoor != null) littleDoor.Open();
            if (key != null) key.ForceTaken();
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
                if (e.IsSpawned) e.GiveFlashlight();
            if (SaveSystem.Instance != null)
                SaveSystem.Instance.Save("the dev skip", SaveSystem.PosesFrom(skipWakeSpots), announce: false);
            LevelNet.ToastAll("Dev: jail skipped. Cell and little door open, key and flashlights handed out.", 3f);
        }

        [Rpc(SendTo.Server)]
        void CatchMeRpc(RpcParams rpc = default)
        {
            foreach (ElfNetwork e in FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None))
                if (e.IsSpawned && e.OwnerClientId == rpc.Receive.SenderClientId) e.Catch();
        }

        [Rpc(SendTo.Server)]
        void FreeCellsRpc()
        {
            if (JailSystem.Instance != null) JailSystem.Instance.FreeAll(null);
        }

        // ---------------------------------------------------------------- menu

        void OnGUI()
        {
            if (!Enabled) return;
            if (!open)
            {
                var tip = new GUIContent("F1 dev menu  ·  F2 practice dummy");
                Vector2 size = GUI.skin.label.CalcSize(tip);
                GUI.Label(new Rect(Screen.width - size.x - 10f, Screen.height - size.y - 4f, size.x, size.y), tip);
                return;
            }

            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            buttonStyle ??= new GUIStyle(GUI.skin.button) { wordWrap = true };
            toggleStyle ??= new GUIStyle(GUI.skin.toggle) { wordWrap = true };
            labelStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            var panel = new Rect(20, 130, 520, 820);
            GUI.Box(panel, "");
            GUILayout.BeginArea(new Rect(panel.x + 12, panel.y + 10, panel.width - 24, panel.height - 20));
            GUILayout.Label("Dev menu  (F1 closes)", titleStyle);
            bool online = IsSpawned && ElfNetwork.Local != null;
            if (!online) GUILayout.Label("Host or join first.", labelStyle);

            GUI.enabled = online;
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Teleport (just you):", labelStyle);
            if (teleports != null)
                for (int i = 0; i < teleports.childCount; i++)
                    if (GUILayout.Button(teleports.GetChild(i).name, buttonStyle, GUILayout.MinHeight(30))) TeleportTo(teleports.GetChild(i));

            GUILayout.Space(8);
            GUILayout.Label("Level (for everyone, runs on the host):", labelStyle);
            if (GUILayout.Button("Skip the jail (open doors, give key + flashlights)", buttonStyle, GUILayout.MinHeight(30))) SkipJailRpc();
            if (GUILayout.Button("Get me caught (test the holding cell)", buttonStyle, GUILayout.MinHeight(30))) CatchMeRpc();
            if (GUILayout.Button("Free everyone in the cells", buttonStyle, GUILayout.MinHeight(30))) FreeCellsRpc();
            if (GUILayout.Button(dummy != null ? "Remove practice dummy (F2)" : "Practice dummy at my feet (F2)", buttonStyle, GUILayout.MinHeight(30))) ToggleDummy();

            GUI.enabled = true;
            GUILayout.Space(8);
            GUILayout.Label("Every Play starts at (remembered):", labelStyle);
            int choice = StartChoice;
            if (GUILayout.Toggle(choice == 0, "  The cell (normal)", toggleStyle)) choice = 0;
            if (teleports != null)
                for (int i = 0; i < teleports.childCount; i++)
                    if (GUILayout.Toggle(choice == i + 1, $"  {teleports.GetChild(i).name}  (skips the jail)", toggleStyle)) choice = i + 1;
            if (choice != StartChoice) StartChoice = choice;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
