using System;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator CheckFortifications()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=4;x<=10;x++)
                for(int y=8;y<=10;y++)
                    if(m.Tile(x,y).site==null)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var trench=m.TestSpawn(m.Tile(5,9),1,Kind.Infantry);
            var bunker=m.TestSpawn(m.Tile(6,9),1,Kind.Infantry);
            var crater=m.TestSpawn(m.Tile(7,9),1,Kind.Infantry);
            var enemy=m.TestSpawn(m.Tile(9,9),2,Kind.Artillery);
            m.RefreshVision();
            StartStrategy(0,m);
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(bunker.Position);
            PickUnit(trench);
            yield return Capture("fort-plain");
            Tap(RefillKey.center);
            if(trench.building!=Fortification.Trench)throw new InvalidOperationException("Trench button");
            PickUnit(bunker);
            yield return null;yield return null;
            Tap(EnterBaseKey.center);
            if(bunker.building!=Fortification.Bunker)throw new InvalidOperationException("Bunker button");
            ToggleOrders();
            m.Tick();
            if(!crater.Sheltered||enemy.lastVictim!=crater)throw new InvalidOperationException("Artillery impact");
            m.SetHoldFire(enemy,true);
            yield return new WaitForSeconds(.8f);
            while(m.Ticks<5*Battle.Hz)m.Tick();
            toast=null;
            yield return Capture("fort-work");
            while(m.Ticks<8*Battle.Hz)m.Tick();
            if(!trench.Sheltered||!bunker.Sheltered)throw new InvalidOperationException("Construction");
            yield return Capture("fort-complete");
            PickUnit(crater);
            yield return Capture("fort-crater");
            // Clear the occupants to inspect all three structures without labels or health bars.
            foreach(var u in new[]{trench,bunker,crater})u.tile=m.Tile(u.tile.col,10);
            m.RefreshVision();
            ClearCommand();
            for(int i=0;i<16;i++)yield return null;
            yield return Capture("fort-empty");

            // Fire three real shells at the bunker. Its empty neighbouring trench
            // takes half damage. Both must disappear on the same impact.
            trench.tile=m.Tile(3,9);
            crater.tile=m.Tile(3,10);
            bunker.tile=m.Tile(6,9);
            enemy.tile=m.Tile(8,9);
            m.RefreshVision();
            PickUnit(bunker);
            m.SetHoldFire(enemy,false);
            yield return new WaitForSeconds(.35f);
            for(int shot=1;shot<=3;shot++)
            {
                int fireTick=Math.Max(m.Ticks+1,enemy.ready);
                while(m.Ticks<fireTick)m.Tick();
                var center=m.Tile(6,9);
                var neighbor=m.Tile(5,9);
                if(enemy.lastVictim!=bunker||center.FortHP!=180-shot*60||neighbor.FortHP!=90-shot*30)
                    throw new InvalidOperationException("Direct and splash damage "+shot);
                Debug.Log($"COAST_FORT_IMPACT {shot} {center.fort}={center.FortHP} {neighbor.fort}={neighbor.FortHP}");
                yield return new WaitForSeconds(.95f);
                if(shot==2)yield return Capture("fort-damaged");
            }
            if(m.Tile(6,9).fort!=Fortification.Crater||m.Tile(5,9).fort!=Fortification.Crater)
                throw new InvalidOperationException("Collapsed defenses");
            yield return Capture("fort-collapse");

            m=StrategyTests.CraterDrill(out var squad);
            StartStrategy(0,m);
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(m.Tile(8,9).center);
            while(m.Ticks<Battle.Hz+1)m.Tick();
            if(squad.coverPost!=m.Tile(8,9))throw new InvalidOperationException("AI crater order");
            ClearCommand();
            ToggleOrders();
            while(m.Ticks<2*Battle.Hz){m.Tick();yield return null;}
            yield return Capture("ai-crater-approach");
            while(m.Ticks<5*Battle.Hz){m.Tick();yield return null;}
            // Let the model catch up to the hex before sampling a stationary volley.
            yield return new WaitForSeconds(.35f);
            int shots=squad.shots;
            while(m.Ticks<6*Battle.Hz&&squad.shots==shots)m.Tick();
            if(!squad.Sheltered||squad.shots==shots)throw new InvalidOperationException("AI crater fire");
            yield return Capture("ai-crater-fire");
            Debug.Log("COAST_AI_COVER_PASS "+squad.tile.fort+" shots="+squad.shots);

            m=StrategyTests.CoverDrill();
            var guard=m.TestSpawn(m.Tile(18,10),2,Kind.Infantry);
            m.TestSpawn(m.Tile(13,10),2,Kind.Infantry);
            m.TestSpawn(m.Tile(15,10),1,Kind.Infantry);
            while(m.Ticks<5*Battle.Hz)m.Tick();
            if(!guard.Sheltered||guard.tile.fort!=Fortification.Trench)
                throw new InvalidOperationException("AI defensive trench");
            StartStrategy(0,m);
            ClearCommand();
            view.ZoomMap(3.2f,CampaignArea.center,ui);
            view.CenterMap(m.Tile(17,10).center);
            yield return Capture("ai-trench");
        }
    }
}
