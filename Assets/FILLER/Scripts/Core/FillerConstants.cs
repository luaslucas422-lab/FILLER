namespace Filler.Core
{
    /// <summary>Photon custom property keys (room + player). Kept short to save bandwidth.</summary>
    public static class Props
    {
        // Room
        public const string Mode = "mode";
        public const string Private = "priv";
        public const string Phase = "phase";
        public const string PhaseEnd = "phEnd";
        public const string PhaseStart = "phStart";
        public const string RoundId = "round";
        public const string Pot = "pot";
        public const string Lantern = "lantern";
        public const string StaffDoor = "door";
        public const string GateOpen = "gate";
        public const string FusePrefix = "fuse";
        public const string Winner = "winner";

        // Player
        public const string Caught = "caught";
        public const string Monster = "monster";
        public const string Escaped = "escaped";
        public const string Finished = "done";
        public const string Light = "light";
        public const string Hat = "hat";
        public const string Skin = "skin";
    }

    public enum GameModeId { LootRun = 0, PlayAsMonster = 1, LogFlume = 2, EscapeRun = 3 }

    public enum RoundPhase { Waiting = 0, Countdown = 1, Playing = 2, Ended = 3 }

    public static class Layers
    {
        public const int Default = 0;
        public const int Player = 8;   // your own head/body colliders - never climbable
        public const int Loot = 9;     // grabbable items - not climbable
        public const int Monster = 10; // the Filler mascot

        public const int ClimbMask = 1 << Default;
    }

    public static class ModeInfo
    {
        public static string Name(GameModeId m) => m switch
        {
            GameModeId.LootRun => "LOOT RUN",
            GameModeId.PlayAsMonster => "BE FILLER",
            GameModeId.LogFlume => "LOG FLUME",
            GameModeId.EscapeRun => "ESCAPE RUN",
            _ => "?"
        };

        public static string Blurb(GameModeId m) => m switch
        {
            GameModeId.LootRun => "Grab prizes, feed the Prize Counter, clock out alive.",
            GameModeId.PlayAsMonster => "One player is Filler. 2 minutes. Sonar every 45s.",
            GameModeId.LogFlume => "Cross the sinking logs. Don't touch the water.",
            GameModeId.EscapeRun => "Fix 3 fuse boxes, open the back gate, get out.",
            _ => ""
        };
    }
}
