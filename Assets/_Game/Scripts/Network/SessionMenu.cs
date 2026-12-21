using System;
using System.Collections;
using EvilSanta.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EvilSanta.Net
{
    /// <summary>
    /// Throwaway host/join screen (IMGUI, mouse and keyboard) shown until you're in a game.
    ///   Online (Unity Relay): Host shows a 6-letter join code; friends type it and Join.
    ///   Local testing: Host LAN / Join LAN on 127.0.0.1, no Unity account or internet needed.
    ///     Use this with Multiplayer Play Mode (Window > Multiplayer > Multiplayer Play Mode) to run
    ///     2-4 players on one PC.
    /// While playing, a small box top right shows the code and player count. Press Esc to free the
    /// mouse and click Leave. Leaving, or the host quitting, reloads the level back to this menu.
    /// 2 to 4 players; a 5th is turned away.
    /// </summary>
    public class SessionMenu : MonoBehaviour
    {
        [SerializeField] ushort lanPort = 7777;

        static string lastMessage = "";

        string joinCode = "";
        string lanAddress = "127.0.0.1";
        string status = "";
        string hostedCode;
        bool busy;
        bool restarting;
        NetworkManager nm;
        GUIStyle title, label, button, field, small;

        void Start()
        {
            nm = NetworkManager.Singleton;
            if (nm == null)
            {
                status = "No NetworkManager in the scene. Rebuild the level (Evil Santa > 2).";
                return;
            }
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientStopped += OnClientStopped;
            status = lastMessage;
            lastMessage = "";
        }

        void OnDestroy()
        {
            if (nm == null) return;
            nm.OnClientConnectedCallback -= OnClientConnected;
            nm.OnClientStopped -= OnClientStopped;
        }

        bool InGame => nm != null && (nm.IsClient || nm.IsServer);

        void Update()
        {
            if (!InGame && !restarting)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        // ------------------------------------------------------------ connection events

        void OnClientConnected(ulong clientId)
        {
            if (!nm.IsServer) return;
            if (nm.ConnectedClientsIds.Count > ElfNetwork.MaxPlayers)
                nm.DisconnectClient(clientId, $"This game is full ({ElfNetwork.MaxPlayers} elves max).");
        }

        void OnClientStopped(bool wasHost)
        {
            if (restarting) return;
            string reason = nm != null ? nm.DisconnectReason : "";
            if (string.IsNullOrEmpty(lastMessage))
                lastMessage = !string.IsNullOrEmpty(reason) ? reason : wasHost ? "You stopped hosting." : "Disconnected from the host.";
            StartCoroutine(Restart());
        }

        /// <summary>Back to a fresh copy of the level, so doors, toys and the guard reset.</summary>
        IEnumerator Restart()
        {
            restarting = true;
            yield return null;
            if (nm != null) Destroy(nm.gameObject); // the new scene brings its own
            yield return null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ------------------------------------------------------------ actions

        async void HostOnline()
        {
            IOnlineSessions online = OnlineSessions.Provider;
            if (online == null) { status = NoServicesMessage; return; }
            busy = true;
            status = "Creating an online game...";
            try
            {
                hostedCode = await online.HostAsync(ElfNetwork.MaxPlayers);
                status = "";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                status = "Couldn't host online: " + e.Message + "\n" + SetupHint;
            }
            busy = false;
        }

        async void JoinOnline()
        {
            IOnlineSessions online = OnlineSessions.Provider;
            if (online == null) { status = NoServicesMessage; return; }
            string code = joinCode.Trim().ToUpperInvariant();
            if (code.Length == 0) { status = "Type the host's join code first."; return; }
            busy = true;
            status = $"Joining {code}...";
            try
            {
                await online.JoinAsync(code);
                hostedCode = code;
                status = "";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                status = "Couldn't join: " + e.Message;
            }
            busy = false;
        }

        void HostLan()
        {
            if (!Transport(out UnityTransport utp)) return;
            utp.SetConnectionData("127.0.0.1", lanPort, "0.0.0.0");
            hostedCode = null;
            status = nm.StartHost() ? "" : $"Couldn't host. Is port {lanPort} already in use?";
        }

        void JoinLan()
        {
            if (!Transport(out UnityTransport utp)) return;
            utp.SetConnectionData(lanAddress.Trim(), lanPort);
            hostedCode = null;
            status = nm.StartClient() ? $"Connecting to {lanAddress}..." : "Couldn't start the client.";
        }

        bool Transport(out UnityTransport utp)
        {
            utp = nm != null ? nm.NetworkConfig.NetworkTransport as UnityTransport : null;
            if (utp == null) status = "The NetworkManager has no Unity Transport. Rebuild the level.";
            return utp != null;
        }

        async void Leave()
        {
            lastMessage = "You left the game.";
            IOnlineSessions online = OnlineSessions.Provider;
            if (online != null && online.InSession)
            {
                try { await online.LeaveAsync(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (nm != null && (nm.IsClient || nm.IsServer)) nm.Shutdown();
        }

        const string NoServicesMessage =
            "Online play needs the Multiplayer Services package. Run Evil Santa > 1. Install Packages. LAN works without it.";
        const string SetupHint =
            "Online play needs this project linked to Unity Cloud (Edit > Project Settings > Services) " +
            "with Relay turned on in the Unity Cloud dashboard. LAN works without it.";

        // ------------------------------------------------------------ drawing

        void OnGUI()
        {
            if (nm == null && string.IsNullOrEmpty(status)) return;
            EnsureStyles();
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;

            if (restarting) return;
            if (InGame) DrawInGameBox(w);
            else DrawMenu(w);
        }

        void DrawInGameBox(float w)
        {
            string code0 = string.IsNullOrEmpty(hostedCode) ? "LAN game" : $"Join code:  {hostedCode}";
            float bw = Mathf.Max(360f, label.CalcSize(new GUIContent(code0)).x + 32f);
            var r = new Rect(w - bw - 20, 20, bw, 150);
            GUI.Box(r, GUIContent.none);
            string mode = nm.IsHost ? "Hosting" : "Connected";
            int players = nm.IsServer ? nm.ConnectedClientsIds.Count : FindObjectsByType<ElfNetwork>(FindObjectsSortMode.None).Length;
            string code = string.IsNullOrEmpty(hostedCode) ? "LAN game" : $"Join code:  {hostedCode}";
            GUI.Label(new Rect(r.x + 16, r.y + 10, r.width - 32, 36), code, label);
            GUI.Label(new Rect(r.x + 16, r.y + 46, r.width - 32, 30), $"{mode} · {players} of {ElfNetwork.MaxPlayers} elves", small);
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (GUI.Button(new Rect(r.x + 16, r.y + 86, 140, 46), "Leave", button)) Leave();
            }
            else GUI.Label(new Rect(r.x + 16, r.y + 90, r.width - 32, 40), "Esc frees the mouse", small);
        }

        void DrawMenu(float w)
        {
            const float pw = 760f;
            float statusH = string.IsNullOrEmpty(status) ? 0f : small.CalcHeight(new GUIContent(status), pw - 80f);
            var r = new Rect(w * 0.5f - pw * 0.5f, 140, pw, Mathf.Max(800f, 560f + statusH));
            GUI.Box(r, GUIContent.none);
            float x = r.x + 40, y = r.y + 30, cw = pw - 80;

            GUI.Label(new Rect(x, y, cw, 60), "ELF JAIL  ·  2 to 4 elves", title);
            y += 80;

            GUI.enabled = !busy;
            GUI.Label(new Rect(x, y, cw, 34), "Online (Unity Relay)", label);
            y += 44;
            if (GUI.Button(new Rect(x, y, cw, 56), "Host online game", button)) HostOnline();
            y += 72;
            GUI.Label(new Rect(x, y + 10, 140, 34), "Join code", small);
            joinCode = GUI.TextField(new Rect(x + 140, y, 260, 56), joinCode, 12, field);
            if (GUI.Button(new Rect(x + 420, y, cw - 420, 56), "Join online game", button)) JoinOnline();
            y += 96;

            GUI.Label(new Rect(x, y, cw, 34), "Local testing (same PC or network)", label);
            y += 44;
            if (GUI.Button(new Rect(x, y, cw, 56), "Host LAN", button)) HostLan();
            y += 72;
            GUI.Label(new Rect(x, y + 10, 140, 34), "Address", small);
            lanAddress = GUI.TextField(new Rect(x + 140, y, 260, 56), lanAddress, 40, field);
            if (GUI.Button(new Rect(x + 420, y, cw - 420, 56), "Join LAN", button)) JoinLan();
            y += 90;
            GUI.enabled = true;

            // Status/error text can be long: let it take the room it needs and grow the box to match.
            float sh = string.IsNullOrEmpty(status) ? 0f : small.CalcHeight(new GUIContent(status), cw);
            GUI.Label(new Rect(x, y, cw, sh), status, small);
        }

        void EnsureStyles()
        {
            if (title != null) return;
            var cream = new Color(0.95f, 0.9f, 0.81f);
            title = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.71f, 0.35f); // Candlelight
            label = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            label.normal.textColor = cream;
            small = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
            small.normal.textColor = cream;
            button = new GUIStyle(GUI.skin.button) { fontSize = 26 };
            field = new GUIStyle(GUI.skin.textField) { fontSize = 28, alignment = TextAnchor.MiddleLeft };
        }
    }
}
