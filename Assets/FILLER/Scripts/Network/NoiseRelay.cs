#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;

namespace Filler.Network
{
    /// <summary>Scene object with a PhotonView that forwards player noises to the master client.</summary>
    public class NoiseRelay : MonoBehaviourPun
    {
        public static NoiseRelay Instance { get; private set; }
        const float MaxRadius = 40f;

        void Awake() => Instance = this;

        public void Send(Vector3 position, float radius, NoiseKind kind)
        {
            photonView.RPC(nameof(RpcNoise), RpcTarget.MasterClient, position, Mathf.Min(radius, MaxRadius), (byte)kind);
        }

        [PunRPC]
        void RpcNoise(Vector3 position, float radius, byte kind, PhotonMessageInfo info)
        {
            if (!PhotonNetwork.IsMasterClient) return;
            NoiseSystem.Raise(new Noise
            {
                position = position,
                radius = Mathf.Min(radius, MaxRadius),
                kind = (NoiseKind)kind,
                actor = info.Sender != null ? info.Sender.ActorNumber : -1
            });
        }
    }
}
#endif
