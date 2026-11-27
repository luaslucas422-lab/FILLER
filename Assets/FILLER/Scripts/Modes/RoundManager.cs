#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Filler.Monster;
using Filler.Movement;
using Filler.Network;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Modes
{
    /// <summary>
    /// Runs the round loop for whichever mode the room is playing:
    /// WAITING (hang out in Ticket Plaza) -> COUNTDOWN 10s -> PLAYING -> ENDED 8s (payout) -> WAITING.
    /// The master client drives it with room properties, so it survives the master leaving.
    /// </summary>
    public class RoundManager : MonoBehaviourPunCallbacks
    {
        public static RoundManager Instance { get; private set; }

        public GameModeBase[] modes;
        public Transform lobbySpawn;
        public Transform spectatorSpawn;
        public FillerMascotAI filler;
        public float countdownSeconds = 10f;
        public float endSeconds = 8f;

        // master-side cache (room properties take a round trip to update)
        RoundPhase mPhase;
        double mPhaseEnd, mPhaseStart;
        int mRound, mPot;
        bool masterInit;

        // local
        RoundPhase localPhase = (RoundPhase)(-1);
        bool localCaught;

        void Awake() => Instance = this;

        // ---------- room property helpers ----------
        static Hashtable RoomProps => PhotonNetwork.CurrentRoom?.CustomProperties;
        public static int RoomInt(string k, int def = 0) => RoomProps != null && RoomProps.TryGetValue(k, out var v) && v is int i ? i : def;
        public static double RoomDouble(string k) => RoomProps != null && RoomProps.TryGetValue(k, out var v) && v is double d ? d : 0.0;
        public static bool RoomBool(string k) => RoomProps != null && RoomProps.TryGetValue(k, out var v) && v is bool b && b;

        public RoundPhase Phase => PhotonNetwork.IsMasterClient && masterInit ? mPhase : (RoundPhase)RoomInt(Props.Phase);
        public double PhaseEnd => PhotonNetwork.IsMasterClient && masterInit ? mPhaseEnd : RoomDouble(Props.PhaseEnd);
        public double PhaseStart => PhotonNetwork.IsMasterClient && masterInit ? mPhaseStart : RoomDouble(Props.PhaseStart);
        public float SecondsLeft => PhotonNetwork.InRoom ? Mathf.Max(0f, (float)(PhaseEnd - PhotonNetwork.Time)) : 0f;
        public float SecondsIn => PhotonNetwork.InRoom ? Mathf.Max(0f, (float)(PhotonNetwork.Time - PhaseStart)) : 0f;
        public int Pot => PhotonNetwork.IsMasterClient && masterInit ? mPot : RoomInt(Props.Pot);
        public GameModeId Mode => NetworkBootstrap.CurrentMode;
        public GameModeBase ActiveMode => Get(Mode);

        public static bool IsPlaying(GameModeId m) => Instance && PhotonNetwork.InRoom && Instance.Phase == RoundPhase.Playing && Instance.Mode == m;

        public GameModeBase Get(GameModeId id)
        {
            if (modes == null) return null;
            foreach (var m in modes) if (m && m.Id == id) return m;
            return null;
        }

        // ---------- loop ----------

        void Update()
        {
            if (!PhotonNetwork.InRoom) { localPhase = (RoundPhase)(-1); masterInit = false; return; }
            LanternMode.RoomLantern = RoomBool(Props.Lantern);
            if (PhotonNetwork.IsMasterClient) MasterTick();
            LocalTick();
        }

        void MasterInitFromRoom()
        {
            mPhase = (RoundPhase)RoomInt(Props.Phase);
            mPhaseEnd = RoomDouble(Props.PhaseEnd);
            mPhaseStart = RoomDouble(Props.PhaseStart);
            mRound = RoomInt(Props.RoundId);
            mPot = RoomInt(Props.Pot);
            masterInit = true;
        }

        void MasterTick()
        {
            if (!masterInit) MasterInitFromRoom();
            var mode = ActiveMode;
            if (!mode) return;
            double now = PhotonNetwork.Time;
            int players = PhotonNetwork.CurrentRoom.PlayerCount;

            switch (mPhase)
            {
                case RoundPhase.Waiting:
                    if (players >= mode.minPlayers) SetPhase(RoundPhase.Countdown, countdownSeconds);
                    break;

                case RoundPhase.Countdown:
                    if (players < mode.minPlayers) SetPhase(RoundPhase.Waiting, 0f);
                    else if (now >= mPhaseEnd)
                    {
                        ResetAllPlayers();
                        mPot = 0;
                        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.Pot, 0 }, { Props.Winner, -1 } });
                        mode.MasterPrepareRound();
                        mRound++;
                        SetPhase(RoundPhase.Playing, mode.roundSeconds);
                    }
                    break;

                case RoundPhase.Playing:
                    mode.MasterTick();
                    if (now >= mPhaseEnd || mode.MasterIsRoundOver()) SetPhase(RoundPhase.Ended, endSeconds);
                    break;

                case RoundPhase.Ended:
                    if (now >= mPhaseEnd)
                    {
                        ResetAllPlayers();
                        SetPhase(RoundPhase.Waiting, 0f);
                    }
                    break;
            }

            if (filler) filler.Active = mPhase == RoundPhase.Playing && mode.usesFillerAI;
        }

        void SetPhase(RoundPhase phase, float seconds)
        {
            mPhase = phase;
            mPhaseStart = PhotonNetwork.Time;
            mPhaseEnd = mPhaseStart + seconds;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable
            {
                { Props.Phase, (int)phase }, { Props.PhaseEnd, mPhaseEnd }, { Props.PhaseStart, mPhaseStart }, { Props.RoundId, mRound }
            });
        }

        void ResetAllPlayers()
        {
            var clear = new Hashtable { { Props.Caught, false }, { Props.Monster, false }, { Props.Escaped, false }, { Props.Finished, false } };
            foreach (var p in PhotonNetwork.PlayerList) p.SetCustomProperties(clear);
        }

        /// <summary>Master only (called when a prize lands in the Prize Counter).</summary>
        public void AddToPot(int tickets)
        {
            if (!PhotonNetwork.IsMasterClient) return;
            if (!masterInit) MasterInitFromRoom();
            mPot += tickets;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.Pot, mPot } });
        }

        // ---------- host controls (private rooms) ----------

        public bool CanHostControl => PhotonNetwork.IsMasterClient && RoomBool(Props.Private);

        public void HostSetMode(GameModeId mode)
        {
            if (!CanHostControl || Phase == RoundPhase.Playing) return;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.Mode, (int)mode } });
            SetPhase(RoundPhase.Waiting, 0f);
        }

        public void HostSetLantern(bool on)
        {
            if (!CanHostControl) return;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.Lantern, on } });
        }

        public override void OnMasterClientSwitched(Player newMaster) => masterInit = false;

        // ---------- local reactions ----------

        void LocalTick()
        {
            var phase = Phase;
            var mode = ActiveMode;
            var me = NetworkPlayer.LocalPlayer;
            var rig = LocalRig.Instance;

            if (phase != localPhase)
            {
                var previous = localPhase;
                localPhase = phase;
                OnLocalPhase(phase, previous, mode, me);
            }

            bool caught = me && me.IsCaught;
            if (caught && !localCaught && phase == RoundPhase.Playing)
            {
                if (rig && spectatorSpawn) rig.Teleport(spectatorSpawn);
                Toast.Show(mode && mode.Id == GameModeId.LogFlume ? "SPLASH!\nYOU'RE OUT" : "FILLER GOT YOU\nWATCH THE MONSTER CAM");
            }
            localCaught = caught;

            if (phase == RoundPhase.Playing && mode) mode.LocalTick();

            if (MonsterCam.Instance)
            {
                MonsterCam.Instance.Watching = caught && phase == RoundPhase.Playing;
                MonsterCam.Instance.Target = mode ? mode.MonsterHead() : null;
            }
        }

        void OnLocalPhase(RoundPhase phase, RoundPhase previous, GameModeBase mode, NetworkPlayer me)
        {
            var rig = LocalRig.Instance;
            switch (phase)
            {
                case RoundPhase.Countdown:
                    Toast.Show(ModeInfo.Name(Mode) + "\nSTARTS IN " + Mathf.CeilToInt(countdownSeconds), 3f);
                    break;

                case RoundPhase.Playing:
                    foreach (var z in FindObjectsByType<ExitZone>(FindObjectsSortMode.None)) z.ResetLocal();
                    if ((int)previous == -1)
                    {
                        // joined in the middle of a round: spectate until the next one
                        PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Props.Caught, true } });
                        if (rig && spectatorSpawn) rig.Teleport(spectatorSpawn);
                        localCaught = true;
                        Toast.Show("ROUND IN PROGRESS\nYOU'LL JOIN THE NEXT ONE");
                        break;
                    }
                    if (mode)
                    {
                        var spot = mode.LocalSpawnPoint();
                        if (rig && spot) rig.Teleport(spot);
                        mode.LocalRoundStart();
                        Toast.Show(ModeInfo.Name(mode.Id) + "\n" + ModeInfo.Blurb(mode.Id), 5f);
                    }
                    break;

                case RoundPhase.Ended:
                    if (previous == RoundPhase.Playing && mode)
                    {
                        int tickets = mode.LocalPayout(out string reason);
                        TicketWallet.Add(tickets);
                        mode.LocalRoundEnd();
                        Toast.Show(reason + "\n+" + tickets + " TICKETS", 6f);
                    }
                    break;

                case RoundPhase.Waiting:
                    if (previous == RoundPhase.Ended || previous == RoundPhase.Playing || localCaught)
                        if (rig && lobbySpawn) rig.Teleport(lobbySpawn);
                    localCaught = false;
                    break;
            }
        }
    }
}
#endif
