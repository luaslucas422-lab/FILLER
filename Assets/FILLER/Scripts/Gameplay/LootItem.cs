#if PHOTON_UNITY_NETWORKING
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Filler.Audio;

namespace Filler.Gameplay
{
    /// <summary>
    /// A prize you can grab (grip) and carry to the Prize Counter for tickets. The keycard is also a LootItem.
    /// Whoever holds it owns its PhotonView and simulates it.
    /// Needs: PhotonView (Ownership = Takeover, observes this), Rigidbody, Collider on the Loot layer.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class LootItem : MonoBehaviourPun, IPunObservable
    {
        public static readonly List<LootItem> All = new();

        public string displayName = "PRIZE";
        public int tickets = 10;
        public bool isKeycard;

        public bool Deposited { get; private set; }
        public bool Held => holder != null || remoteHeld;

        Rigidbody rb;
        GrabHand holder;
        bool remoteHeld;
        Vector3 netPos, startPos;
        Quaternion netRot, startRot;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            startPos = netPos = transform.position;
            startRot = netRot = transform.rotation;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool CanGrab => !Deposited && !remoteHeld && holder == null;

        public void Grab(GrabHand hand)
        {
            holder = hand;
            // OwnershipOption.Takeover lets us claim it instantly
            if (!photonView.IsMine) photonView.TransferOwnership(PhotonNetwork.LocalPlayer);
            rb.isKinematic = true;
        }

        public void Release(Vector3 velocity)
        {
            holder = null;
            rb.isKinematic = false;
            Core.RigidbodyExt.SetVelocity(rb, velocity);
        }

        void Update()
        {
            if (holder != null)
            {
                transform.SetPositionAndRotation(holder.HoldPoint.position, holder.HoldPoint.rotation);
                return;
            }
            if (!photonView.IsMine)
            {
                rb.isKinematic = true;
                float t = 1f - Mathf.Exp(-15f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, netPos, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, netRot, t);
            }
            else if (!Deposited) rb.isKinematic = false;
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                stream.SendNext(transform.position);
                stream.SendNext(transform.rotation);
                stream.SendNext(holder != null);
            }
            else
            {
                netPos = (Vector3)stream.ReceiveNext();
                netRot = (Quaternion)stream.ReceiveNext();
                remoteHeld = (bool)stream.ReceiveNext();
                // somebody else took it from our hand
                if (holder != null && !photonView.IsMine) { holder.ForceDrop(); holder = null; }
            }
        }

        // ---------- deposit / reset ----------

        /// <summary>Called by the owner when it lands in the Prize Counter.</summary>
        public void Deposit()
        {
            if (Deposited || isKeycard) return;
            photonView.RPC(nameof(RpcDeposit), RpcTarget.All);
        }

        [PunRPC]
        void RpcDeposit()
        {
            if (Deposited) return;
            Deposited = true;
            if (holder != null) { holder.ForceDrop(); holder = null; }
            ProceduralAudio.PlayAt(ProceduralAudio.Coin(), transform.position);
            if (PhotonNetwork.IsMasterClient && Modes.RoundManager.Instance)
                Modes.RoundManager.Instance.AddToPot(tickets);
            SetVisible(false);
        }

        /// <summary>Master only: put it back at a spawn point for the next round.</summary>
        public void MasterReset(Vector3 position)
        {
            photonView.RPC(nameof(RpcReset), RpcTarget.All, position);
        }

        public void MasterResetToStart() => MasterReset(startPos);

        [PunRPC]
        void RpcReset(Vector3 position)
        {
            if (holder != null) { holder.ForceDrop(); holder = null; }
            Deposited = false;
            remoteHeld = false;
            if (PhotonNetwork.IsMasterClient && !photonView.IsMine) photonView.TransferOwnership(PhotonNetwork.MasterClient);
            transform.SetPositionAndRotation(position, startRot);
            netPos = position; netRot = startRot;
            Core.RigidbodyExt.SetVelocity(rb, Vector3.zero);
            SetVisible(true);
        }

        void SetVisible(bool v)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = v;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = v;
            rb.isKinematic = !v || !photonView.IsMine;
        }
    }
}
#endif
