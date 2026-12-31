using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        SurvivalLan lan;
        string serverIp="",lobbyMessage,sessionFailure;
        string[] addresses=Array.Empty<string>();
        int addressIndex;
        // The legacy CoastTrainingLevel stored a selection, not evidence of a win.
        const string TrainingLevelPreference="CoastTrainingLevel";
        static string TrainingRecordKey=>BunkoonSteam.Key(TrainingLevelPreference+".Best");
        string TrainingBestKey=>testing?testTrainingBestKey:TrainingRecordKey;
        int trainingLevel=1,bestTrainingLevel;
        int SuggestedTrainingLevel=>Math.Min(bestTrainingLevel+1,StrategyMatch.MaxDifficulty);
        bool restoreBackground,confirmExit,reportedResult;
        bool InSurvivalLobby=>front==Front.Survival||front==Front.Training;
        bool RemotePlayer=>lan!=null&&!lan.IsHost;
        int LocalSide=>strategy?.LocalTeam??1;
        bool EnemySide(int? team)=>team>0&&team!=LocalSide;
        bool SurvivalOver=>strategy?.Survival==true&&
            (sessionFailure!=null||strategy.Finished||strategy.Eliminated(LocalSide));
        int NextTrainingLevel=>Mathf.Min(strategy.TrainingLevel+1,StrategyMatch.MaxDifficulty);
        bool CanAdvanceTraining=>lan==null&&strategy?.Survival==true&&strategy.Won&&
            strategy.TrainingLevel<StrategyMatch.MaxDifficulty;
        bool CanLowerTraining=>lan==null&&sessionFailure==null&&strategy?.Survival==true&&
            strategy.Eliminated(LocalSide)&&strategy.TrainingLevel>1;
        bool CanChangeTrainingLevel=>CanAdvanceTraining||CanLowerTraining;

        void OpenSurvivalLobby(bool training)
        {
            CloseLan();
            lobbyMessage=null;
            addressIndex=0;
            OpenFront(training?Front.Training:Front.Survival);
            if(!training)SelectOnlineTab(true);
            else
            {
                string key=TrainingBestKey;
                if(key!=null)bestTrainingLevel=Mathf.Clamp(PlayerPrefs.GetInt(key,0),0,StrategyMatch.MaxDifficulty);
                ReadClearTimes(key);
                trainingLevel=SuggestedTrainingLevel;
            }
            BuildRadar();
        }

        void LobbyBack()
        {
            if(accountBusy)return;
            if(accountOpen){CloseAccount();return;}
            if(serverEditing){CancelServerEdit();return;}
            if(lan==null){ReleaseRadar();OpenFront(Front.Title);return;}
            CloseLan();
            lobbyMessage=null;
            CancelGesture();
        }

        void CloseLan()
        {
            if(lan==null)return;
            lan.Recruited-=RemoteRecruit;
            lan.Dispose();
            lan=null;
            Application.runInBackground=restoreBackground;
        }

        void EnterRoom(bool host)
        {
            if(lan!=null)return;
            if(!host&&!ValidAddress(serverIp)){lobbyMessage=GameText.T("호스트의 IPv4 주소를 확인하세요.");return;}
            lobbyMessage=null;
            restoreBackground=Application.runInBackground;
            Application.runInBackground=true;
            if(host)
            {
                addresses=testing?new[]{"127.0.0.1"}:SurvivalLan.LocalAddresses();
                if(addresses.Length==0)addresses=new[]{"127.0.0.1"};
                addressIndex=0;
            }
            AttachRoom(host?SurvivalLan.Host(testing?0:SurvivalLan.Port):SurvivalLan.Join(serverIp));
        }

        void AttachRoom(SurvivalLan room)
        {
            lan=room;
            lan.Recruited+=RemoteRecruit;
            CancelGesture();
        }

        void RemoteRecruit(StrategyUnit unit)
        {
            if(strategy!=null&&!SurvivalOver&&unit.hp>0&&unit.team==LocalSide)
            {
                if(ShowProduction&&workshop.tile.id==lan.RecruitSite)ProductionReady(workshop,unit);
                else ProductionRadio(unit);
            }
        }

        void RecordTrainingClear(int level)
        {
            if(level<=bestTrainingLevel&&!newTimeRecord)return;
            bestTrainingLevel=Math.Max(bestTrainingLevel,level);
            string key=TrainingBestKey;
            if(key==null)return;
            PlayerPrefs.SetInt(key,bestTrainingLevel);
            PlayerPrefs.Save();
        }

        void LobbyAction()
        {
            if(front==Front.Training)
            {
                BeginSurvival(StrategyMatch.CreateTraining(trainingLevel));
                return;
            }
            if(lan==null){EnterRoom(false);return;}
            if(!lan.Connected||lan.Closed)return;
            if(lan.IsHost){if(lan.CanStart)lan.Start();}
            else lan.SetReady(!lan.Ready);
        }

        static bool ValidAddress(string text)
        {
            var parts=text.Split('.');
            if(parts.Length!=4)return false;
            foreach(var part in parts)
            {
                if(part.Length==0||part.Length>3||part.Length>1&&part[0]=='0')return false;
                foreach(char ch in part)if(ch<'0'||ch>'9')return false;
                if(!byte.TryParse(part,out _))return false;
            }
            return parts[0]!="0"&&int.Parse(parts[0])<224;
        }

        bool LobbyKeys(Keyboard kb)
        {
            if(front==Front.Survival&&onlineTab){OnlineKeys(kb);return false;}
            if(kb.enterKey.wasPressedThisFrame||kb.numpadEnterKey.wasPressedThisFrame)
            {
                LobbyAction();
                return true;
            }
            if(front!=Front.Survival||lan!=null)return false;
            if(kb.ctrlKey.isPressed&&kb.vKey.wasPressedThisFrame)
            {
                string address=(GUIUtility.systemCopyBuffer??"").Trim();
                if(ValidAddress(address)){serverIp=address;lobbyMessage=null;}
                else lobbyMessage=GameText.T("복사한 주소를 확인하세요.");
                return true;
            }
            if(kb.deleteKey.wasPressedThisFrame)serverIp="";
            if(kb.backspaceKey.wasPressedThisFrame&&serverIp.Length>0)
                serverIp=serverIp.Substring(0,serverIp.Length-1);
            if(serverIp.Length<15)
            {
                if(kb.periodKey.wasPressedThisFrame||kb.numpadPeriodKey.wasPressedThisFrame)serverIp+=".";
                for(int i=0;i<10;i++)
                {
                    var digit=i==0?Key.Digit0:(Key)((int)Key.Digit1+i-1);
                    var pad=(Key)((int)Key.Numpad0+i);
                    if(kb[digit].wasPressedThisFrame||kb[pad].wasPressedThisFrame){serverIp+=i;break;}
                }
            }
            if(kb.anyKey.wasPressedThisFrame)lobbyMessage=null;
            return false;
        }

        void PumpSurvival()
        {
            PumpAccount();
            if(lan==null)return;
            lan.Pump();
            SaveRating();
            if(lan.Closed)
            {
                var problem=string.IsNullOrEmpty(lan.Error)?GameText.T("방과의 연결이 종료되었습니다."):GameText.Display(lan.Error);
                if(strategy==null)
                {
                    bool internet=lan.Internet;
                    if(lan.Rejection==RejectCode.Expired)ForgetSession();
                    if(lan.Rejection==RejectCode.Linked){RetireGuest();LoadGuestRating();}
                    CloseLan();
                    if(internet)rankedMessage=problem;
                    else lobbyMessage=problem;
                    CancelGesture();
                }
                else if(!strategy.Finished&&!strategy.Eliminated(LocalSide))sessionFailure=problem;
                return;
            }
            if(strategy==null&&lan.Match!=null)BeginSurvival(lan.Match);
            string message=GameText.Display(lan.TakeNotice());
            if(!string.IsNullOrEmpty(message))
            {
                if(strategy==null&&lan.Friendly)friendMessage=message;
                else if(strategy==null)lobbyMessage=message;
                else Notice(message);
            }
        }

        void BeginSurvival(StrategyMatch match)
        {
            sessionFailure=null;
            confirmDisband=confirmExit=reportedResult=briefing=false;
            StartStrategy(0,match);
            BunkoonSteam.Mark(lan==null?Milestone.TRAINING_START:Milestone.MULTI_START);
            ordersOnly=false;
            sound.SetPaused(false);
            sound.Launch();
            sound.Transmit(lan==null?"Training":"Survival",StageAudio.Priority.Alert,delay:.25f);
            Notice(GameText.F($"P{LocalSide} 출격   ·   중립 기지를 선점하고 모든 기지를 점령하세요."));
        }

        // A multiplayer menu only blocks local input. Even a defeated host must
        // keep adjudicating the remaining players until the room closes.
        void AdvanceSurvival(float dt)
        {
            if(!RemotePlayer&&!strategy.Finished&&
               (lan!=null||!strategyPaused&&!ordersOnly&&!confirmDisband&&!SurvivalOver))
            {
                accumulator+=Mathf.Min(dt,.35f)*StrategyRate;
                while(accumulator>=1f/Battle.Hz&&!strategy.Finished)
                {
                    accumulator-=1f/Battle.Hz;
                    strategy.Tick();
                    if(lan==null&&SurvivalOver)break;
                }
            }
            if(workshop?.team!=LocalSide)workshop=strategy.Bases.Find(b=>b.team==LocalSide);
            if(dragBase!=null&&dragBase.team!=LocalSide||strategyDrag?.hp<=0)CancelGesture();
            if(squad!=null&&!strategy.Spotted(squad))ClearCommand();
            pickedUnits.RemoveAll(u=>u.hp<=0);
            pickedBases.RemoveAll(b=>b.team!=LocalSide);
            if(group==Selection.Armies&&squad==null||group==Selection.Bases&&pickedBases.Count==0)ClearCommand();
            if(confirmDisband&&squad==null)confirmDisband=false;
            if(!SurvivalOver||reportedResult)return;
            reportedResult=true;
            if(lan==null)ResolveClearTimes(strategy.TrainingLevel,TrainingBestKey);
            if(lan==null&&strategy.Won)
            {
                SetVictoryRecord(strategy.TrainingLevel,bestTrainingLevel);
                RecordTrainingClear(strategy.TrainingLevel);
            }
            CancelGesture();
            ClearCommand();
            confirmDisband=confirmExit=false;
            sound.Result(strategy.Winner==LocalSide);
        }

        void ExitSurvival()
        {
            if(lan!=null&&!strategy.Finished&&!lan.Closed&&(lan.IsHost||!strategy.Eliminated(LocalSide))&&!confirmExit)
            {
                confirmExit=true;
                return;
            }
            LeaveStrategy();
        }
    }
}
