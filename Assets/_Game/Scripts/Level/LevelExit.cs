using System.Collections.Generic;
using EvilSanta.Player;
using EvilSanta.UI;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// Trigger volume that ends the level once every elf is through. Each player reports their own
    /// elf to the host; the host counts and shows the banner to everyone when the last one is out.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LevelExit : NetworkBehaviour
    {
        [SerializeField, TextArea] string message = "You escaped!";

        readonly HashSet<ulong> escaped = new();
        bool reported, finished;

        public void Configure(string message) => this.message = message;

        void OnTriggerEnter(Collider other)
        {
            if (reported || !ElfNetwork.IsLocalElf(other.attachedRigidbody, out _)) return;
            reported = true;
            if (IsSpawned) EscapedRpc();
            else LevelHud.Banner(message, 8f);
        }

        [Rpc(SendTo.Server)]
        void EscapedRpc(RpcParams rpc = default)
        {
            if (finished) return;
            ulong who = rpc.Receive.SenderClientId;
            if (!escaped.Add(who)) return;

            // Players who left don't hold everyone else up.
            escaped.IntersectWith(NetworkManager.ConnectedClientsIds);
            int total = NetworkManager.ConnectedClientsIds.Count;
            LevelNet.SfxAll(Sfx.Jingle, transform.position, 0.5f, 0.75f);
            if (escaped.Count >= total)
            {
                finished = true;
                LevelNet.BannerAll(message, 8f);
            }
            else
            {
                LevelNet.ToastAll($"{ElfNetwork.NameOf(who)} crawled out. {escaped.Count} of {total} elves are through the little door.", 4f);
            }
        }
    }
}
