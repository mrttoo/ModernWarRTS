#if BUNKOON_STEAM_QA
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        internal void CheckCapes(Vector3 travel=default)
        {
            if(Kit!=1)
            {
                if(capes!=null)throw new Exception("Unexpected cape on kit "+Kit);
                return;
            }
            if(capes?.Length!=torsos.Length)throw new Exception("Missing capes");
            var block=new MaterialPropertyBlock();
            for(int i=0;i<capes.Length;i++)
            {
                var cape=capes[i];
                cape.GetPropertyBlock(block);
                var wind=block.GetVector(Flutter);
                if(!cape.sharedMaterial.IsKeywordEnabled("COAST_CAPE")||cape.transform.parent!=torsos[i]||
                    Mathf.Abs(wind.x-phase-i*1.87f)>.001f||Mathf.Abs(wind.y-drive)>.001f)
                    throw new Exception("Incorrect cape binding "+i);
                if(travel==Vector3.zero)continue;
                var trailing=torsos[i].TransformDirection(-wind.w,0,wind.z);
                if(wind.y<.6f||Vector3.Dot(trailing.normalized,travel.normalized)>-.94f)
                    throw new Exception("Cape not trailing "+i);
            }
        }

        internal void CheckFlag(float minDrive,float maxDrive,Vector3 travel,bool twin)
        {
            if(!standard||!standard.sharedMaterial.IsKeywordEnabled("COAST_CLOTH")||
                drive<minDrive||drive>maxDrive||twin&&!towerStandard.gameObject.activeInHierarchy)
                throw new Exception("Flag rig "+kind+" drive="+drive);
            if(travel!=Vector3.zero&&Vector3.Dot(standard.transform.right,travel.normalized)<.97f)
                throw new Exception("Flag not trailing travel "+kind);
        }
    }

    sealed partial class StageView
    {
        // Run after the stills for each pack. Use the live rigs and a fixed step,
        // with a tracking camera independent of the player's viewport.
        internal void RecordFlags(StrategyMatch match,StrategyBase home,string captures,int pack,bool cape=false)
        {
            const int fps=30;
            bool ship=pack==2;
            var u=cape?match.TestSpawn(match.Tile(7,8),1,Kind.Infantry):
                match.Units.First(v=>v.team==1&&v.kind==(ship?Kind.Frigate:Kind.Tank));
            var start=u.tile;
            var end=match.Tile(start.col+1,start.row);
            var travel=end.center-start.center;
            travel.y=0;
            home.HP=home.MaxHP;
            var folder=Path.Combine(captures,cape?"capes":"wind"+pack);
            Directory.CreateDirectory(folder);
            var photo=NewCam("Standard inspection",cam.cullingMask);
            photo.enabled=false;
            var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            photo.orthographic=true;
            photo.targetTexture=rt;
            photo.aspect=16f/9;
            void Step()=>StrategyFrame(match,1f/fps,null,null,null,null,null,false);
            try
            {
                if(cape)Step();
                int duration=Mathf.CeilToInt(u.TravelTicks(end)*fps/(float)Battle.Hz);
                int stop=45+duration;
                for(int frame=0;frame<stop+(cape?45:105);frame++)
                {
                    if(frame==45)u.next=end;
                    if(u.next!=null)u.elapsed=(frame-45)*Battle.Hz/fps;
                    if(frame==stop){u.next=null;u.tile=end;u.elapsed=0;}
                    bool baseView=frame>=stop+45;
                    int id=baseView?-1-home.tile.id:u.id;
                    var a=actors[id];
                    CenterMap(a.T.position);
                    Step();
                    if(frame==40||frame==stop+40)a.model.CheckFlag(0,.05f,Vector3.zero,false);
                    if(frame==70)a.model.CheckFlag(.6f,1,travel,false);
                    if(cape)a.model.CheckCapes(frame>=70&&frame<stop?travel:Vector3.zero);
                    if(frame==stop+65)a.model.CheckFlag(0,0,Vector3.zero,pack==2);
                    var q=Quaternion.Euler(baseView?22:ship?19:30,baseView?-15:-12,0);
                    var center=a.T.position+Vector3.up*(baseView?.69f:ship?.305f:.425f);
                    if(ship&&!baseView)center+=Vector3.left*.1f;
                    photo.orthographicSize=baseView?.972f:ship?.586f:.638f;
                    if(cape)
                    {
                        q=Quaternion.Euler(21,47-30*Mathf.SmoothStep(0,1,frame/(float)stop),0);
                        center=a.T.position+Vector3.up*.361f;
                        photo.orthographicSize=.573f;
                    }
                    photo.transform.SetPositionAndRotation(center-q*Vector3.forward*9,q);
                    photo.Render();
                    RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                    RenderTexture.active=old;
                    File.WriteAllBytes(Path.Combine(folder,frame.ToString("D4")+".jpg"),pixels.EncodeToJPG(96));
                }
                u.next=start;
                for(int i=0;i<27;i++)Step();
                actors[u.id].model.CheckFlag(.6f,1,-travel,false);
                if(cape)actors[u.id].model.CheckCapes(-travel);
                Debug.Log($"DLC_FLAG_PASS {u.kind} start=45 stop={stop} post={stop+45} reversal=ok");
            }
            finally
            {
                RenderTexture.active=old;
                photo.targetTexture=null;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(photo.gameObject);
                UnityEngine.Object.Destroy(pixels);
            }
        }
    }
}
#endif
