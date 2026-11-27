#if PHOTON_UNITY_NETWORKING
using System;
using Photon.Pun;
using UnityEngine;

namespace Filler.Network
{
    public enum NoiseKind : byte { Voice = 0, Movement = 1, Object = 2 }

    public struct Noise
    {
        public Vector3 position;
        public float radius;   // how far away (m) the Filler can hear it
        public NoiseKind kind;
        public int actor;      // who made it (-1 = world)
    }

    /// <summary>
    /// Anything that makes a sound the Filler can hear calls Emit. The monster AI runs on the master
    /// client, so noises from other players are forwarded to the master over RPC.
    /// </summary>
    public static class NoiseSystem
    {
        /// <summary>Fires on the master client only.</summary>
        public static event Action<Noise> Heard;

        public static void Emit(Vector3 position, float radius, NoiseKind kind)
        {
            int actor = PhotonNetwork.LocalPlayer != null ? PhotonNetwork.LocalPlayer.ActorNumber : -1;
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient)
                Raise(new Noise { position = position, radius = radius, kind = kind, actor = actor });
            else if (NoiseRelay.Instance)
                NoiseRelay.Instance.Send(position, radius, kind);
        }

        internal static void Raise(Noise n) => Heard?.Invoke(n);
    }
}
#endif
