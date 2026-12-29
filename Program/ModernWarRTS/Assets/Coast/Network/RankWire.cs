using System;
using System.IO;

namespace Coast
{
    internal enum RankOp:byte { Login=1, Queue, Play, Result, Social, List, Reject, Ping, Account, Session }
    internal enum RejectCode:byte { Busy, Duplicate, Invalid, Storage, Timeout, Linked, Expired }
    internal enum AccountOp:byte { Register=1, Login, Resume, Logout }
    internal enum AccountStatus:byte { Ok, InvalidName, InvalidPassword, Taken, Linked, Denied, Expired, Busy, Storage, Offline }
    internal static class RankWire
    {
        public const string RepairHeader="X-MW-Repair",MedicHeader="X-MW-Medic",TierHeader="X-MW-Tiers";
        public const string EconomyHeader="X-MW-Tier-Economy",TurretHeader="X-MW-Turrets";
        public const string TierSightHeader="X-MW-Tier-Sight",BaseHealthHeader="X-MW-Base-Health";
        public const string CrashHeader="X-MW-Crash",FireRouteHeader="X-MW-Fire-Routes";
        public const string CoverHeader="X-MW-Fortifications";
        public const string FortHPHeader="X-MW-Fortification-HP";
        public const string ForestHeader="X-MW-Forest-Fire";
        public const string WeatherHeader="X-MW-Weather";
        public const string StrikeHeader="X-MW-Strikes";
        public const string UpgradeTimerHeader="X-MW-Upgrade-Timers";
        public const string AutoUpgradeHeader="X-MW-Auto-Upgrades";
        public const int Version=0x4D570108;
        public static byte[] Build(RankOp op,Action<BinaryWriter> body=null)
        {
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            writer.Write((byte)op);
            body?.Invoke(writer);
            return stream.ToArray();
        }
        public static byte[] GameFrame(byte[] data)=>Build(RankOp.Play,w=>w.Write(data));
    }
}
