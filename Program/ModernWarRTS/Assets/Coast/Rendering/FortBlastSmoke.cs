using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void TestFortImpact(StrategyTile tile)
        {
            if(!tile.DamageFort(tile.FortHP)||tile.CoverPercent!=40)
                throw new InvalidOperationException("Destroyed cover did not become a crater");
            DelayCrater(tile,.25f);
        }

        internal void CheckRubble(StrategyTile tile,Fortification expected,int count)
        {
            var filter=forts[tile.id];
            if(!filter||!filter.gameObject.activeSelf||filter.sharedMesh!=fortMeshes[(int)expected]||
                fortBreaks.Count!=count||count>0&&!fortBreaks.Exists(b=>b.tile==tile&&b.rubble.gameObject.activeInHierarchy))
                throw new InvalidOperationException($"Fort {tile.id} expected {expected}, rubble={fortBreaks.Count}/{count}");
            Debug.Log($"FORT_STATE tile={tile.id} mesh={expected} rubble={count} fragments={flying}");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckFortBlast()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            m.RefreshVision();
            bool Open(StrategyTile t)=>t!=null&&t.Buildable&&m.Visible(t);
            StrategyTile bunker=null,trench=null;
            int best=-1;
            foreach(var t in m.Tiles)
            {
                var other=m.Tile(t.col+1,t.row);
                if(!Open(t)||!Open(other))continue;
                int score=0;
                foreach(var id in t.neighbors)if(Open(m.Tiles[id]))score++;
                foreach(var id in other.neighbors)if(Open(m.Tiles[id]))score++;
                if(score<=best)continue;
                bunker=t;trench=other;best=score;
            }
            if(bunker==null)throw new InvalidOperationException("No visible test ground");
            bunker.SetFort(Fortification.Bunker);
            trench.SetFort(Fortification.Trench);
            var point=(bunker.center+trench.center)*.5f;
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            view.CenterMap(point);
            view.StrategyCamera(ui,area);
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            void Render(int frame)
            {
                if(frame==10&&bunker.DamageFort(1))throw new InvalidOperationException("Premature destruction");
                if(frame==20)view.TestFortImpact(bunker);
                if(frame==69)view.TestFortImpact(trench);
                view.FrameDestruction(point+Vector3.up*.39f,1.27f);
                Draw(1f/30);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==24)view.CheckRubble(bunker,Fortification.Bunker,0);
                if(frame==36)
                {
                    view.CheckRubble(bunker,Fortification.Crater,1);
                    int before=view.FragmentCount;
                    Draw(0);
                    if(before==0||before!=view.FragmentCount)throw new InvalidOperationException("Paused fort fragments");
                }
                if(frame==87||frame==240)view.CheckRubble(trench,Fortification.Crater,2);
                if(frame==315)view.CheckRubble(trench,Fortification.Crater,1);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"fortBlast.f32")));
                yield return FilmSequence("fortBlast",390,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                view.CheckRubble(bunker,Fortification.Crater,0);
                view.CheckRubble(trench,Fortification.Crater,0);
                void Clean()
                {
                    if(view.FortBreaking||view.FragmentCount!=0)throw new InvalidOperationException("Stale fort effects");
                }
                Clean();
                bunker.SetFort(Fortification.Bunker);
                Draw(.02f);
                bunker.DamageFort(180);
                Draw(.02f);
                view.CheckRubble(bunker,Fortification.Crater,1);
                bunker.SetFort(Fortification.Bunker);
                Draw(.02f);
                Clean();
                var bases=m.Bases.FindAll(b=>b.team==1);
                foreach(var b in bases)b.team=0;
                m.RefreshVision();
                Draw(.02f);
                bunker.DamageFort(180);
                Draw(.02f);
                foreach(var b in bases)b.team=1;
                m.RefreshVision();
                Draw(.02f);
                view.CheckRubble(bunker,Fortification.Crater,0);
                Clean();
                trench.SetFort(Fortification.Trench);
                Draw(.02f);
                trench.DamageFort(90);
                Draw(.02f);
                view.CheckRubble(trench,Fortification.Crater,1);
                view.EndStrategy();
                Clean();
                Debug.Log($"BUNKOON_FORT_BLAST_PASS peak={peak}");
            }
            finally
            {
                sound.Muted=true;
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }
    }
}
