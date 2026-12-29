using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void CheckPost(StrategyBase site,bool rubble,int detonations)
        {
            var actor=actors[-1-site.tile.id];
            var bursts=actor.failure?.fired??0;
            if(actor.model.IsRuin!=rubble||bursts!=detonations)
                throw new InvalidOperationException($"Command post hp={site.HP} team={site.team} ruin={actor.model.IsRuin} bursts={bursts}");
            Debug.Log($"POST_STATE team={site.team} HP={site.HP} ruin={rubble} bursts={bursts} debris={flying}");
        }

        internal void TestPostSkins()
        {
            for(int style=0;style<=4;style++)
            {
                if(style==1||style==2)continue;
                for(int tier=1;tier<=4;tier++)
                {
                    var m=new UnitModel(Kind.HQ,false,tier,paint,true,style);
                    m.Root.transform.SetParent(root,false);
                    m.StrategyLivery(1,style);
                    m.SetPostCondition(false);
                    m.AimDefense(true,null,0);
                    float initial=m.Muzzle.y;
                    m.BreakPost(true);
                    m.CollapsePost(1.7f);
                    m.CollapsePost(3);
                    if(m.Muzzle.y>=initial)throw new InvalidOperationException("Floating defense gun");
                    m.RestorePost();
                    if(m.IsRuin||Mathf.Abs(initial-m.Muzzle.y)>.001f)throw new InvalidOperationException("Post recovery");
                    m.Root.SetActive(false);
                    UnityEngine.Object.Destroy(m.Root);
                }
            }
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckPostCollapse()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            var site=m.Bases.Find(b=>b.team==1);
            site.tier=3;
            site.HP=site.MaxHP;
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            view.CenterMap(site.tile.center);
            view.StrategyCamera(ui,area);
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            void Render(int frame)
            {
                if(frame==23){site.HP=0;site.hitUntil=m.Ticks+80;}
                float t=Mathf.SmoothStep(0,1,(frame-30)/62f);
                view.FrameDestruction(site.tile.center+Vector3.up*(.62f-.34f*t),1.47f+.22f*t);
                Draw(1f/30);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==1)
                {
                    view.CheckPost(site,false,0);
                    foreach(var b in m.Bases)if(b.team==0)view.CheckPost(b,false,0);
                }
                if(frame==42)
                {
                    view.CheckPost(site,true,2);
                    int pieces=view.FragmentCount;
                    Draw(0);
                    view.CheckPost(site,true,2);
                    if(view.FragmentCount!=pieces)throw new InvalidOperationException("Paused debris");
                }
                if(frame==125||frame==278)
                {
                    view.CheckPost(site,true,6);
                    if(view.WreckCount==0)throw new InvalidOperationException("No lasting rubble");
                }
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"collapse.f32")));
                yield return FilmSequence("collapse",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                Draw(5);
                view.CheckPost(site,true,0);
                if(view.FragmentCount!=0||view.PostCollapsing)throw new InvalidOperationException("Expired debris");
                site.HP=5;
                Draw(.02f);
                view.CheckPost(site,false,0);
                site.HP=0;
                Draw(.03f);
                Draw(3.1f);
                view.CheckPost(site,true,6);
                site.team=2;
                site.ResetDefense();
                Draw(.02f);
                view.CheckPost(site,false,0);
                view.EndStrategy();
                if(view.FragmentCount!=0||view.PostCollapsing)throw new InvalidOperationException("Post cleanup");
                view.TestPostSkins();
                Debug.Log($"BUNKOON_COLLAPSE_PASS tiers=4 styles=3 peak={peak}");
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
