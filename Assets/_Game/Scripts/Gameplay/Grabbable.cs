using EvilSanta.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace EvilSanta.Gameplay
{
    /// <summary>
    /// Anything an elf can pick up and throw: presents, crates, toys.
    /// Respawns where it started if it falls out of the world.
    ///
    /// Online: whoever owns it simulates its physics (NetworkTransform in Owner mode +
    /// NetworkRigidbody; it's kinematic on everyone else's screen). The host owns everything at
    /// the start. Bumping into it or grabbing it asks the host to hand it to you, so pushes and
    /// throws feel instant. The host remembers who's holding it so two elves can't grab the same thing.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Grabbable : NetworkBehaviour
    {
        const ulong NoOne = ulong.MaxValue;

        [SerializeField, Tooltip("Scale throw speed for this object (1 = normal).")]
        float throwMultiplier = 1f;
        [SerializeField] float heldAngularDamping = 4f;
        [SerializeField] float killY = -15f;

        readonly NetworkVariable<ulong> heldBy = new(NoOne);
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        float normalAngularDamping;
        float nextOwnershipRequest;
        NetworkTransform netTransform;

        public Rigidbody Body { get; private set; }
        public Collider[] Colliders { get; private set; }
        /// <summary>Your elf's grabber, if your elf is holding this.</summary>
        public ElfGrabber Holder { get; private set; }
        /// <summary>Held by anyone (you or another player).</summary>
        public bool IsHeld => Holder != null || (IsSpawned && heldBy.Value != NoOne);
        /// <summary>True if this machine runs its physics (offline, or we own it).</summary>
        public bool LocallySimulated => !IsSpawned || IsOwner;
        public float ThrowMultiplier => throwMultiplier;
        /// <summary>Rough size, used to hold big things a bit further out.</summary>
        public float HoldRadius { get; private set; }

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Colliders = GetComponentsInChildren<Collider>();
            netTransform = GetComponent<NetworkTransform>();
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            normalAngularDamping = Body.angularDamping;
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            foreach (Collider c in Colliders) bounds.Encapsulate(c.bounds);
            HoldRadius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) NetworkManager.OnClientDisconnectCallback += OnClientLeft;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnClientLeft;
        }

        void OnClientLeft(ulong clientId)
        {
            if (heldBy.Value == clientId) heldBy.Value = NoOne;
        }

        public void OnGrabbed(ElfGrabber holder)
        {
            Holder = holder;
            Body.angularDamping = heldAngularDamping;
            Body.WakeUp();
            if (IsSpawned) SetHeldRpc(true);
        }

        public void OnReleased()
        {
            Holder = null;
            Body.angularDamping = normalAngularDamping;
            if (IsSpawned) SetHeldRpc(false);
        }

        /// <summary>Ask the host to let this machine simulate it (throttled).</summary>
        public void RequestOwnership()
        {
            if (!IsSpawned || IsOwner || IsHeld || Time.time < nextOwnershipRequest) return;
            nextOwnershipRequest = Time.time + 0.3f;
            RequestOwnershipRpc();
        }

        [Rpc(SendTo.Server)]
        void RequestOwnershipRpc(RpcParams rpc = default)
        {
            ulong who = rpc.Receive.SenderClientId;
            if (OwnerClientId == who) return;
            if (heldBy.Value != NoOne && heldBy.Value != who) return; // someone has it in their hands
            NetworkObject.ChangeOwnership(who);
        }

        [Rpc(SendTo.Server)]
        void SetHeldRpc(bool held, RpcParams rpc = default)
        {
            ulong who = rpc.Receive.SenderClientId;
            if (held) { if (OwnerClientId == who) heldBy.Value = who; }
            else if (heldBy.Value == who) heldBy.Value = NoOne;
        }

        public override void OnLostOwnership()
        {
            // Someone else got it (race) while we thought we had it: let go.
            if (Holder != null) Holder.Release();
        }

        void OnCollisionEnter(Collision collision)
        {
            // Your elf walked into it: ask for it, so it gets pushed instead of acting like a wall.
            if (!IsSpawned || IsOwner || IsHeld) return;
            if (ElfNetwork.IsLocalElf(collision.rigidbody, out _)) RequestOwnership();
        }

        void FixedUpdate()
        {
            if (!LocallySimulated || Body.position.y >= killY) return;
            if (Holder != null) Holder.Release();
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Vector3 p = spawnPosition + Vector3.up * 0.5f;
            Body.position = p;
            Body.rotation = spawnRotation;
            if (netTransform != null && netTransform.IsSpawned && netTransform.CanCommitToTransform)
                netTransform.Teleport(p, spawnRotation, transform.localScale);
        }
    }
}
