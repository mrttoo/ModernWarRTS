using System;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // Only test credentials generated for this run. Never read or save PlayerPrefs.
        IEnumerator CheckAccountPlayer()
        {
            static void Verify(bool ok,string step)
            {
                if(!ok)throw new InvalidOperationException("Account UI: "+step);
            }
            byte[] Secret()
            {
                var b=new byte[32];
                using var rng=System.Security.Cryptography.RandomNumberGenerator.Create();
                rng.GetBytes(b);
                return b;
            }
            Time.captureFramerate=5;
            openedAt-=2;
            yield return null;yield return null;
            Tap(SurvivalKey.center);
            yield return Capture("account-guest");
            bool local=Array.IndexOf(Environment.GetCommandLineArgs(),"-loopback")>=0;
            if(local)rankedAddress="ws://127.0.0.1:47732/play";
            Verify(Endpoint(rankedAddress,out var endpoint),"endpoint");
            ReadRating();
            using var other=SurvivalLan.JoinOnline(endpoint,Secret(),true);
            IEnumerator Wait(Func<bool> ready,string step)
            {
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(!ready())
                {
                    PumpSurvival();
                    other.Pump();
                    if(timer.Elapsed.TotalSeconds>25||other.Closed)
                        throw new InvalidOperationException("Account "+step+" "+accountMessage+" "+rankedMessage+" "+other.Error);
                    yield return null;
                }
                yield return null;yield return null;
            }
            Tap(FriendsKey.center);
            yield return Wait(()=>lan?.MyCode.Length==8&&other.MyCode.Length==8,"guest and friend");
            string original=lan.MyCode;
            SocialAction(1,other.MyCode);
            yield return Wait(()=>other.Pending.Length==1,"request");
            other.FriendCommand(2,original);
            yield return Wait(()=>lan.Friends.Length==1,"accept");
            LobbyBack();
            yield return new WaitForSecondsRealtime(.6f);
            Tap(AccountRegisterKey.center);
            yield return null;yield return null;
            Verify(accountOpen&&accountRegister,"signup dialog");
            string name="pilot_"+Guid.NewGuid().ToString("N").Substring(0,8);
            string password=Convert.ToBase64String(Secret());
            foreach(char c in name)AccountText(c);
            Tap(AccountFieldKey(1).center);
            InsertAccountText(password);
            Tap(AccountFieldKey(2).center);
            InsertAccountText(password+"!");
            Tap(AccountSubmitKey.center);
            Verify(!accountBusy&&accountOpen&&accountMessage!=null,"confirmation");
            FocusAccount(2);replaceText=true;
            InsertAccountText(password);
            Tap(AccountRememberKey.center);
            yield return Capture("account-register");
            Verify(accountRemember,"remember option");
            Tap(AccountSubmitKey.center);
            yield return Wait(()=>!accountBusy,"registration");
            Verify(accountName==name&&session!=null&&!accountOpen,"registration "+accountMessage);
            var sealedProof=WindowsSession.Seal(session,preference);
            var reopened=WindowsSession.Open(sealedProof,preference);
            Verify(reopened!=null&&Convert.ToBase64String(reopened)==Convert.ToBase64String(session)
                &&WindowsSession.Open(sealedProof,preference+"other")==null,"Windows protection");
            Tap(AccountLogoutKey.center);
            yield return Wait(()=>!accountBusy,"logout");
            Verify(session==null&&accountName==""&&testIdentity==null,"guest retired");
            // Make this PC a different guest before logging back into the first profile.
            var unrelated=GetIdentity();
            Tap(AccountLoginKey.center);
            yield return null;yield return null;
            Verify(accountOpen&&!accountRegister,"login dialog");
            InsertAccountText(name);
            Tap(AccountFieldKey(1).center);
            InsertAccountText(password);
            yield return Capture("account-login");
            Tap(AccountSubmitKey.center);
            yield return Wait(()=>!accountBusy,"login");
            Verify(accountName==name&&session!=null&&myRating==1200,"second PC");
            yield return Capture("account-signed-in");
            Tap(FriendsKey.center);
            yield return Wait(()=>lan?.Friends.Length==1,"restored contacts");
            Verify(lan.MyCode==original&&lan.Friends[0]==other.MyCode,"stable friend codes");
            yield return Capture("account-restored");
            LobbyBack();
            yield return null;yield return null;
            Tap(AccountLogoutKey.center);
            yield return Wait(()=>!accountBusy,"final logout");
            Verify(session==null&&GetIdentity()==unrelated,"local guest retained");
            Debug.Log("COAST_ACCOUNT_ENDPOINT "+endpoint.Host);
        }
    }
}