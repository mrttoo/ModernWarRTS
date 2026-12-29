using System;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        const string PublicService="bunkoon-steam.honey-jam.net";
        const string PreviousHost="frontierheroes.honey-jam.net";
        // Preserve the original PlayerPrefs namespace (also used by WindowsSession)
        // for the migrated service only. This value is never used as a network address.
        const string PublicProfileKey="333EADD5F0FAB923D99D47F6ABB37A6967FDCB2872264D251B0205B822E0FAE2";
        bool onlineTab;
        string rankedAddress,rankedMessage,friendCodeInput="",friendMessage;
        int myRating=1200,myGames;
        string preference,beforeEdit;
        void BeginServerEdit()
        {
            beforeEdit=rankedAddress;
            rankedMessage=null;
            serverEditing=true;
        }
        void CancelServerEdit()
        {
            rankedAddress=beforeEdit;
            serverEditing=false;
            rankedMessage=null;
            ReadRating();
        }
        void FinishServerEdit()
        {
            if(!Endpoint(rankedAddress,out _)){rankedMessage=GameText.T("서버 주소를 확인하세요.");return;}
            serverEditing=false;
            rankedMessage=null;
            ReadRating();
            if(!testing){PlayerPrefs.SetString("Coast.Server",rankedAddress);PlayerPrefs.Save();}
            RestoreSession();
        }
        byte[] testIdentity;

        void SelectOnlineTab(bool online)
        {
            if(lan!=null)return;
            if(accountBusy||accountOpen)return;
            if(serverEditing)CancelServerEdit();
            onlineTab=online;
            rankedMessage=lobbyMessage=null;
            if(rankedAddress==null)
            {
                rankedAddress=testing?PublicService:PlayerPrefs.GetString("Coast.Server",PublicService);
                if(!testing&&ParseServer(rankedAddress,out var saved)&&IsPreviousHost(saved))
                {
                    rankedAddress=PublicService;
                    PlayerPrefs.SetString("Coast.Server",PublicService);
                    PlayerPrefs.Save();
                }
            }
            CancelGesture();
            ReadRating();
            if(online)RestoreSession();
        }
        static bool IsPreviousHost(Uri uri)=>uri.IdnHost.TrimEnd('.').Equals(PreviousHost,StringComparison.OrdinalIgnoreCase);
        static bool ParseServer(string address,out Uri uri)
        {
            uri=null;
            string text=address.Trim();
            if(text.Length==0||text.Length>160||text.Contains("@")||text.Contains("?")||text.Contains("#"))return false;
            if(!text.Contains("://"))text="wss://"+text;
            return Uri.TryCreate(text,UriKind.Absolute,out uri)&&uri.Host.Length>0&&
                (uri.Scheme=="wss"||uri.Scheme=="ws"&&uri.IsLoopback);
        }
        static bool Endpoint(string address,out Uri endpoint)
        {
            endpoint=null;
            if(!ParseServer(address,out var uri)||IsPreviousHost(uri))return false;
            endpoint=uri.AbsolutePath=="/"?new Uri(uri,"/play"):uri;
            return true;
        }
        void ReadRating()
        {
            string key="";
            if(Endpoint(rankedAddress,out var server))
            {
                using var sha=SHA256.Create();
                key=BunkoonSteam.Key("Coast.Rank.")+(server.AbsoluteUri=="wss://"+PublicService+"/play"
                    ?PublicProfileKey:BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(server.AbsoluteUri))).Replace("-",""));
            }
            if(preference==key)return;
            preference=key;
            LoadGuestRating();
        }
        void LoadGuestRating()
        {
            var key=preference;
            myRating=testing||key==""?1200:PlayerPrefs.GetInt(key+".elo",1200);
            myGames=testing||key==""?0:PlayerPrefs.GetInt(key+".games",0);
        }
        void SaveRating()
        {
            if(lan?.Ranked!=true||lan.Elo<=0)return;
            int rating=lan.NewElo>0?lan.NewElo:lan.Elo;
            if(rating==myRating&&myGames==lan.Games)return;
            myRating=rating;myGames=lan.Games;
            if(testing||session!=null)return;
            PlayerPrefs.SetInt(preference+".elo",myRating);
            PlayerPrefs.SetInt(preference+".games",myGames);
            PlayerPrefs.Save();
        }
        byte[] GetIdentity()
        {
            if(testing&&testIdentity!=null)return testIdentity;
            string key=preference+".profile";
            if(!testing&&PlayerPrefs.HasKey(key))
            {
                byte[] existing=Convert.FromBase64String(PlayerPrefs.GetString(key));
                if(existing.Length!=32)throw new FormatException();
                return existing;
            }
            var token=new byte[32];
            using(var random=RandomNumberGenerator.Create())random.GetBytes(token);
            if(testing)testIdentity=token;
            else
            {
                PlayerPrefs.SetString(key,Convert.ToBase64String(token));
                PlayerPrefs.Save();
            }
            return token;
        }
        void PasteRankedAddress()
        {
            var s=(GUIUtility.systemCopyBuffer??"").Trim();
            if(!Endpoint(s,out _)){rankedMessage=GameText.T("서버 주소를 확인해 주세요.");return;}
            rankedAddress=s;
            rankedMessage=null;
            ReadRating();
        }
        void ClearRankedAddress()
        {
            rankedAddress=PublicService;
            ReadRating();
            rankedMessage=null;
        }
        void OpenFriends()
        {
            friendTabIndex=friendPageIndex=0;
            friendMessage=friendCodeInput="";
            ConnectInternet(true);
        }
        void PasteFriendCode()
        {
            var s=(GUIUtility.systemCopyBuffer??"").Trim();
            if(s.Length!=8||!Array.TrueForAll(s.ToCharArray(),x=>x>='0'&&x<='9'))
            {friendMessage=GameText.T("친구 코드 8자리를 확인해 주세요.");return;}
            friendCodeInput=s;
        }
        void SocialAction(int op,string code="")
        {
            if(lan?.Friendly!=true||lan.Match!=null)return;
            if(op==1&&code.Length==0)code=friendCodeInput;
            if(op<=8&&code.Length!=8){friendMessage=GameText.T("친구 코드 8자리를 입력하세요.");return;}
            lan.FriendCommand(op,code);
            if(code==friendCodeInput)friendCodeInput="";
        }
        void ToggleRankedSearch()
        {
            if(lan!=null){if(!lan.Connected)LobbyBack();return;}
            ConnectInternet(false);
        }
        void ConnectInternet(bool friends)
        {
            if(lan!=null||strategy!=null||front!=Front.Survival||accountBusy||accountOpen||serverEditing)return;
            if(!Endpoint(rankedAddress,out var endpoint)){rankedMessage=GameText.T("서버 주소를 확인하거나 기본 서버로 복원하세요.");return;}
            rankedMessage=null;
            ReadRating();
            try
            {
                if(session!=null&&sessionPreference!=preference)
                {rankedMessage=GameText.T("서버가 바뀌었습니다. 다시 로그인하세요.");return;}
                var token=session??GetIdentity();
                if(!testing){PlayerPrefs.SetString("Coast.Server",rankedAddress);PlayerPrefs.Save();}
                restoreBackground=Application.runInBackground;
                AttachRoom(SurvivalLan.JoinOnline(endpoint,token,friends,session!=null));
                Application.runInBackground=true;
            }
            catch(Exception){rankedMessage=GameText.T("온라인 프로필과 서버 연결 설정을 확인하세요.");}
        }

        void OnlineKeys(Keyboard kb)
        {
            if(accountBusy)return;
            if(accountOpen){AccountKeys(kb);return;}
            bool friend=lan?.Friendly==true;
            if(lan!=null&&!friend)return;
            if(kb.enterKey.wasPressedThisFrame||kb.numpadEnterKey.wasPressedThisFrame)
            {
                if(friend)SocialAction(1,friendCodeInput);
                else if(serverEditing)FinishServerEdit();
                else ToggleRankedSearch();
                return;
            }
            if(!friend&&!serverEditing)return;
            if(kb.ctrlKey.isPressed&&kb.vKey.wasPressedThisFrame)
            {
                if(friend)PasteFriendCode();else PasteRankedAddress();
                return;
            }
            string field=friend?friendCodeInput:rankedAddress;
            if(kb.deleteKey.wasPressedThisFrame||(!friend&&kb.ctrlKey.isPressed&&kb.aKey.wasPressedThisFrame))field="";
            if(kb.backspaceKey.wasPressedThisFrame&&field.Length!=0)field=field.Substring(0,field.Length-1);
            if(field.Length<(friend?8:160))
            {
                for(int i=0;i<10;i++)
                {
                    var key=i==0?Key.Digit0:(Key)((int)Key.Digit1+i-1);
                    if(kb[key].wasPressedThisFrame||kb[(Key)((int)Key.Numpad0+i)].wasPressedThisFrame)
                    {field+=i;break;}
                }
                if(!friend)
                {
                    if(kb.periodKey.wasPressedThisFrame||kb.numpadPeriodKey.wasPressedThisFrame)field+=".";
                    if(kb.minusKey.wasPressedThisFrame)field+="-";
                    if(kb.slashKey.wasPressedThisFrame)field+="/";
                    if(kb.semicolonKey.wasPressedThisFrame&&kb.shiftKey.isPressed)field+=":";
                    if(!kb.ctrlKey.isPressed)
                        for(int i=0;i<26;i++)if(kb[(Key)((int)Key.A+i)].wasPressedThisFrame){field+=(char)('a'+i);break;}
                }
            }
            if(friend)friendCodeInput=field;
            else if(rankedAddress!=field){rankedAddress=field;rankedMessage=null;ReadRating();}
        }
    }
}
