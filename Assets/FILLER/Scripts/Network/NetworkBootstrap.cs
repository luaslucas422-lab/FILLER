#if PHOTON_UNITY_NETWORKING
using System.Collections;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Filler.Movement;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Network
{
    /// <summary>
    /// Connects to Photon PUN 2, handles public matchmaking per game mode (10 players a room)
    /// and private rooms joined with a 4-digit code.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviourPunCallbacks
    {
        public static NetworkBootstrap Instance { get; private set; }

        public string gameVersion = "0.1";
        [Tooltip("Tick to test alone in the editor without a Photon App ID.")]
        public bool offlineMode;
        public string playerPrefabName = "NetworkLemur";
        public byte maxPlayers = 10;
        public GameModeId startMode = GameModeId.LootRun;
        public Transform lobbySpawn;

        public string Status { get; private set; } = "CONNECTING...";
        public bool IsPrivate => PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.Name.StartsWith(PrivatePrefix);
        public string RoomCode => IsPrivate ? PhotonNetwork.CurrentRoom.Name.Substring(PrivatePrefix.Length) : "";

        const string PrivatePrefix = "PRIV_";

        enum Pending { None, Public, Private }
        Pending pending = Pending.Public;
        GameModeId pendingMode;
        string pendingCode;
        GameObject localAvatar;

        void Awake()
        {
            Instance = this;
            PhotonNetwork.AutomaticallySyncScene = false;
            PhotonNetwork.SendRate = 30;
            PhotonNetwork.SerializationRate = 20;
            pendingMode = startMode;
        }

        void Start()
        {
            PhotonNetwork.NickName = LocalSettings.PlayerName;
            if (offlineMode)
            {
                PhotonNetwork.OfflineMode = true; // fires OnConnectedToMaster
            }
            else
            {
                PhotonNetwork.GameVersion = gameVersion;
                PhotonNetwork.ConnectUsingSettings();
            }
        }

        // ---------- public API (wrist menu) ----------

        public void PlayPublic(GameModeId mode)
        {
            pending = Pending.Public;
            pendingMode = mode;
            Go();
        }

        public void JoinPrivate(string code, GameModeId modeIfNew)
        {
            pending = Pending.Private;
            pendingCode = code;
            pendingMode = modeIfNew;
            Go();
        }

        public string CreatePrivate(GameModeId mode)
        {
            string code = Random.Range(1000, 10000).ToString();
            JoinPrivate(code, mode);
            return code;
        }

        void Go()
        {
            if (PhotonNetwork.InRoom) { Status = "LEAVING..."; PhotonNetwork.LeaveRoom(); }
            else if (PhotonNetwork.IsConnectedAndReady) ExecutePending();
        }

        void ExecutePending()
        {
            if (PhotonNetwork.OfflineMode)
            {
                PhotonNetwork.CreateRoom("offline", MakeOptions(pendingMode, false));
                pending = Pending.None;
                return;
            }

            switch (pending)
            {
                case Pending.Public:
                    Status = "FINDING " + ModeInfo.Name(pendingMode) + "...";
                    var expected = new Hashtable { { Props.Mode, (int)pendingMode }, { Props.Private, false } };
                    PhotonNetwork.JoinRandomOrCreateRoom(expected, maxPlayers, MatchmakingMode.FillRoom, null, null, null, MakeOptions(pendingMode, false));
                    break;
                case Pending.Private:
                    Status = "JOINING " + pendingCode + "...";
                    PhotonNetwork.JoinOrCreateRoom(PrivatePrefix + pendingCode, MakeOptions(pendingMode, true), TypedLobby.Default);
                    break;
            }
            pending = Pending.None;
        }

        RoomOptions MakeOptions(GameModeId mode, bool priv) => new RoomOptions
        {
            MaxPlayers = maxPlayers,
            IsVisible = !priv,
            IsOpen = true,
            PublishUserId = true,
            CustomRoomProperties = new Hashtable
            {
                { Props.Mode, (int)mode },
                { Props.Private, priv },
                { Props.Phase, (int)RoundPhase.Waiting },
                { Props.Lantern, false },
                { Props.RoundId, 0 }
            },
            CustomRoomPropertiesForLobby = new[] { Props.Mode, Props.Private }
        };

        // ---------- callbacks ----------

        public override void OnConnectedToMaster()
        {
            Status = "CONNECTED";
            if (pending == Pending.None) { pending = Pending.Public; }
            ExecutePending();
        }

        public override void OnJoinedRoom()
        {
            Status = IsPrivate ? "ROOM " + RoomCode : ModeInfo.Name(CurrentMode) + " - PUBLIC";
            var rig = LocalRig.Instance;
            Vector3 pos = rig ? rig.head.position : Vector3.zero;
            localAvatar = PhotonNetwork.Instantiate(playerPrefabName, pos, Quaternion.identity);

            var props = new Hashtable
            {
                { Props.Caught, false }, { Props.Monster, false }, { Props.Escaped, false }, { Props.Finished, false },
                { Props.Light, false }, { Props.Hat, TicketWallet.EquippedHat }, { Props.Skin, TicketWallet.EquippedSkin }
            };
            PhotonNetwork.LocalPlayer.SetCustomProperties(props);

            if (rig && lobbySpawn) rig.Teleport(lobbySpawn);
        }

        public override void OnJoinRandomFailed(short returnCode, string message)
        {
            Status = "MATCHMAKING FAILED - RETRYING";
            StartCoroutine(RetryPublic(pendingMode));
        }

        public override void OnJoinRoomFailed(short returnCode, string message)
        {
            Status = "ROOM FULL OR CLOSED";
            StartCoroutine(RetryPublic(startMode));
        }

        IEnumerator RetryPublic(GameModeId mode)
        {
            yield return new WaitForSeconds(2f);
            if (!PhotonNetwork.InRoom) PlayPublic(mode);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            Status = "DISCONNECTED (" + cause + ")";
            if (!PhotonNetwork.OfflineMode) StartCoroutine(Reconnect());
        }

        IEnumerator Reconnect()
        {
            yield return new WaitForSeconds(3f);
            pending = Pending.Public;
            PhotonNetwork.ConnectUsingSettings();
        }

        public static GameModeId CurrentMode
        {
            get
            {
                if (PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(Props.Mode, out var m))
                    return (GameModeId)(int)m;
                return GameModeId.LootRun;
            }
        }
    }
}
#endif
