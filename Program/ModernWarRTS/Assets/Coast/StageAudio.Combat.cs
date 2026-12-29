using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class StageAudio
    {
        enum Fx
        {
            Boot, Gravel, Treads, Servo, Breech, Casing, Rotor, Turbine, Flyby, Diesel, Wake, Surf,
            Rifle, RifleAlt, Tank, Howitzer, Flak, ChainGun, Rocket, AirMissile, BoatGun, Siege,
            Ping, Armor, Dirt, Blast, Splash, AirBurst, Detonate, Rumble, Horn,
            PodDrive, HybridDrive, HeavyDrive, MortarDrive, Salvo, HybridBurst, HeavyCannon, MortarTube,
            IceApproach, IceRise, IceGun, IceLock, IceBarrage, IceSurge, IceBreak,
            HunterDrive, EscortDrive, RaiderDrive, DroneDrive, HunterGun, EscortFire, RaiderFire, DroneFire,
            StormApproach, StormRise, StormGun, StormLock, StormFocus, StormArc, StormSurge, StormBreak, Count
        }
        sealed class Voice
        {
            public AudioSource source;
            public int rank;
            public double start;
            public Vector3? origin;
            public float level,spread;
        }
        struct FollowUp
        {
            public FighterUnit unit;
            public Fx fx;
            public Vector3 origin;
            public float due,spread,volume,pitch;
        }
        readonly Voice[] pool=new Voice[16];
        readonly AudioClip[] effects=new AudioClip[(int)Fx.Count];
        // Separate left, centre and right bursts so simultaneous volleys
        // from different directions can both be heard.
        readonly double[] gates=new double[(int)Fx.Count*3];
        readonly float[] gateLevel=new float[(int)Fx.Count*3];
        internal StageView.BattleListener Listener;
        readonly List<FollowUp> pending=new(32);

        void CreateBattleSources()
        {
            for(int i=0;i<effects.Length;i++)effects[i]=Load("Combat/"+(Fx)i);
            for(int i=0;i<pool.Length;i++)pool[i]=new Voice{source=Source(80)};
            BedSource(Bed.Tank,Fx.Treads);
            BedSource(Bed.TankEngine,Fx.Diesel);
            BedSource(Bed.ShipSurf,Fx.Surf);
            battlePass=Source(90);
            battlePass.clip=effects[(int)Fx.Flyby];
            titlePass=Source(90);
            BedSource(Bed.AntiAir,Fx.Treads);
            BedSource(Bed.Howitzer,Fx.Treads);
            BedSource(Bed.Traverse,Fx.Servo);
            BedSource(Bed.Heli,Fx.Rotor);
            BedSource(Bed.Jet,Fx.Turbine);
            BedSource(Bed.Frigate,Fx.Diesel);
            BedSource(Bed.Boat,Fx.Wake);
            BedSource(Bed.Beach,Fx.Surf);
            BedSource(Bed.PodDrive,Fx.PodDrive);
            BedSource(Bed.HybridDrive,Fx.HybridDrive);
            BedSource(Bed.HeavyDrive,Fx.HeavyDrive);
            BedSource(Bed.MortarDrive,Fx.MortarDrive);
            BedSource(Bed.HunterDrive,Fx.HunterDrive);
            BedSource(Bed.EscortDrive,Fx.EscortDrive);
            BedSource(Bed.RaiderDrive,Fx.RaiderDrive);
            BedSource(Bed.DroneDrive,Fx.DroneDrive);
        }

        internal void Thunder(float pan)
        {
            Emit(Fx.Rumble,.31f,pan,.72f,3);
        }

        // One launch slot per side. Positional map playback and the chase
        // camera share a voice, so skipping the camera never restarts a cue.
        readonly Dictionary<int,AudioSource> strikeVoices=new();
        internal const float NuclearTail=8.5f;
        readonly AudioClip[] strikeClips=new AudioClip[4];
        int heardNuke=-1,heardLaunch=-1;
        internal void StrikeSound(MissileStrike strike,float time,float rate,Vector3 point,bool chase,bool shortFlight=false)
        {
            if(muted||disposed||paused)return;
            strikeVoices.TryGetValue(strike.team,out var voice);
            if(rate<=0)
            {
                if(voice&&voice.isPlaying)voice.Stop();
                return;
            }
            var (gain,pan)=Listener.Sample(point);
            if(!chase&&gain<=0&&!voice)return;
            if(!voice)strikeVoices[strike.team]=voice=Source(16);
            // The short flight edit retains the original engine pitch. Switch
            // back to the full-speed detonation on the simulation hit.
            int index=(strike.tactical?1:0)+(shortFlight?2:0);
            if(!strikeClips[index])
                strikeClips[index]=Load((strike.tactical?"Combat/Tactical":"Combat/Ballistic")+(shortFlight?"Chase":"Strike"));
            var clip=strikeClips[index];
            float age=time-MissileStrike.Flight(strike.tactical);
            if(shortFlight)time*=.5f;
            else if(age>=0&&age<.08f&&voice.clip!=clip)time-=age;
            if(time>=clip.length)return;
            bool nuclear=strike.tactical&&age>=0;
            if(chase&&nuclear)
            {
                heardNuke=strike.team;
                heardLaunch=strike.start;
                if(age<1)duck=Max(duck,.68f*(1-age));
            }
            // Retain the diffuse low end when the lens returns to the map.
            bool rumble=nuclear&&strike.team==heardNuke&&strike.start==heardLaunch;
            bool blast=!strike.tactical&&age>=0;
            if(chase&&blast&&age<.55f)duck=Max(duck,.52f*(1-age/.55f));
            float mapLevel=nuclear?.64f:blast?.58f:.47f;
            combatVolume.Apply(voice,rumble?.88f:chase?(blast?.81f:.69f):Min(.88f,mapLevel*gain*1.4f));
            voice.panStereo=chase||rumble?0:pan;
            voice.pitch=rate;
            if(voice.clip!=clip||!voice.isPlaying)
            {
                voice.clip=clip;
                voice.time=time;
                voice.Play();
            }
            else if(Abs(voice.time-time)>.095f)voice.time=time;
        }

        internal void StopStrike(int team)
        {
            if(strikeVoices.TryGetValue(team,out var voice)&&voice.isPlaying)voice.Stop();
        }

        internal void StopStrikes()
        {
            if(nuclearSiren)nuclearSiren.Stop();
            heardNuke=-1;
            foreach(var voice in strikeVoices.Values)if(voice)voice.Stop();
        }

        void StopCombat()
        {
            StopStrikes();
            titlePass.Stop();
            ResetMovement();
            passingFlight=-1;
            foreach(var v in pool)v.source.Stop();
            voices[(int)Lane.Warning].Stop();
            voices[(int)Lane.Timer].Stop();
            foreach(var bed in beds)
            {
                bed.source.Stop();
                combatVolume.Apply(bed.source,0);
                bed.volume=bed.pan=bed.speed=bed.peak=0;
            }
            pending.Clear();
            Array.Clear(gates,0,gates.Length);
            duck=0;
        }

        bool Emit(Fx fx,float gain,Vector3 point,float pitch,int rank,float gate=.044f,float spread=0)
            =>Emit(fx,gain,spread,pitch,rank,gate,origin:point);

        // Bring distant volleys forward without changing camera shake, pan or the audible range.
        static float WeaponVolume(float level,float gain)=>level*gain*Lerp(2.4f,1.8f,gain);

        // Gun tails and blast reverberation stay at their world positions
        // when the player pans, zooms, or switches to the stern camera.
        void MixCombatVoices()
        {
            if(muted||paused)return;
            foreach(var voice in pool)
            {
                if(!voice.origin.HasValue||!voice.source.isPlaying)continue;
                var (gain,pan)=Listener.Sample(voice.origin.Value);
                combatVolume.Apply(voice.source,WeaponVolume(voice.level,gain));
                voice.source.panStereo=Clamp(pan+voice.spread,-.95f,.95f);
            }
        }

        bool Emit(Fx fx,float gain,float pan,float pitch,int rank,float gate=.044f,float offset=0,Vector3? origin=null)
        {
            if(muted||paused||disposed)return false;
            float attenuation=1,spread=pan;
            int slot=(int)fx*3+1;
            if(origin.HasValue)
            {
                var sample=Listener.Sample(origin.Value);
                attenuation=sample.gain;
                if(attenuation*gain<.002f)return false;
                pan+=sample.pan;
                slot+=pan<-.2f?-1:pan>.2f?1:0;
                if(attenuation<.25f)rank=Max(1,rank-2);
            }
            double now=AudioSettings.dspTime;
            if(now<gates[slot]&&(!origin.HasValue||attenuation*gain<=gateLevel[slot]*2))return false;
            Voice choice=null;
            int activeCount=0;
            foreach(var v in pool)
            {
                if(!v.source.isPlaying)
                {
                    if(choice==null||choice.source.isPlaying)choice=v;
                    continue;
                }
                activeCount++;
                if(choice!=null&&!choice.source.isPlaying)continue;
                if(now-v.start<.075||v.rank>rank)continue;
                if(choice==null||v.rank<choice.rank||v.rank==choice.rank&&v.start<choice.start)choice=v;
            }
            if(choice==null)return false;
            var src=choice.source;
            choice.rank=rank;
            choice.start=now;
            choice.origin=origin;
            choice.spread=spread;
            // Leave more headroom when several weapons fire together.
            choice.level=gain/Sqrt(1+(origin.HasValue?.18f:.11f)*activeCount);
            src.clip=effects[(int)fx];
            src.pitch=pitch;
            src.panStereo=Clamp(pan,-.95f,.95f);
            combatVolume.Apply(src,origin.HasValue?WeaponVolume(choice.level,attenuation):choice.level);
            if(offset>0)src.time=offset;
            src.Play();
            gates[slot]=now+gate;
            gateLevel[slot]=gain*attenuation;
            if(rank>=5)duck=Max(duck,.33f*Min(1,attenuation));
            return true;
        }

        void Flush(float now)
        {
            // Simulation seconds keep staggered flashes aligned through pause and double speed.
            for(int i=pending.Count-1;i>=0;i--)
            {
                var p=pending[i];
                if(p.due>now)continue;
                pending.RemoveAt(i);
                if(p.unit.Visible&&now-p.due<.14f)
                    Emit(p.fx,p.volume,p.origin,p.pitch,p.fx==Fx.Casing?1:2,.019f,p.spread);
            }
        }

        internal void Fire(Kind weapon,int id,Vector3 point,Shot shot=null)
        {
            float pitch=.945f+((id*7)%11)*.011f;
            void Later(Fx fx,float at,float gain,float stereo=0)
            {
                if(shot==null)return;
                pending.Add(new FollowUp{unit=shot.source,due=shot.fired/(float)Battle.Hz+at,
                    fx=fx,volume=gain,origin=point,spread=stereo,pitch=pitch+stereo});
            }
            switch(weapon)
            {
                case Kind.Infantry:
                    if(!Emit(id%2==0?Fx.Rifle:Fx.RifleAlt,.146f,point,pitch,2,.026f))break;
                    if(shot!=null&&!shot.source.enemy)
                    {
                        Later(Fx.RifleAlt,UnitModel.VolleyDelay,.114f,-.059f);
                        Later(Fx.Rifle,UnitModel.VolleyDelay*2,.102f,.073f);
                    }
                    Later(Fx.Casing,.23f,.043f,.062f);
                    break;
                case Kind.Drone:Emit(Fx.DroneFire,.178f,point,pitch,3);break;
                case Kind.Raider:Emit(Fx.RaiderFire,.174f,point,pitch,3);break;
                case Kind.Escort:Emit(Fx.EscortFire,.161f,point,pitch,4);break;
                case Kind.Destroyer:
                    if(Emit(Fx.HunterGun,.295f,point,pitch,4))Later(Fx.Breech,.32f,.081f);
                    break;
                case Kind.Heavy:
                    if(Emit(Fx.HeavyCannon,.305f,point,pitch,4))Later(Fx.Breech,.31f,.082f);
                    break;
                case Kind.Tank:
                    if(Emit(Fx.Tank,.29f,point,pitch,4))Later(Fx.Breech,.24f,.069f);
                    break;
                case Kind.Rocket:Emit(Fx.Salvo,.265f,point,pitch,4);break;
                case Kind.Mortar:Emit(Fx.MortarTube,.245f,point,pitch,4);break;
                case Kind.Artillery:
                    if(Emit(Fx.Howitzer,.365f,point,pitch,5))Later(Fx.Breech,.35f,.131f);
                    break;
                case Kind.Hybrid:Emit(Fx.HybridBurst,.203f,point,pitch,3);break;
                case Kind.AA:
                    if(Emit(Fx.Flak,.117f,point,pitch,3))Later(Fx.Flak,UnitModel.VolleyDelay,.085f,.052f);
                    break;
                case Kind.Heli:Emit(Fx.ChainGun,.14f,point,pitch,3);break;
                case Kind.Fighter:Emit(Fx.AirMissile,.125f,point,pitch,3);break;
                case Kind.Frigate:Emit(Fx.Rocket,.154f,point,pitch,4);break;
                case Kind.Boat:Emit(Fx.BoatGun,.214f,point,pitch,3);break;
                case Kind.Boss:Emit(stage==30?Fx.StormGun:stage==20?Fx.IceGun:Fx.Siege,.36f,point,pitch,6);break;
            }
        }

        internal void SalvoFollowUp(Vector3 point,int tube)=>
            Emit(Fx.Rocket,.092f,point,.97f+.035f*tube,4);

        internal void SecondaryExplosion(Vector3 point,int index)=>
            Emit(index==2?Fx.Detonate:Fx.Blast,index==2?.188f:.124f,point,.87f+.052f*(index%4),4,.1f);

        internal void HullSplash(Vector3 point)=>Emit(Fx.Splash,.22f,point,.83f,4,.14f);

        internal void AircraftImpact(Vector3 point,bool water)
        {
            Emit(Fx.Detonate,.25f,point,.96f,5,.148f);
            Emit(water?Fx.Splash:Fx.Blast,.19f,point,1,4,.11f);
        }

        internal void Hit(Kind kind,Vector3 point,bool kill,bool explosion,int seed,bool? water=null)
        {
            float pitch=.94f+seed%7*.022f;
            if(kill&&Rules.Air(kind))return; // The crash plays at surface contact.
            if(kill&&kind==Kind.Boss&&(stage==20||stage==30))
            {
                Emit(stage==30?Fx.StormBreak:Fx.IceBreak,.43f,point,1,7);
                return;
            }
            if(kill&&kind is not (Kind.Infantry or Kind.Medic))
            {
                Emit(Fx.Detonate,kind==Kind.Boss?.32f:.208f,point,pitch*(kind==Kind.Boss?.71f:1),5,.148f);
                if(kind==Kind.Boss)Emit(Fx.Rumble,.29f,point,.83f,6);
            }
            if(water??Rules.Sea(kind))
                Emit(Fx.Splash,.207f,point,pitch,4,.11f);
            else if(Rules.Air(kind))
                Emit(Fx.AirBurst,kill?.19f:.129f,point,pitch,3,.11f);
            else if(explosion)
                Emit(Fx.Blast,.187f,point,pitch,4,.083f);
            else if(kind is Kind.Infantry or Kind.Medic)Emit(Fx.Dirt,.116f,point,pitch,2,.081f);
            else Emit(seed%3==0?Fx.Ping:Fx.Armor,.126f,point,pitch,2,.082f);
        }

        // Keep targeting signals clear even when every combat voice is occupied.
        void BossSignal(Fx fx,float gain,float pan=0)
        {
            if(muted||paused)return;
            var voice=voices[(int)Lane.Warning];
            voice.clip=effects[(int)fx];
            combatVolume.Apply(voice,gain);
            voice.panStereo=Clamp(pan,-.84f,.84f);
            voice.pitch=fx==Fx.IceLock?1.08f:1;
            voice.Play();
        }

        internal void Tick(Battle b,StageView view)
        {
            if(disposed||tick==b.Ticks)return;
            Listener=view.Listener();
            tick=b.Ticks;
            bool ice=b.Stage==20,storm=b.Stage==30;
            bool arrival=boss&&b.Boss!=null&&!arrived;
            bool incoming=!warning&&b.WarningTime>0;
            bool impact=warning&&b.WarningTime<=0;
            warning=b.WarningTime>0;
            if(!boss&&(b.BossPending||b.Boss!=null))
            {
                boss=true;
                ChangeScore(storm?"StormBoss":ice?"IceBoss":"Boss");
                duck=.61f;
                if(storm)BossSignal(Fx.StormApproach,.31f);
                else if(ice)BossSignal(Fx.IceApproach,.34f);
                else Play(Lane.Warning,Cue.BossAlert,.41f,.25,force:true);
            }
            if(arrival)
            {
                arrived=true;
                if(ice||storm)
                {
                    voices[(int)Lane.Warning].Stop();
                    Emit(storm?Fx.StormRise:Fx.IceRise,.34f,view.Position(b.Boss.id),1,6);
                }
                else Play(Lane.Warning,Cue.BossArrival,.44f,.42,force:true);
            }
            if((ice||storm)&&!surge&&b.Boss?.Visible==true&&b.Boss.hp<=b.Boss.maxHp/2)
            {
                surge=true;
                Emit(storm?Fx.StormSurge:Fx.IceSurge,.285f,view.Position(b.Boss.id),1,6);
            }
            if(muted||paused)return;
            if(incoming)
            {
                float pan=view.Pan(Field.At(b.WarningPos));
                if(storm)BossSignal(b.FocusStrike?Fx.StormFocus:Fx.StormLock,b.FocusStrike?.105f:.175f,pan);
                else if(ice)BossSignal(Fx.IceLock,.19f,pan);
                else Play(Lane.Warning,Cue.BossAlert,.21f,.45,pan,1.75f,force:true);
            }
            if((ice||storm)&&impact)
            {
                voices[(int)Lane.Warning].Stop();
                Emit(storm?Fx.StormArc:Fx.IceBarrage,.395f,Field.At(b.WarningPos),1,6);
            }
            foreach(var s in b.Shots)
                if(s.fired==tick&&s.Visible)Fire(s.source.kind,s.id,view.FiringPoint(s),s);
            foreach(var h in b.Impacts)
                if((h.damage!=0||h.explosion)&&(h.target==null||h.target.InSight))
                    Hit(h.target?.kind??Kind.HQ,view.ImpactPoint(h),h.kill,h.explosion,tick);
        }
    }
}
