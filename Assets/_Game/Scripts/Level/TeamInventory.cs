using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;

namespace EvilSanta.Level
{
    public struct TeamItem : INetworkSerializable, IEquatable<TeamItem>
    {
        public FixedString32Bytes Id;
        public FixedString64Bytes Name;
        public int Count;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Count);
        }

        public bool Equals(TeamItem other) => Id.Equals(other.Id) && Name.Equals(other.Name) && Count == other.Count;
        public override bool Equals(object obj) => obj is TeamItem other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Id, Count);
    }

    /// <summary>
    /// Shared pockets for the whole team (lockpick parts, the key). Shared so a lock never needs both
    /// parts to be found by the same elf. The host changes it; everyone can read it.
    /// Flashlights are personal and live on ElfNetwork instead.
    /// One per level, on the "Level Network" object.
    /// </summary>
    public class TeamInventory : NetworkBehaviour
    {
        static TeamInventory instance;
        NetworkList<TeamItem> items;

        public static event Action Changed;

        void Awake() => items = new NetworkList<TeamItem>();

        public override void OnNetworkSpawn()
        {
            instance = this;
            items.OnListChanged += OnListChanged;
        }

        public override void OnNetworkDespawn()
        {
            items.OnListChanged -= OnListChanged;
            if (instance == this) instance = null;
        }

        void OnListChanged(NetworkListEvent<TeamItem> e) => Changed?.Invoke();

        public static int Count(string id)
        {
            if (instance == null || !instance.IsSpawned || string.IsNullOrEmpty(id)) return 0;
            var key = new FixedString32Bytes(id);
            foreach (TeamItem item in instance.items)
                if (item.Id.Equals(key)) return item.Count;
            return 0;
        }

        public static bool Has(string id, int amount = 1) => Count(id) >= amount;

        /// <summary>Host only.</summary>
        public static void Add(string id, string displayName, int amount = 1)
        {
            if (instance == null || !instance.IsServer || string.IsNullOrEmpty(id) || amount <= 0) return;
            var key = new FixedString32Bytes(id);
            NetworkList<TeamItem> list = instance.items;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].Id.Equals(key)) continue;
                TeamItem item = list[i];
                item.Count += amount;
                list[i] = item;
                return;
            }
            list.Add(new TeamItem { Id = key, Name = new FixedString64Bytes(displayName ?? id), Count = amount });
        }

        /// <summary>Host only. False (and nothing removed) if the team doesn't have enough.</summary>
        public static bool Remove(string id, int amount = 1)
        {
            if (instance == null || !instance.IsServer || Count(id) < amount) return false;
            var key = new FixedString32Bytes(id);
            NetworkList<TeamItem> list = instance.items;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].Id.Equals(key)) continue;
                TeamItem item = list[i];
                item.Count -= amount;
                if (item.Count <= 0) list.RemoveAt(i);
                else list[i] = item;
                return true;
            }
            return false;
        }

        /// <summary>Host only: a copy of the pockets, for save points.</summary>
        public static List<TeamItem> Snapshot()
        {
            var copy = new List<TeamItem>();
            if (instance == null || !instance.IsSpawned) return copy;
            foreach (TeamItem item in instance.items) copy.Add(item);
            return copy;
        }

        /// <summary>Host only: put the pockets back to a snapshot (team wipe).</summary>
        public static void Restore(List<TeamItem> snapshot)
        {
            if (instance == null || !instance.IsServer) return;
            instance.items.Clear();
            if (snapshot == null) return;
            foreach (TeamItem item in snapshot) instance.items.Add(item);
        }

        /// <summary>"Lockpick part x2 · Key" for the HUD. Empty when the team has nothing.</summary>
        public static string Summary()
        {
            if (instance == null || !instance.IsSpawned) return "";
            var sb = new StringBuilder();
            foreach (TeamItem item in instance.items)
            {
                if (sb.Length > 0) sb.Append("   ·   ");
                sb.Append(item.Name.ToString());
                if (item.Count > 1) sb.Append(" x").Append(item.Count);
            }
            return sb.ToString();
        }
    }
}
