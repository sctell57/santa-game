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

        /// <summary>Every slot's start pose (empty if the level has none).</summary>
        public static Pose[] All()
        {
            PlayerSpawnPoints sp = FindAnyObjectByType<PlayerSpawnPoints>();
            if (sp == null) return System.Array.Empty<Pose>();
            var poses = new Pose[sp.points.Length];
            for (int i = 0; i < poses.Length; i++) poses[i] = new Pose(sp.points[i].position, sp.points[i].rotation);
            return poses;
        }
    }
}
