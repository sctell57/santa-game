using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// What one elf is carrying in their pockets (not in their hands: that's ElfGrabber).
    /// Placeholder for the prototype: local only, by item id. In Week 2 the host owns this.
    /// </summary>
    public class ElfInventory : MonoBehaviour
    {
        readonly Dictionary<string, int> counts = new();
        readonly Dictionary<string, string> names = new();
        readonly List<string> order = new();

        public event Action Changed;

        public int Count(string id) => !string.IsNullOrEmpty(id) && counts.TryGetValue(id, out int n) ? n : 0;

        public bool Has(string id, int amount = 1) => Count(id) >= amount;

        public void Add(string id, string displayName, int amount = 1)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return;
            if (!counts.ContainsKey(id)) { counts[id] = 0; order.Add(id); }
            counts[id] += amount;
            if (!string.IsNullOrEmpty(displayName)) names[id] = displayName;
            Changed?.Invoke();
        }

        public bool Remove(string id, int amount = 1)
        {
            if (Count(id) < amount) return false;
            counts[id] -= amount;
            if (counts[id] == 0) { counts.Remove(id); order.Remove(id); }
            Changed?.Invoke();
            return true;
        }

        /// <summary>"Lockpick parts x2 · Key" for the HUD. Empty string when the pockets are empty.</summary>
        public string Summary()
        {
            var sb = new StringBuilder();
            foreach (string id in order)
            {
                if (sb.Length > 0) sb.Append("   ·   ");
                sb.Append(names.TryGetValue(id, out string n) ? n : id);
                if (counts[id] > 1) sb.Append(" x").Append(counts[id]);
            }
            return sb.ToString();
        }
    }
}
