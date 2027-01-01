using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Coast
{
    sealed partial class StageView
    {
        internal Vector3 TestUnitScale(StrategyUnit u)=>actors[u.id].T.localScale;
        internal float TestUnitHeading(StrategyUnit u)=>actors[u.id].T.eulerAngles.y;
    }

    public sealed partial class CoastGame
    {
        // Opt-in headless player verification, isolated from normal campaign saves.
        string captures;
        IEnumerator CheckWeather()
        {
            Time.captureFramerate=30;
            GameText.Load(0);
            StrategyTests.WeatherCombat();
            var checkpoint=NewChapter(1);
            checkpoint.SetConditions(WeatherMode.Snow,Daylight.Night);
            var walker=checkpoint.Units.Find(u=>u.kind==Kind.Tank&&u.team==1);
            walker.next=checkpoint.Tiles[walker.tile.neighbors[0]];
            walker.elapsed=walker.Duration/3;
            var site=checkpoint.Bases.Find(b=>b.team==1);
            site.gold=site.Capacity;
            for(int level=2;level<=4;level++)
                if(!checkpoint.Upgrade(site,1))throw new InvalidOperationException(checkpoint.Error);
            for(int i=0;i<Battle.Hz;i++)checkpoint.TickUpgrade(site);
            var restored=NewChapter(1);
            restored.RestoreBattle(checkpoint.SaveBattle(1),1);
            var savedSite=restored.Tiles[site.tile.id].site;
            if(!savedSite.Upgrading||savedSite.queuedUpgrades!=2||savedSite.upgradeRemaining!=site.upgradeRemaining||
                savedSite.tier!=site.tier||savedSite.gold!=site.gold)
                throw new InvalidOperationException("Base upgrade checkpoint");
            if(restored.Forecast!=WeatherMode.Snow||restored.Lighting!=Daylight.Night||
                restored.Units.Find(u=>u.id==walker.id).progress!=walker.progress)
                throw new InvalidOperationException("Weather checkpoint");
            if(!checkpoint.SetAutoProduction(site,Kind.Tank,1)||!checkpoint.SetAutoProduction(site,Kind.Infantry,1))
                throw new InvalidOperationException("Automatic production cycle");
            checkpoint.ChangeAutoQuantity(site,Kind.Tank,1,1);
            site.autoProduction.Advance();
            checkpoint.SetAutoProductionPaused(site,true,1);
            var repeatSave=NewChapter(1);
            repeatSave.RestoreBattle(checkpoint.SaveBattle(1),1);
            var repeatSite=repeatSave.Tiles[site.tile.id].site;
            if(!repeatSite.autoProduction.Paused||repeatSite.autoProduction.IndexOf(Kind.Tank)!=0||repeatSite.autoProduction.Next!=Kind.Tank||
                repeatSite.autoProduction.Issued(Kind.Tank)!=1||repeatSite.autoProduction.Quantity(Kind.Tank)!=2||
                repeatSite.gold!=site.gold||repeatSite.production.Count!=site.production.Count)
                throw new InvalidOperationException("Auto-production checkpoint");
            repeatSave.SetAutoProductionPaused(repeatSite,false,1);
            if(repeatSite.autoProduction.Paused)throw new InvalidOperationException("Resume after checkpoint");
            if(repeatSite.production.Count==0)repeatSite.autoProduction.Advance();
            if(repeatSite.autoProduction.Next!=Kind.Infantry)throw new InvalidOperationException("Resumed batch");
            // Version 3 had no condition bytes after the nine header integers.
            var older=NewChapter(3);
            older.SetConditions(WeatherMode.Clear,Daylight.Day);
            var oldTank=older.Units.Find(u=>u.kind==Kind.Tank&&u.team==1);
            oldTank.next=older.Tiles[oldTank.tile.neighbors[0]];
            oldTank.elapsed=oldTank.Duration/3;
            byte[] legacy=older.SaveBattle(3);
            Array.Copy(legacy,38,legacy,36,legacy.Length-38);
            Array.Resize(ref legacy,legacy.Length-2);
            legacy[0]=3;
            var migrated=NewChapter(3);
            migrated.RestoreBattle(legacy,3);
            if(migrated.Forecast!=WeatherMode.Auto||migrated.Lighting!=Daylight.Auto||
                Mathf.Abs(migrated.Units.Find(u=>u.id==oldTank.id).progress-oldTank.progress)>.02f)
                throw new InvalidOperationException("Legacy weather checkpoint");
            Debug.Log("COAST_WEATHER_COMBAT_PASS");
            StartStrategy(0);
            if(FieldConditions.Front(strategy,0)!=FieldConditions.Front(strategy,5)||
                FieldConditions.Light(0,0)!=FieldConditions.Light(0,4))
                throw new InvalidOperationException("Environment cycle");
            yield return Capture("day");
            ToggleStrategyPause();
            yield return Capture("weather-menu");
            Tap(new Vector2(ui.W*.5f-177,ui.H*.5f-312));
            Tap(new Vector2(ui.W*.5f+177,ui.H*.5f-312));
            if(strategy.Forecast!=WeatherMode.Clear||strategy.Lighting!=Daylight.Dawn||strategy.Conditions.Speed!=97)
                throw new InvalidOperationException("Weather controls");
            Tap(StrategyResumeKey.center);
            if(strategyPaused)throw new InvalidOperationException("Resume after weather selection");
            yield return Capture("dawn");
            strategy.SetConditions(WeatherMode.Snow,Daylight.Night);
            yield return Capture("snow-night");
            strategy.SetConditions(WeatherMode.Rain,Daylight.Day);
            yield return Capture("rain");
            strategy.SetConditions(WeatherMode.Downpour,Daylight.Day);
            yield return Capture("downpour");
            ToggleView();
            if(!view.ShipView)throw new InvalidOperationException("Stern camera");
            yield return Capture("ship-rain");
            ToggleView();
            strategy.SetConditions(WeatherMode.Thunderstorm,Daylight.Night);
            sound.Muted=false;
            ToggleOrders();
            for(int i=0;i<37;i++)yield return null;
            yield return Capture("lightning");
            for(int i=0;i<28;i++)yield return null;
            bool thunder=false;
            foreach(var source in GetComponentsInChildren<AudioSource>())
                if(source.isPlaying&&source.clip&&source.clip.name=="Rumble")thunder=true;
            if(!thunder)throw new InvalidOperationException("Delayed thunder");
            sound.Muted=true;
            strategy.SetConditions(WeatherMode.Fog,Daylight.Day);
            yield return Capture("fog");
            strategy.SetConditions(WeatherMode.Clear,Daylight.Sunset);
            yield return Capture("sunset");
            LeaveStrategy();
            if(Shader.GetGlobalVector("_CoastSky")!=Vector4.zero)throw new InvalidOperationException("Title tint");
            GameText.Load(1);
            BeginSurvival(StrategyMatch.CreateTraining());
            if(strategy.Forecast!=WeatherMode.Auto||strategy.Lighting!=Daylight.Auto)
                throw new InvalidOperationException("New match weather");
            ToggleStrategyPause();
            yield return Capture("training-menu");
            Time.captureFramerate=0;
        }

        IEnumerator CheckStackScale()
        {
            var match=new StrategyMatch(false);
            match.Units.Clear();
            var center=match.Tile(10,8);
            var armor=match.TestSpawn(center,1,Kind.Tank);
            var air=match.TestSpawn(match.Tile(10,5),1,Kind.Heli);
            var ship=match.TestSpawn(match.Tile(12,0),1,Kind.Frigate);
            var solo=match.TestSpawn(match.Tile(7,8),1,Kind.Tank);
            StartStrategy(0,match);
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(match.Tile(9,7).center);
            yield return null;
            yield return null;
            var expected=new[]{view.TestUnitScale(armor),view.TestUnitScale(air),view.TestUnitScale(ship)};
            var leads=new[]{armor,air,ship};
            for(int n=2;n<=3;n++)
            {
                foreach(var lead in leads)match.TestSpawn(lead.tile,1,lead.kind);
                view.StartStrategy(match);
                view.ZoomMap(3.2f,CampaignArea.center,ui);
                view.CenterMap(match.Tile(9,6).center);
                yield return null;
                yield return null;
                for(int i=0;i<leads.Length;i++)
                    if(view.TestUnitScale(leads[i])!=expected[i]||view.StackSize(leads[i].tile,leads[i].Air)!=n)
                        throw new InvalidOperationException("Stack changed model size "+leads[i].kind);
                foreach(var a in match.Units)
                foreach(var b in match.Units)
                {
                    if(a.id>=b.id||a.tile!=b.tile)continue;
                    float gap=a.kind==Kind.Heli?1.48f:a.kind==Kind.Frigate?.57f:1.20f;
                    var d=view.StrategyPosition(a)-view.StrategyPosition(b);
                    d.y=0;
                    if(d.magnitude<gap-.002f)throw new InvalidOperationException("Stack clearance "+a.kind);
                }
            }
            foreach(var u in match.Units)
                if(u.tile==center&&view.StrategyPick(match,ui,view.StrategyPoint(ui,u))!=u)
                    throw new InvalidOperationException("Stack picking "+u.id);
            yield return Capture("tactical-full-size");
            armor.next=match.Tile(11,8);
            armor.elapsed=armor.Duration/2;
            var previous=view.StrategyPosition(solo);
            solo.tile=match.Bases[0].tile;
            ordersOnly=false;
            for(int frame=0;frame<2;frame++)
            {
                yield return null;
                var current=view.StrategyPosition(solo);
                if(Vector3.Distance(current,previous)>.105f)
                    throw new InvalidOperationException("Sudden move during formation update");
                previous=current;
            }
            if(view.TestUnitScale(armor)!=expected[0]||view.TestUnitScale(solo)!=expected[0])
                throw new InvalidOperationException("Moving or garrisoned unit changed size");
            Debug.Log("COAST_STACK_SCALE_PASS 1-3 tank, helicopter, frigate, picking, movement and garrison");
        }

        IEnumerator CheckFormationTraffic()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            m.TurretsEnabled=false;
            m.SetConditions(WeatherMode.Clear,Daylight.Day);
            for(int y=6;y<=9;y++)
                for(int x=8;x<=12;x++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var east=m.TestSpawn(m.Tile(9,8),1,Kind.Tank);
            var west=m.TestSpawn(m.Tile(10,8),1,Kind.Tank);
            var passing=m.TestSpawn(m.Tile(9,6),1,Kind.Tank);
            var parked=m.TestSpawn(m.Tile(10,6),1,Kind.Tank);
            var rotorA=m.TestSpawn(m.Tile(8,4),1,Kind.Heli);
            var rotorB=m.TestSpawn(m.Tile(9,4),1,Kind.Heli);
            var shipA=m.TestSpawn(m.Tile(12,0),1,Kind.Frigate);
            var shipB=m.TestSpawn(m.Tile(13,0),1,Kind.Frigate);
            m.HoldPosition(parked);
            StartStrategy(0,m);
            ordersOnly=false;
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(m.Tile(10,7).center);
            yield return null;
            yield return null;
            east.next=west.tile;
            west.next=east.tile;
            passing.next=parked.tile;
            rotorA.next=rotorB.tile;
            rotorB.next=rotorA.tile;
            shipA.next=shipB.tile;
            shipB.next=shipA.tile;
            int duration=east.Duration;
            float closest=100,largest=0,rotors=100,hulls=100;
            float outward=0,inward=0,slip=0,lateral=0,peakYawStep=0;
            float previousYaw=view.TestUnitHeading(east);
            float turnTravel=0;
            var last=view.StrategyPosition(east);
            int end=Mathf.Max(duration*2,Mathf.Max(rotorA.Duration,shipA.Duration))+10;
            for(int tick=1;tick<=end;tick++)
            {
                if(tick==duration+1)passing.next=m.Tile(11,6);
                m.Tick();
                yield return null;
                var p=view.StrategyPosition(east);
                // Compare sideways travel in the tank's own frame to a rigid eastward heading.
                float yaw=Mathf.DeltaAngle(0,view.TestUnitHeading(east));
                float turn=Mathf.Abs(Mathf.DeltaAngle(previousYaw,yaw));
                peakYawStep=Mathf.Max(peakYawStep,turn);
                turnTravel+=turn;
                if(tick<=duration)
                {
                    var step=p-last;
                    float angle=yaw*Mathf.Deg2Rad;
                    slip+=Mathf.Abs(step.x*Mathf.Sin(angle)+step.z*Mathf.Cos(angle));
                    lateral+=Mathf.Abs(step.z);
                    outward=Mathf.Max(outward,yaw);
                    inward=Mathf.Min(inward,yaw);
                }
                largest=Mathf.Max(largest,Vector3.Distance(p,last));
                closest=Mathf.Min(closest,Mathf.Min(Vector3.Distance(p,view.StrategyPosition(west)),
                    Vector3.Distance(view.StrategyPosition(passing),view.StrategyPosition(parked))));
                rotors=Mathf.Min(rotors,Vector3.Distance(view.StrategyPosition(rotorA),view.StrategyPosition(rotorB)));
                hulls=Mathf.Min(hulls,Vector3.Distance(view.StrategyPosition(shipA),view.StrategyPosition(shipB)));
                if(tick==duration/2)yield return Capture("formation-passing");
                last=view.StrategyPosition(east);
                previousYaw=view.TestUnitHeading(east);
            }
            float eastError=Vector3.Distance(view.StrategyPosition(east),east.tile.center);
            float passingError=Vector3.Distance(view.StrategyPosition(passing),passing.tile.center);
            Debug.Log($"COAST_TRAFFIC gap={closest:F3} step={largest:F3} rotor={rotors:F3} ship={hulls:F3} "+
                $"columns={east.tile.col},{west.tile.col},{passing.tile.col} error={eastError:F3},{passingError:F3}");
            if(rotors<1.47f||hulls<.56f||rotorA.tile.col!=9||shipA.tile.col!=13)
                throw new InvalidOperationException("Air or sea passing clearance");
            if(closest<1.19f||largest>.105f||east.tile.col!=10||west.tile.col!=9||passing.tile.col!=11||
               eastError>.11f||passingError>.11f)
                throw new InvalidOperationException("Passing lane clearance or arrival");
            Debug.Log("COAST_TRAFFIC_PASS");
            float settled=Mathf.Abs(Mathf.DeltaAngle(0,previousYaw));
            Debug.Log($"COAST_PASSING slip={slip:F3} lateral={lateral:F3} yaw={outward:F1}/{inward:F1} "+
                $"peakStep={peakYawStep:F2} totalTurn={turnTravel:F1} settled={settled:F2}");
            if(lateral<.8f||slip>lateral*.55f||outward<20||inward>-20||settled>1f)
                throw new InvalidOperationException("Tank did not follow the passing curve");
            if(peakYawStep>12||turnTravel>2*(outward-inward)+25)
                throw new InvalidOperationException("Abrupt or repeated turn while passing");
            // Turn onto a diagonal at 60 fps with one simulation tick per three frames.
            int fps=Time.captureFramerate;
            Time.captureFramerate=60;
            east.next=m.Tile(10,9);
            var direction=east.next.center-east.tile.center;
            float goal=Mathf.Atan2(-direction.z,direction.x)*Mathf.Rad2Deg;
            float heading=view.TestUnitHeading(east);
            float error=Mathf.Abs(Mathf.DeltaAngle(heading,goal)),peakStep=0;
            for(int frame=0;frame<48;frame++)
            {
                if(frame%3==0)m.Tick();
                yield return null;
                float next=view.TestUnitHeading(east);
                float remaining=Mathf.Abs(Mathf.DeltaAngle(next,goal));
                if(remaining>error+.05f)throw new InvalidOperationException("Turn reversed mid-route");
                peakStep=Mathf.Max(peakStep,Mathf.Abs(Mathf.DeltaAngle(heading,next)));
                heading=next;
                error=remaining;
            }
            Time.captureFramerate=fps;
            Debug.Log($"COAST_TURN target={goal:F1} peak step={peakStep:F3} final error={error:F3}");
            if(peakStep>6f||error>1f)throw new InvalidOperationException("Sudden or incomplete turn");
            Debug.Log("COAST_HEADING_PASS");
        }

        IEnumerator CheckStrikes()
        {
            Time.captureFramerate=30;
            GameText.Load(0);
            StrategyTests.MissileCombat();
            var checkpoint=NewChapter(1);
            var home=checkpoint.Bases.Find(b=>b.team==1);
            home.tier=4;home.gold=700;home.HP=home.MaxHP;
            if(!checkpoint.LaunchStrike(home,home.tile,1,true))throw new InvalidOperationException(checkpoint.Error);
            var restored=NewChapter(1);
            restored.RestoreBattle(checkpoint.SaveBattle(1),1);
            if(restored.strikes.Count!=1||restored.StrikeWait(1)!=150||restored.strikes[0].Impact!=8*Battle.Hz)
                throw new InvalidOperationException("Missile checkpoint");
            checkpoint.SetAutoEvacuation(1,true);
            var sentry=checkpoint.TestSpawn(home.tile,1,Kind.Infantry);
            checkpoint.HoldPosition(sentry);
            checkpoint.Tick();
            restored=NewChapter(1);
            restored.RestoreBattle(checkpoint.SaveBattle(1),1);
            var saved=restored.Units.Find(u=>u.id==sentry.id);
            if(saved?.fireOrigin?.id!=home.tile.id||saved.strikeUntil!=restored.strikes[0].Impact||!saved.HoldingPosition)
                throw new InvalidOperationException("Missile evacuation checkpoint");
            Debug.Log("COAST_EVACUATION_SAVE_PASS");
            while(!checkpoint.Finished&&checkpoint.Ticks<checkpoint.strikes[0].Impact+5*Battle.Hz)checkpoint.Tick();
            var aircraft=checkpoint.TestSpawn(home.tile,1,Kind.Heli);
            checkpoint.HoldPosition(aircraft);
            checkpoint.Tick();
            restored=NewChapter(1);
            restored.RestoreBattle(checkpoint.SaveBattle(1),1);
            var flying=restored.Units.Find(u=>u.id==aircraft.id);
            if(restored.FalloutAt(restored.Tiles[home.tile.id])?.FalloutEnd!=checkpoint.strikes[0].FalloutEnd||
                flying?.fireOrigin?.id!=home.tile.id||!flying.HoldingPosition||flying.next==null)
                throw new InvalidOperationException("Fallout checkpoint");
            for(int i=0;i<10*Battle.Hz;i++)restored.Tick();
            if(flying.hp<=0||restored.FalloutAt(flying.Location)!=null)
                throw new InvalidOperationException("Continue fallout escape after loading");
            Debug.Log("COAST_FALLOUT_SAVE_PASS");
            foreach(bool tactical in new[]{false,true})
            {
                StartStrategy(0,new StrategyMatch(false));
                workshop.tier=tactical?4:3;
                workshop.gold=workshop.Capacity;
                workshop.HP=workshop.MaxHP;
                if(tactical)strategy.SetConditions(WeatherMode.Downpour,Daylight.Day);
                var tile=strategy.Tile(12,8);
                strategy.TestSpawn(tile,1,Kind.Heli);
                strategy.Tick();
                yield return null;
                yield return null;
                var point=view.OnScreen(ui,tile.center);
                ui.pointer=StrikeSlot(true).center;
                string name=tactical?"tactical":"ballistic";
                yield return Capture(name+"-base");
                Tap(StrikeSlot(true).center);
                ui.pointer=point;
                if(!TargetingStrike)throw new InvalidOperationException("Arm "+name);
                if(tactical)
                {
                    yield return Capture(name+"-forecast");
                    if(strategy.strikes.Count!=0||confirmedStrike!=null||strategy.FalloutAt(tile)!=null)
                        throw new InvalidOperationException("Hover must not arm or fire a strike");
                    Tap(point);
                    if(strategy.strikes.Count!=0||!TargetingStrike)throw new InvalidOperationException("Confirm tactical");
                }
                yield return Capture(name+"-target");
                Tap(point);
                if(strategy.strikes.Count!=1||strategy.strikes[0].target!=tile||workshop.rallyPoint!=null)
                    throw new InvalidOperationException("Launch "+name);
                int due=strategy.strikes[0].Impact;
                yield return null;
                if(view.FollowingStrike)throw new InvalidOperationException("Planning camera locked");
                var camera=Camera.main;
                var original=camera.transform.position;
                ordersOnly=false;
                yield return Capture(name+"-launch");
                if(StrategyRate!=1)
                    throw new InvalidOperationException("Local strike speed "+name);
                if(!view.FollowingStrike||camera.orthographic||view.FollowingNuke!=tactical)
                    throw new InvalidOperationException("Strike camera "+name);
                while(strategy.Ticks<strategy.strikes[0].start+Battle.Hz)strategy.Tick();
                yield return Capture(name+"-ascent");
                while(strategy.Ticks<due-MissileStrike.Flight(tactical)*Battle.Hz/2)strategy.Tick();
                yield return Capture(name+"-apex");
                strategyFast=true;
                if(StrategyRate!=2)throw new InvalidOperationException("Strike changed manual speed");
                strategyFast=false;
                var course=(tile.center-strategy.strikes[0].origin.center).normalized;
                if(Vector3.Dot(camera.transform.forward,course)<.8f)
                    throw new InvalidOperationException("Missile heading "+name);
                while(strategy.Ticks<due-2*Battle.Hz)strategy.Tick();
                yield return Capture(name+"-flight");
                while(strategy.Ticks<due-Battle.Hz/2)strategy.Tick();
                yield return Capture(name+"-descent");
                while(strategy.Ticks<due+Battle.Hz/2)strategy.Tick();
                yield return Capture(name+"-impact");
                if(StrategyRate!=1)
                    throw new InvalidOperationException("Impact speed "+name);
                if(!view.FollowingStrike||Mathf.Abs(view.ImpactAge-.5f)>.01f)throw new InvalidOperationException("Impact clock");
                if(!tactical)
                {
                    var keyboard=InputSystem.AddDevice<Keyboard>();
                    try
                    {
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                        InputSystem.Update();
                        StrategyInput();
                        if(strategyPaused||view.FollowingStrike)throw new InvalidOperationException("Skip strike");
                    }
                    finally{InputSystem.RemoveDevice(keyboard);}
                }
                else
                {
                    while(strategy.Ticks<due+Battle.Hz*3/2)strategy.Tick();
                    yield return Capture(name+"-cloud");
                    while(strategy.Ticks<due+4*Battle.Hz)strategy.Tick();
                }
                yield return Capture(name+"-return");
                if(view.FollowingStrike||!camera.orthographic||Vector3.Distance(original,camera.transform.position)>.01f)
                    throw new InvalidOperationException("Camera restore "+name);
                while(!strategy.Finished&&strategy.Ticks<due+6*Battle.Hz)strategy.Tick();
                view.ZoomMap(tactical?1.65f:2.3f,CampaignArea.center,ui);
                view.CenterMap(tile.center);
                view.StrategyCamera(ui,CampaignArea);
                ui.pointer=view.OnScreen(ui,tile.center);
                yield return Capture(name+"-aftermath");
                if(tactical)
                {
                    foreach(int elapsed in new[]{14,25})
                    {
                        while(!strategy.Finished&&strategy.Ticks<due+elapsed*Battle.Hz)strategy.Tick();
                        yield return Capture(name+"-wind"+elapsed);
                    }
                }
                StartStrategy(0,StrategyTests.MissileEncounter(tactical?3:2));
                if(strategy.strikes.Count!=1||strategy.strikes[0].team!=2||strategy.strikes[0].tactical!=tactical)
                    throw new InvalidOperationException("Enemy AI strike "+name);
                if(tactical)
                {
                    var target=strategy.strikes[0].target;
                    var slowGun=strategy.TestSpawn(target,1,Kind.Artillery);
                    var secondGun=strategy.TestSpawn(target,1,Kind.Artillery);
                    var ship=strategy.TestSpawn(strategy.Tile(12,0),1,Kind.Frigate);
                    strategy.Tick();
                    view.StartStrategy(strategy);
                    view.FollowShip(ship);
                    ordersOnly=false;
                    float volume=AudioListener.volume;
                    AudioListener.volume=0;
                    sound.Muted=sound.RadioMuted=false;
                    sound.SetPaused(false);
                    for(int frame=0;frame<14;frame++)yield return null;
                    var warningPoint=nukePanel.position+new Vector2(68,22);
                    if(!view.ShipView||OnBoard(warningPoint)||ui.At(warningPoint)==null)
                        throw new InvalidOperationException("Incoming warning input");
                    Tap(warningPoint);
                    yield return Capture("tactical-escape-routes");
                    sound.Muted=sound.RadioMuted=true;
                    AudioListener.volume=volume;
                    if(!view.LateEvacuation(slowGun))throw new InvalidOperationException("Missing artillery danger marker");
                    Debug.Log("COAST_ESCAPE_ROUTES_PASS at risk "+view.LateEvacuationCount);
                    if(view.ShipView||!baseSelected||Vector2.Distance(view.OnScreen(ui,target.center),CampaignArea.center)>15)
                        throw new InvalidOperationException("Warning did not center impact or changed selection");
                    var reserved=slowGun.next;
                    Tap(RiskSelectionKey.center);
                    yield return Capture("tactical-risk-selection");
                    if(pickedUnits.Count!=2||!pickedUnits.Contains(slowGun)||!pickedUnits.Contains(secondGun)||
                        RallySelected||slowGun.next!=reserved)
                        throw new InvalidOperationException("Expected only the two threatened guns, still evacuating");
                    Debug.Log("COAST_NUKE_SELECTION_PASS focus from ship, two at risk, orders retained");
                    int before=slowGun.elapsed;
                    strategy.Tick();
                    if(slowGun.elapsed!=before+1||slowGun.next!=reserved)
                        throw new InvalidOperationException("Artillery evacuation speed changed");
                    Debug.Log("COAST_NORMAL_SPEED_PASS");
                }
                while(strategy.Ticks<strategy.strikes[0].Impact-2*Battle.Hz)strategy.Tick();
                ordersOnly=false;
                yield return Capture(name+"-enemy-warning");
                if(view.FollowingStrike||StrategyRate!=1)throw new InvalidOperationException("Enemy took camera "+name);
                StartStrategy(0,StrategyTests.EvacuationDrill(tactical));
                yield return Capture(name+"-evacuation-start");
                var warning=strategy.strikes[0];
                while(strategy.Ticks<warning.Impact-1)strategy.Tick();
                // The paused smoke test advances simulation ticks without render
                // time. Rebind actors at their current positions before capture.
                view.StartStrategy(strategy);
                yield return Capture(name+"-evacuation-exit");
                strategy.Tick();
                for(int i=1;i<=3;i++)
                    if(strategy.Units[i].hp!=strategy.Units[i].Spec.hp||warning.DamageAt(strategy.Units[i].Location)>0)
                        throw new InvalidOperationException("AI evacuation "+name);
                Debug.Log("COAST_EVACUATION_PASS "+name+" tank, repair, infantry");
                StartStrategy(0,StrategyTests.EvacuationDrill(tactical,player:true));
                strategy.SetCampaignLevel(1); // Keep the next enemy offensive outside the return check.
                strategy.HoldPosition(strategy.Units[1]);
                yield return Capture(name+"-player-manual");
                if(strategy.AutoEvacuation(LocalSide))throw new InvalidOperationException("Manual default");
                if(!tactical)
                {
                    Tap(EvacuationKey.center);
                    if(!strategy.AutoEvacuation(LocalSide))throw new InvalidOperationException("Enable evacuation");
                }
                warning=strategy.strikes[0];
                while(strategy.Ticks<warning.Impact-1)strategy.Tick();
                view.StartStrategy(strategy);
                yield return Capture(name+"-player-auto");
                if(tactical)for(int i=1;i<=3;i++)
                    if(strategy.IncomingDose(warning,strategy.Units[i].Location)>0)
                        throw new InvalidOperationException("Still in forecast at impact");
                strategy.Tick();
                for(int i=1;i<=3;i++)
                    if(strategy.Units[i].hp!=strategy.Units[i].Spec.hp||warning.DamageAt(strategy.Units[i].Location)>0)
                        throw new InvalidOperationException("Player evacuation "+name);
                int returnTime=tactical?MissileStrike.FalloutSeconds+18:11;
                for(int i=0;i<returnTime*Battle.Hz;i++)strategy.Tick();
                var tank=strategy.Units[1];
                var truck=strategy.Units[2];
                var builder=strategy.Units[3];
                if(!tank.HoldingPosition||tank.tile!=warning.target||tank.next!=null||
                   truck.tile!=strategy.Tile(11,8)||truck.next!=null||builder.tile!=strategy.Tile(9,8)||
                   builder.building!=Fortification.Bunker&&builder.tile.fort!=Fortification.Bunker)
                    throw new InvalidOperationException("Return after "+name);
                view.StartStrategy(strategy);
                yield return Capture(name+"-player-return");
                Debug.Log("COAST_RETURN_PASS "+name+" hold, idle, construction");
                if(!tactical)Tap(EvacuationKey.center);
                if(strategy.AutoEvacuation(LocalSide))throw new InvalidOperationException("Disable evacuation");
                Debug.Log("COAST_PLAYER_EVACUATION_PASS "+name+(tactical?" automatic":" off/on/off"));
            }
            StartStrategy(0,new StrategyMatch(false));
            strategy.strikes.Add(new MissileStrike(1,strategy.Bases[0].tile,strategy.Tile(16,8),false,0));
            strategy.strikes.Add(new MissileStrike(2,strategy.Bases[4].tile,strategy.Tile(8,9),true,0));
            ordersOnly=false;
            for(int i=0;i<2*Battle.Hz;i++)strategy.Tick();
            yield return Capture("tactical-counter-warning");
            if(!view.FollowingStrike||view.FollowingNuke)
                throw new InvalidOperationException("Incoming warning must preserve the player's camera");
            Tap(nukePanel.position+new Vector2(100,64));
            yield return null;
            yield return null;
            if(view.FollowingStrike||!CampaignArea.Contains(view.OnScreen(ui,strategy.Tile(8,9).center)))
                throw new InvalidOperationException("Warning click during friendly strike");
            Debug.Log("COAST_COUNTER_FOCUS_PASS");
            yield return CheckStackScale();
            yield return CheckFormationTraffic();
        }

        IEnumerator CheckPlayer()
        {
            captures=Path.Combine(Application.dataPath,"..","Verification");
            Directory.CreateDirectory(captures);
            var camera=Camera.main;
            var rt=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            camera.targetTexture=rt;
            var canvas=FindAnyObjectByType<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;
            canvas.planeDistance=1;
            Debug.Log("COAST_SMOKE "+Screen.width+"x"+Screen.height+" "+SystemInfo.graphicsDeviceType);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-warAudioTest")>=0)
            {
                lodBenchmark=true;
                sound.CheckWarAudio(view.WarCamera(true));
                yield return null;
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-lessonTest")>=0)
            {
                Time.captureFramerate=30;
                GameText.Load(0);
                openedAt-=2;
                yield return CheckGuidedInputs();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_GUIDED_INPUT_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-volumeTest")>=0)
            {
                GameText.Load(0);
                openedAt-=2;
                yield return CheckVolumePanel();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-trainingEaseTest")>=0)
            {
                GameText.Load(0);
                openedAt-=2;
                yield return null;
                yield return null;
                Tap(TrainingKey.center);
                yield return null;
                yield return null;
                if(front!=Front.Training||trainingLevel!=1)
                    throw new InvalidOperationException("First training session should start at level one");
                yield return Capture("training-easy");
                Tap(RoomActionKey.center);
                if(strategy.TrainingLevel!=1||strategy.Bases[0].Income!=10||
                    strategy.Bases.Exists(b=>b.team>1&&b.Income!=2))
                    throw new InvalidOperationException("Training difficulty did not carry into battle");
                yield return CheckTrainingProgression();
                Debug.Log("COAST_TRAINING_EASY_PASS");
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-campaignEaseTest")>=0)
            {
                GameText.Load(0);
                BriefMission(0);
                yield return null;
                yield return null;
                Tap(CampaignLevelButton(5).center);
                yield return null;
                Tap(CampaignLevelButton(1).center);
                yield return Capture("campaign-easy");
                Tap(AcceptKey.center);
                if(briefing||strategy.CampaignLevel!=1||strategy.Bases[0].Income!=10||strategy.Bases[4].Income!=2)
                    throw new InvalidOperationException("Campaign difficulty did not carry into battle");
                yield return CheckCampaignLevelRetry();
                Debug.Log("COAST_CAMPAIGN_EASY_PASS");
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
#if BUNKOON_STEAM_QA
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-storeCapture")>=0)
            {
                yield return RecordStoreFootage();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("BUNKOON_STORE_CAPTURE_OK");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-steamTest")>=0)
            {
                yield return CheckSteam();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_STEAM_PASS");
                Application.Quit(0);
                yield break;
            }
#endif
            bool trafficOnly=Array.IndexOf(Environment.GetCommandLineArgs(),"-trafficTest")>=0;
            if(trafficOnly||Array.IndexOf(Environment.GetCommandLineArgs(),"-strikeTest")>=0)
            {
                if(trafficOnly)
                {
                    Time.captureFramerate=30;
                    GameText.Load(0);
                    yield return CheckStackScale();
                    yield return CheckFormationTraffic();
                }
                else yield return CheckStrikes();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                if(!trafficOnly)Debug.Log("COAST_STRIKES_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-weatherTest")>=0)
            {
                yield return CheckWeather();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_WEATHER_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fortTest")>=0)
            {
                yield return CheckFortifications();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_FORT_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-radioTest")>=0)
            {
                openedAt-=2;
                sound.RadioMuted=false;
                yield return Capture("radio-title");
                lodBenchmark=true;
                yield return CheckRadio();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_RADIO_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-forestTest")>=0)
            {
                lodBenchmark=true;
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-damageTest")>=0)yield return CheckForestDamage();
                else yield return CheckForestFire();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fortBlastTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckFortBlast();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-collapseTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckPostCollapse();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-casualtyTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckInfantryFalls();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-shipwreckTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckShipwreck();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-crashTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckCrashSequence();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-wreckTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckArmorWrecks();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-heavyTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckHeavyGuns();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hybridTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckHybrid();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-salvoTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckSalvos();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-mortarTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckMortars();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-flakTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckFlak();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-navalTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckDeckGuns();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-airgunTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckAirGuns();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-rifleTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckRifles();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-impactTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckSurfaceImpacts();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-missileTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckMissiles();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-cannonTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckCannons();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-weaponsTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckWeaponAudio();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-spatialTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckSpatialAudio();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-movementTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckMovement();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-debrisTest")>=0)
            {
                lodBenchmark=true;
                yield return CheckDebris();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_DEBRIS_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-combatPerf")>=0)
            {
                lodBenchmark=true;
                Application.targetFrameRate=-1;
                yield return CheckMassCombat(camera);
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_COMBAT_PERF_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-lodTest")>=0)
            {
                lodBenchmark=true;
                Application.targetFrameRate=-1;
                yield return CheckLod(camera);
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_LOD_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-accountTest")>=0)
            {
                yield return CheckAccountPlayer();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_ACCOUNT_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-onlineTest")>=0)
            {
                yield return CheckOnlinePlayer();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_ONLINE_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-survivalTest")>=0)
            {
                yield return CheckSurvivalPlayer();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_SURVIVAL_PASS");
                Application.Quit(0);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-strategyTest")>=0)
            {
                yield return CheckStrategy();
                camera.targetTexture=null;
                rt.Release();Destroy(rt);
                Debug.Log("COAST_STRATEGY_PASS");
                Application.Quit(0);
                yield break;
            }
            openedAt-=2;
            bool frontTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-frontTest")>=0;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-titleMotion")>=0)
            {
                yield return FilmTitle();
            }
            if(frontTest)yield return new WaitForSeconds(1.2f);
            yield return Capture("title");
            if(frontTest)
            {
                if(!titleLogo||titleLogo.name!="Bunkoon"||Application.productName!="Bunkoon")
                    throw new InvalidOperationException("Title logo or product name");
                Debug.Log($"BUNKOON_LOGO {titleLogo.width}x{titleLogo.height}");
                yield return new WaitForSeconds(2.35f);
                yield return Capture("title-flyby");
            }
            Back();
            yield return Capture("quit-dialog");
            if(!quitPrompt)throw new InvalidOperationException("Quit dialog");
            Back();
            yield return null;
            yield return null;
            Tap(StrategyKey.center);
            if(!briefing||strategy==null)throw new InvalidOperationException("Campaign entry");
            if(frontTest)
            {
                var portrait=view.Commander();
                if(!portrait||portrait.width!=portrait.height||portrait.width<256)
                    throw new InvalidOperationException("Commander illustration");
                yield return Capture("commander-briefing");
                ToggleTutorial();
                AcceptMission();
                if(!tutorialActive||view.Commander()!=portrait)throw new InvalidOperationException("Tutorial portrait");
                yield return Capture("commander-tutorial");
                EndLesson();
                RepeatMission();
                Debug.Log("COAST_COMMANDER_PASS "+portrait.name+" "+portrait.width);
            }
            yield return null;
            yield return null;
            Tap(BriefBack.center);
            if(strategy!=null||front!=Front.Title)throw new InvalidOperationException("Return to title");
            Debug.Log("COAST_TITLE_PASS");
            camera.targetTexture=null;
            rt.Release();Destroy(rt);
            Debug.Log("COAST_PLAYER_PASS");
            Application.Quit(0);
        }
        IEnumerator FilmPatrol(int frames)
        {
            yield return FilmSequence("motion901",frames,_=>AdvanceStrategy(1f/30));
            accumulator=0;
            Debug.Log("COAST_MOTION 901 frames="+frames);
        }

        static float RecordBlock(BinaryWriter output=null)
        {
            int size=AudioRenderer.GetSampleCountForCaptureFrame()*2;
            using var buffer=new NativeArray<float>(size,Allocator.Temp);
            if(!AudioRenderer.Render(buffer))throw new InvalidOperationException("Audio capture failed");
            float maximum=0;
            for(int j=0;j<size;j++)
            {
                maximum=Mathf.Max(maximum,Mathf.Abs(buffer[j]));
                output?.Write(buffer[j]);
            }
            return maximum;
        }

        IEnumerator FilmTitle()
        {
            var sources=GetComponentsInChildren<AudioSource>();
            var missing=new System.Collections.Generic.HashSet<string>
                {"Treads","Diesel","Boot","Gravel","Rotor","Turbine","Flyby","Surf","Wake"};
            int diesels=0,wakeVertices=0;
            float wakeLeft=1,wakeRight=-1;
            float left=1,right=-1,peak=0;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var output=new BinaryWriter(File.Create(Path.Combine(captures,"convoy.f32")));
                sound.Muted=false;
                yield return FilmSequence("convoy",240,_=>{},()=>
                {
                    peak=Mathf.Max(peak,RecordBlock(output));
                    wakeVertices=Math.Max(wakeVertices,view.TestWakeVertices);
                    int engines=0;
                    foreach(var source in sources)
                    {
                        if(!source.isPlaying||source.mute||source.volume<=.001f||!source.clip)continue;
                        missing.Remove(source.clip.name);
                        if(source.clip.name=="Diesel")engines++;
                        if(source.clip.name=="Wake")
                        {
                            wakeLeft=Mathf.Min(wakeLeft,source.panStereo);
                            wakeRight=Mathf.Max(wakeRight,source.panStereo);
                        }
                        if(source.clip.name!="Flyby")continue;
                        left=Mathf.Min(left,source.panStereo);
                        right=Mathf.Max(right,source.panStereo);
                    }
                    diesels=Math.Max(diesels,engines);
                });
                Debug.Log($"BUNKOON_FLEET wake={wakeVertices} diesels={diesels} wakePan={wakeLeft}..{wakeRight}");
                if(diesels<2||wakeVertices<=600||wakeRight-wakeLeft<.1f)
                    throw new InvalidOperationException("Title ship movement and audio");
                Debug.Log($"BUNKOON_MOTION 240 frames rate={AudioSettings.outputSampleRate} peak={peak} pan={left}..{right} missing={string.Join(",",missing)}");
                if(missing.Count>0||peak<.01f||peak>=1||left>=0||right<=0)
                    throw new InvalidOperationException("Title motion audio");
                foreach(bool mute in new[]{true,false})
                {
                    sound.Muted=mute;
                    float level=0;
                    for(int i=0;i<10;i++)
                    {
                        yield return null;
                        float block=RecordBlock();
                        if(i>=5)level=Mathf.Max(level,block);
                    }
                    if(mute?level>.0001f:level<.005f)throw new InvalidOperationException("Title mute "+mute+" peak "+level);
                }
                Debug.Log("BUNKOON_TITLE_AUDIO_PASS");
            }
            finally
            {
                sound.Muted=true;
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }

        IEnumerator FilmSequence(string name,int frames,Action<int> advance,Action record=null,Action<int> lens=null)
        {
            var folder=Path.Combine(captures,name);
            Directory.CreateDirectory(folder);
            var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var cam=Camera.main;
            var wait=new WaitForEndOfFrame();
            for(int frame=0;frame<frames;frame++)
            {
                advance(frame);
                yield return null;
                yield return wait;
                record?.Invoke();
                lens?.Invoke(frame);
                Canvas.ForceUpdateCanvases();
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=cam.targetTexture;
                tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(folder,frame.ToString("D4")+".jpg"),tex.EncodeToJPG(96));
            }
            Destroy(tex);
        }
        void Tap(Vector2 point)
        {
            Press(point);Release(point);
        }
        IEnumerator Capture(string name)
        {
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            var cam=Camera.main;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var old=RenderTexture.active;
            RenderTexture.active=cam.targetTexture;
            var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            tex.Apply();
            RenderTexture.active=old;
            File.WriteAllBytes(Path.Combine(captures,name+".png"),tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("COAST_CAPTURE "+name);
        }
    }
}
