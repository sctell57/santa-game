using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>Where each player slot (Elf 1-4) starts the level. One per level.</summary>
    public class PlayerSpawnPoints : MonoBehaviour
    {
        [SerializeField] Transform[] points = System.Array.Empty<Transform>();

        public void Configure(Transform[] points) => this.points = points;

        public static Pose Get(int slot, Transform fallback)
        {
            PlayerSpawnPoints sp = FindAnyObjectByType<PlayerSpawnPoints>();
            if (sp == null || sp.points.Length == 0)
                return new Pose(fallback.position, fallback.rotation);
            Transform t = sp.points[Mathf.Clamp(slot, 0, int.MaxValue) % sp.points.Length];
            return new Pose(t.position, t.rotation);
        }
    }
}
