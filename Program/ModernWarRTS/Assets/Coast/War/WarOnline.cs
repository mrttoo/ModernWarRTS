using System;
#if !SURVIVAL_SERVER
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
#endif

namespace Coast
{
    public static class WarWire
    {
        public const byte Hello=161, Poll=162, Command=163, Snapshot=164;
        public const int Version=0x57415201;
    }

#if !SURVIVAL_SERVER
    public sealed partial class CoastGame
    {
        WarOnline OpenWarOnline()
        {
            try
            {
                if(string.IsNullOrEmpty(rankedAddress))
                    rankedAddress=testing?PublicService:PlayerPrefs.GetString("Coast.Server",PublicService);
                if(!Endpoint(rankedAddress,out var server))return WarOnline.Failed("온라인 서버 주소를 확인하세요.");
                ReadRating();
                bool signed=session!=null&&sessionPreference==preference;
                byte[] remembered=!signed&&!testing&&PlayerPrefs.HasKey(RememberKey)?
                    WindowsSession.Open(PlayerPrefs.GetString(RememberKey),preference):null;
                try
                {
                    return WarOnline.Connect(server,signed||remembered!=null,signed?session:remembered??GetIdentity());
                }
                finally{if(remembered!=null)Array.Clear(remembered,0,remembered.Length);}
            }
            catch(Exception){return WarOnline.Failed("계정과 서버 주소를 확인하세요.");}
        }
    }

    public sealed class WarOnline:IDisposable
    {
        [Serializable] sealed class SaveData
        {
            public WarFront Front;
            public long At,Timeline;
        }
        public WarFront Front {get;private set;}
        public WarCompany Company {get;private set;}
        public string Error="";
        public bool Offline {get;private set;}
        public bool Busy {get;private set;}
        public bool Lost {get;private set;}
        public int Speed=1;
        RankTransport transport;
        string path;
        long mark, saved, requested, lastPacket, revision,timeline;
        public long ClockTime=>Offline?Math.Max(timeline,Front.Now):Math.Max(Front.Now,Clock);
        // Advance only the displayed march between server snapshots. The game
        // clock, ownership, loot and battle transitions remain authoritative.
        public long ExpeditionTime=>Front==null?0:Offline?Front.Now:
            Math.Min(Front.End,Front.Now+Math.Min(2200,Math.Max(0,Clock-lastPacket)));
        bool pending,disposed;
        int serverColumns=1;
        static long Clock=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        const string Solo="practice";

        WarOnline(){}
        internal static WarOnline Failed(string error)=>new WarOnline{Error=error,Lost=true};
        internal static WarOnline Connect(Uri endpoint,bool session,byte[] proof)
        {
            if(proof?.Length!=32||endpoint.Scheme!="wss"&&!(endpoint.IsLoopback&&endpoint.Scheme=="ws"))
                return Failed("계정과 서버 주소를 확인하세요.");
            byte[] hello=RankWire.Build((RankOp)WarWire.Hello,w=>{
                w.Write(WarWire.Version);w.Write((byte)(session?1:0));w.Write(proof);
            });
            return new WarOnline{transport=new RankTransport(endpoint,hello),lastPacket=Clock,Busy=true,pending=true};
        }

        public static WarOnline Local(int days=14,int speed=1,bool testing=false)
        {
            long at=Clock;
            var play=new WarOnline{Offline=true,Speed=speed,mark=at,saved=at};
            if(!testing)play.path=Path.Combine(Application.persistentDataPath,"war-"+days+"-"+(speed>1?"drill":"solo")+".json");
            if(play.path!=null&&File.Exists(play.path))
            {
                SaveData data=null;
                try{data=ReadSave(play.path);}
                catch(Exception)
                {
                    try{data=ReadSave(play.path+".bak");play.Error="이전 전선 기록을 복원했습니다.";}
                    catch(Exception){return Failed("전선 저장 파일을 읽지 못했습니다. 원본은 유지됩니다.");}
                }
                // The fast practice clock only runs while the player is in the mode.
                play.timeline=Math.Max(data.Front.Now,data.Timeline)+Math.Max(0,at-data.At);
                play.Front=WarFront.CatchUp(data.Front,play.timeline);
            }
            else play.Front=WarFront.Create(at,days);
            play.BindSolo();
            return play;
        }

        static SaveData ReadSave(string path)
        {
            var data=JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            var w=data?.Front;
            if(w==null||w.Seats.Count!=96||w.Sites.Count!=22||w.NextOrders<=0||
                (w.Duration!=14&&w.Duration!=28)||data.At<=0||w.Start<=0)throw new InvalidDataException();
            foreach(var p in w.Profiles)
            {
                if(!p.HasRun)p.Company.Run=null;
                else if(!p.HasBattle)p.Company.Run.Battle=null;
                p.Company.RestoreColumns();
            }
            w.TryUpgradeMap();
            return data;
        }
#if UNITY_EDITOR
        internal static void CheckLegacyMap(string file)
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch mode only");
            var old=JsonUtility.FromJson<SaveData>(File.ReadAllText(file)).Front;
            var migrated=ReadSave(file).Front;
            var player=old.Profiles[0];
            var hero=player.Company;
            var copy=migrated.Player(hero.Seat);
            var layout=WarFront.Create(old.Start,old.Duration,old.Number,old.Season);
            if(migrated.MapVersion!=layout.MapVersion||migrated.NextEconomy<=0||migrated.TryUpgradeMap()||
               copy.Gold!=hero.Gold||copy.Units.Count!=hero.Units.Count||migrated.Now!=old.Now||
               player.HasRun!=(copy.Run!=null)||player.HasRun&&
               (copy.Run.End!=hero.Run.End||copy.Run.Phase!=hero.Run.Phase||
                copy.Run.Path[0].X!=layout.Seats[hero.Seat].X||
                player.HasBattle&&copy.Run.Battle.Ticks!=hero.Run.Battle.Ticks))
                throw new InvalidDataException("Legacy front changed on reload");
            foreach(var seat in migrated.Seats)
                if(seat.X!=layout.Seats[seat.Id].X||seat.Y!=layout.Seats[seat.Id].Y)throw new InvalidDataException("Seat");
            foreach(var site in migrated.Sites)
                if(site.X!=layout.Sites[site.Id].X||site.Y!=layout.Sites[site.Id].Y)throw new InvalidDataException("Site");
            Debug.Log($"WarCheck legacy map OK - restored {copy.Units.Count} units, battle={player.HasBattle}");
        }

        internal void FinishCheckIntermission()
        {
            if(!Application.isBatchMode||!Offline||path!=null||!Front.Finished)
                throw new InvalidOperationException("Isolated practice only");
            mark=Clock-1800000;Tick();
            if(Front.Season!=1)throw new InvalidOperationException("Intermission ended early");
            mark=Clock-1800000;Tick();
        }

        internal void CheckSave(string output)
        {
            if(!Application.isBatchMode||!Offline||path!=null)throw new InvalidOperationException("Isolated practice only");
            path=Path.Combine(output,"practice-check.json");
            try
            {
                Save();
                var loaded=ReadSave(path);
                var old=Company;
                if(loaded.Front.Expeditions.Count!=Front.Expeditions.Count)throw new InvalidDataException("NPC save");
                foreach(var e in loaded.Front.Expeditions)
                {
                    var a=Front.Expeditions.Find(t=>t.Seat==e.Seat);
                    if(a==null||a.Count!=e.Count||a.End!=e.End||a.Sample(Front.Now)!=e.Sample(Front.Now))
                        throw new InvalidDataException("NPC route changed on load");
                }
                Front=loaded.Front;
                BindSolo();
                if(Company.Gold!=old.Gold||Company.Units.Count!=old.Units.Count||Company.Run?.Phase!=old.Run?.Phase||
                   Company.Run?.Battle?.Ticks!=old.Run?.Battle?.Ticks)throw new InvalidDataException("Practice save");
                for(int i=0;i<WarCompany.ColumnCount;i++)
                {
                    var a=Company.RunAt(i);var b=old.RunAt(i);
                    if(a?.Phase!=b?.Phase||a?.Battle?.Ticks!=b?.Battle?.Ticks||a?.End!=b?.End||
                       a?.Mission!=b?.Mission||a?.Squad.Count!=b?.Squad.Count||
                       Company.SuspendedAt(i)?.End!=old.SuspendedAt(i)?.End||
                       Company.SortieAt(i)?.Start!=old.SortieAt(i)?.Start)
                        throw new InvalidDataException("Column "+i+" save");
                }
                Debug.Log("WarCheck practice restored "+Company.Gold+" G, "+Company.Units.Count+" units");
            }
            finally{path=null;}
        }
#endif

        void BindSolo()
        {
            var p=Front.Profiles.Find(a=>a.Owner==Solo);
            Company=p?.Company;
            if(p!=null){p.Seen=Front.Now;Front.Seats[Company.Seat].Online=true;}
            Front.Team=Front.Teams.Find(t=>t.Owners.Contains(Solo))?.View(Solo);
        }

        public void Save()
        {
            if(!Offline||path==null||Front==null)return;
            try
            {
                foreach(var p in Front.Profiles)
                {
                    p.HasRun=p.Company.Run!=null;
                    p.HasBattle=p.Company.Run?.Battle!=null;
                    p.Company.PrepareColumns();
                }
                saved=Clock;
                string temp=path+".new";
                File.WriteAllText(temp,JsonUtility.ToJson(new SaveData{Front=Front,At=saved,Timeline=ClockTime}));
                if(File.Exists(path))File.Replace(temp,path,path+".bak");
                else File.Move(temp,path);
            }
            catch(Exception){Error="연습 전선을 저장할 수 없습니다. 남은 디스크 공간을 확인하세요.";}
        }

        public void Send(WarCommand cmd)
        {
            if(disposed||Lost||Busy||Front==null||cmd==null)return;
            Error="";
            if(Offline)
            {
                Error=Front.Order(Solo,cmd)??"";
                BindSolo();Save();return;
            }
            // Older servers ignore unknown JSON fields and would apply an
            // order for slot 2 or 3 to the first column instead.
            if(cmd.Column>=serverColumns||cmd.Op=="columnAid"&&cmd.A>=serverColumns)
            {Error="다중 부대를 지원하는 전쟁 서버가 필요합니다.";return;}
            var json=JsonUtility.ToJson(new WarInput{Cmd=cmd,Revision=revision,Season=Front.Season});
            var bytes=Encoding.UTF8.GetBytes(json);
            if(bytes.Length>=8192){Error="명령이 너무 깁니다.";return;}
            var packet=new byte[1+bytes.Length];
            packet[0]=WarWire.Command;
            Buffer.BlockCopy(bytes,0,packet,1,bytes.Length);
            transport.Post(packet);
            Busy=true;
        }

        int PhaseStamp()
        {
            int stamp=0;
            if(Company!=null)
                for(int i=0;i<WarCompany.ColumnCount;i++)
                    stamp=stamp*8+(Company.RunAt(i)?.Phase??-1)+1;
            return stamp;
        }

        public void Tick(bool watchingNpc=false,WarExpedition approach=null)
        {
            if(disposed||Lost)return;
            long now=Clock;
            if(Offline)
            {
                if(now<=mark)return;
                int old=PhaseStamp();
                var siege=WarRules.HomeRaid(Front,Company);
                bool liveAid=siege is {Phase:1,ContactWith:0};
                long arrival=long.MaxValue;
                if(siege!=null)arrival=siege.End;
                if(Company!=null)
                for(int i=0;i<WarCompany.ColumnCount;i++)
                {
                    var r=Company.RunAt(i);
                    if(r==null)continue;
                    if(r.WaitingRefill)
                    {
                        if(r.End>Front.Now)arrival=Math.Min(arrival,r.End);
                        continue;
                    }
                    // Fast-forward the approach and the wait, but stop at the
                    // caller's next event before the first tactical shot.
                    if(WarRules.PreparingCall(Front,r,out long boundary))
                        arrival=Math.Min(arrival,boundary);
                    else liveAid|=r.ContactWith>0||r.AidStart>0&&(r.Phase==0||r.Phase==2);
                    if(r.Phase==0&&!r.WaitingForNpc&&r.End>=Front.Now)arrival=Math.Min(arrival,r.End);
                }
                long next=ClockTime+(now-mark)*(watchingNpc||liveAid?1:Math.Max(1,Math.Min(3600,Speed)));
                if(Speed>4)next=Math.Min(next,arrival);
                mark=now;
                if(Speed>4&&Company!=null&&next<Front.End)
                {
                    // A single fast-forward frame can span the entire fight.
                    // Let the player see it from tick zero at normal speed.
                    Front.Advance(next,Company.Seat,approach);
                    next=Front.Now;
                    if(Company.InContact()||WarRules.HomeRaid(Front,Company) is {Phase:1,ContactWith:0})Speed=1;
                }
                else Front=WarFront.CatchUp(Front,next);
                timeline=next;
                if(Company!=null&&Front.Profile(Company.Seat) is {} profile)profile.Seen=next;
                BindSolo();
                if(now-saved>=15000||old!=PhaseStamp())Save();
                return;
            }
            try
            {
                while(transport.TryRead(out var packet))
                {
                    lastPacket=now;
                    if(pending)pending=false;else Busy=false;
                    if(packet[0]==(byte)RankOp.Reject)
                    {
                        var reject=packet.Length>1?(RejectCode)packet[1]:RejectCode.Invalid;
                        Fail(reject==RejectCode.Linked||reject==RejectCode.Expired?
                            "온라인 대전에서 계정에 다시 로그인해 주세요.":"서버에서 전쟁 모드를 사용할 수 없습니다.");
                        return;
                    }
                    if(packet[0]!=WarWire.Snapshot)throw new InvalidDataException();
                    using var ms=new MemoryStream(packet,1,packet.Length-1,false);
                    using var zip=new GZipStream(ms,CompressionMode.Decompress);
                    using var raw=new MemoryStream();
                    var buf=new byte[8192];int n;
                    while((n=zip.Read(buf,0,buf.Length))>0)
                    {
                        if(raw.Length+n>2097152)throw new InvalidDataException();
                        raw.Write(buf,0,n);
                    }
                    var reply=JsonUtility.FromJson<WarReply>(Encoding.UTF8.GetString(raw.GetBuffer(),0,(int)raw.Length));
                    if(Front==null)Busy=false;
                    Front=reply.Front;
                    serverColumns=Math.Max(1,reply.ColumnCount);
                    if(Front.Team?.Code==0)Front.Team=null;
                    Company=reply.Joined?reply.Company:null;
                    if(Company!=null)
                    {
                        if(!reply.HasRun)Company.Run=null;
                        else if(!reply.HasBattle)Company.Run.Battle=null;
                        Company.RestoreColumns();
                        Front.Profiles.Add(new WarProfile{Company=Company,Bracket=reply.Bracket,Threshold=reply.Threshold});
                    }
                    // Never synthesize a fight for a legacy server that
                    // hasn't sent an authoritative NPC deployment.
                    Front.TryUpgradeMap(restoreBattles:false);
                    revision=reply.Revision;
                    if(!string.IsNullOrEmpty(reply.Error))Error=reply.Error;
                }
                if(transport.Ended||now-lastPacket>18000)
                {Fail("전선 연결이 끊겼습니다. 온라인 서버를 확인하세요.");return;}
                int interval=watchingNpc?150:Company?.Defense is {Start:>0,Ticks:0}?500:Company?.Jobs.Count>0?900:2000;
                if(Company!=null)
                    for(int i=0;i<WarCompany.ColumnCount;i++)
                        if(Company.RunAt(i) is {} run)interval=Math.Min(interval,run.Phase==2?150:500);
                if(!Busy&&!pending&&now-requested>=interval)
                {
                    transport.Post(new byte[]{WarWire.Poll});
                    pending=true;requested=now;
                }
            }
            catch(Exception){Fail("전선 상태를 읽지 못했습니다. 다시 연결하세요.");}
        }

        void Fail(string reason)
        {
            Busy=false;Lost=true;Error=reason;transport?.Dispose();
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            Save();
            transport?.Dispose();
        }
    }
#endif
}
