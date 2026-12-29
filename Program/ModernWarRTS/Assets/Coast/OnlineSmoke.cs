using System;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // Dedicated-server end-to-end smoke. No player preferences or real profile
        // are used. Public runs only queue briefly and play a private friend duel.
        IEnumerator CheckOnlinePlayer()
        {
            static void Check(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Online player: "+step);
            }
            byte[] NewId()
            {
                var token=new byte[32];
                using var random=System.Security.Cryptography.RandomNumberGenerator.Create();
                random.GetBytes(token);
                return token;
            }
            SurvivalLan friend=null;
            IEnumerator Until(Func<bool> predicate,string step)
            {
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(!predicate())
                {
                    PumpSurvival();
                    friend?.Pump();
                    if(watch.Elapsed.TotalSeconds>21||lan==null||lan.Closed||friend?.Closed==true)
                        throw new InvalidOperationException($"Online {step}: {rankedMessage} {friendMessage} {lan?.Error} {friend?.Error}");
                    yield return null;
                }
                yield return null;
            }
            Time.captureFramerate=5;
            openedAt-=2;
            yield return null;yield return null;
            Tap(SurvivalKey.center);
            yield return Capture("online-start");
            Check(front==Front.Survival&&onlineTab,"online tab");
            bool local=Array.IndexOf(Environment.GetCommandLineArgs(),"-loopback")>=0;
            if(local)rankedAddress="ws://127.0.0.1:47732/play";
            Check(Endpoint(rankedAddress,out var endpoint),"address");
            Tap(RankedSearchKey.center);
            yield return Until(()=>lan?.Queued==true,"queue");
            Check(lan.Elo==1200&&lan.Games==0,"unrated start");
            yield return Capture("online-waiting");
            Tap(RankedSearchKey.center);
            Check(lan==null,"cancel");
            yield return new WaitForSecondsRealtime(.8f);
            Tap(FriendsKey.center);
            yield return Until(()=>lan?.MyCode.Length==8,"friend page");
            friend=SurvivalLan.JoinOnline(endpoint,NewId(),true);
            yield return Until(()=>friend.MyCode.Length==8,"second player");
            friendCodeInput=friend.MyCode;
            yield return Capture("online-add");
            Tap(FriendAddKey.center);
            yield return Until(()=>friend.Pending.Length==1,"request");
            friend.FriendCommand(2,lan.MyCode);
            yield return Until(()=>lan.Online.Length==1&&friend.Friends.Length==1,"accept");
            yield return Capture("online-friends");
            Tap(FriendRowAction(0,2).center);
            yield return Until(()=>lan.Blocked.Length==1&&friend.Friends.Length==0,"block");
            Tap(FriendTabKey(3).center);
            yield return Capture("online-blocked");
            Tap(FriendRowAction(0).center);
            yield return Until(()=>lan.Blocked.Length==0,"unblock");
            friend.FriendCommand(1,lan.MyCode);
            yield return Until(()=>lan.Pending.Length==1,"reverse request");
            Tap(FriendTabKey(1).center);
            yield return Capture("online-request");
            Tap(FriendRowAction(0).center);
            yield return Until(()=>lan.Online.Length==1&&friend.Friends.Length==1,"accept in game");
            Tap(FriendTabKey(0).center);
            yield return null;yield return null;
            Tap(FriendRowAction(0).center);
            yield return Until(()=>friend.Invites.Length==1,"invite");
            friend.FriendCommand(7,lan.MyCode);
            yield return Until(()=>lan.Party.Length==2,"party");
            yield return Capture("online-party");
            Tap(FriendStartKey.center);
            yield return Until(()=>strategy!=null&&friend.Match!=null,"private start");
            Check(lan.Friendly&&!lan.Ranked&&LocalSide==1&&friend.Team==2&&strategy.Owned(0)==14&&
                strategy.Owned(1)==1&&strategy.Owned(2)==1,"friend seats and ports");
            yield return Capture("online-duel");
            Tap(StrategyShopKey(0).center);
            yield return Until(()=>squad!=null&&squad.kind==Kind.Infantry,"online recruit");
            var goal=strategy.Bases[8].tile;
            StrategyRightClick(view.OnScreen(ui,goal.center));
            yield return Until(()=>squad.goal==goal&&strategy.Ticks>0,"online movement");
            friend.Dispose();friend=null;
            yield return Until(()=>strategy.Eliminated(2),"friend leave");
            Check(!strategy.Finished,"remaining neutral bases");
            LeaveStrategy();
            yield return new WaitForSecondsRealtime(.9f);
            if(local)
            {
                OpenSurvivalLobby(false);
                yield return null;yield return null;
                Tap(RankedSearchKey.center);
                yield return Until(()=>lan?.Queued==true,"second queue");
                using var third=SurvivalLan.JoinOnline(endpoint,NewId(),false);
                using var fourth=SurvivalLan.JoinOnline(endpoint,NewId(),false);
                friend=SurvivalLan.JoinOnline(endpoint,NewId(),false);
                yield return Until(()=>strategy!=null&&friend.Match!=null,"ranked start");
                Check(lan.Ranked&&strategy.PlayerCount==4&&lan.Games==0&&strategy.Owned(0)==12&&
                    strategy.Owned(LocalSide)==1,"ranked seats and ports");
                yield return Capture("online-ranked");
                friend.Dispose();friend=null;
                third.Dispose();fourth.Dispose();
                yield return Until(()=>strategy.Owned(0)==15,"ranked departures");
                LeaveStrategy();
            }
            Debug.Log("COAST_ONLINE_ENDPOINT "+endpoint.Host);
        }
    }
}