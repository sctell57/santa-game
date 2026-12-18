using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace EvilSanta.Level
{
    /// <summary>
    /// The scripted beat from the level drawing: after someone puts down the criminal record, the
    /// door's bells jingle and the security guard elf walks in. Also fires if the key is taken
    /// first, so the guard always shows up before you can leave. Runs on the host.
    /// </summary>
    public class GuardEntrance : MonoBehaviour
    {
        [SerializeField] ReadableRecord record;
        [SerializeField] ItemPickup key;
        [SerializeField] LockedDoor door;
        [SerializeField] GuardElf guard;
        [SerializeField] float delay = 1.2f;
        [SerializeField, Tooltip("Seconds of jingling before the door opens.")]
        float jingleSeconds = 1.6f;
        [SerializeField, Tooltip("Seconds after the door opens before it shuts behind him.")]
        float closeAfter = 2.5f;

        bool started;

        /// <summary>Used by the level builder.</summary>
        public void Configure(ReadableRecord record, ItemPickup key, LockedDoor door, GuardElf guard)
        {
            this.record = record;
            this.key = key;
            this.door = door;
            this.guard = guard;
        }

        void OnEnable()
        {
            if (record != null) record.PutDown += Trigger;
            if (key != null) key.Taken += OnKeyTaken;
        }

        void OnDisable()
        {
            if (record != null) record.PutDown -= Trigger;
            if (key != null) key.Taken -= OnKeyTaken;
        }

        void OnKeyTaken(ElfInteractor _) => Trigger();

        public void Trigger()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (started || nm == null || !nm.IsServer) return;
            started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            if (door != null) LevelNet.SfxAll(Sfx.Jingle, door.transform.position, 1f);
            LevelNet.ToastAll("Bells jingle at the little door. Someone's coming. Hide!", 4f);
            yield return new WaitForSeconds(jingleSeconds);
            if (door != null)
            {
                LevelNet.SfxAll(Sfx.Jingle, door.transform.position, 0.8f, 0.9f);
                door.Open();
            }
            if (guard != null) guard.BeginEntrance();
            yield return new WaitForSeconds(closeAfter);
            if (door != null) door.CloseAndLock();
        }
    }
}
