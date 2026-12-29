using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        bool accountOpen,accountRegister,accountRemember,serverEditing;
        bool accountBusy=>accountCall!=null;
        string accountName="",accountMessage;
        readonly string[] accountFields={"","",""};
        int accountFocus;
        Keyboard accountKeyboard;
        bool replaceText;
        byte[] session;
        string sessionPreference;
        string RememberKey=>preference+".session";
        AccountCall accountCall;

        void OpenAccount(bool register)
        {
            if(lan!=null||accountBusy||session!=null||!onlineTab||serverEditing)return;
            if(!Endpoint(rankedAddress,out _)){rankedMessage=GameText.T("서버 주소를 먼저 확인하세요.");return;}
            CancelGesture();
            rankedMessage=accountMessage=null;
            accountRegister=register;
            accountOpen=true;
            accountRemember=false;
            FocusAccount(0);
            WatchKeyboard(Keyboard.current);
        }

        void WatchKeyboard(Keyboard kb)
        {
            if(accountKeyboard==kb)return;
            if(accountKeyboard!=null)accountKeyboard.onTextInput-=AccountText;
            accountKeyboard=kb;
            if(kb!=null)kb.onTextInput+=AccountText;
        }

        void CloseAccount()
        {
            if(accountBusy)return;
            WatchKeyboard(null);
            accountOpen=false;
            accountMessage=null;
            for(int i=0;i<3;i++)accountFields[i]="";
            CancelGesture();
        }

        void FocusAccount(int field)
        {
            accountFocus=field;
            replaceText=false;
        }

        void AccountText(char c)
        {
            if(!accountOpen||accountBusy||char.IsControl(c)||accountKeyboard?.ctrlKey.isPressed==true)return;
            InsertAccountText(c.ToString());
        }

        static bool IdChar(char c)=>c>='0'&&c<='9'||c>='a'&&c<='z'||c>='A'&&c<='Z'||c=='_';

        void InsertAccountText(string text)
        {
            if(string.IsNullOrEmpty(text))return;
            if(accountFocus==0&&!Array.TrueForAll(text.ToCharArray(),IdChar))
            {accountMessage=GameText.T("아이디는 영문, 숫자, 밑줄만 사용할 수 있습니다.");return;}
            if(text.Length>256||Array.Exists(text.ToCharArray(),char.IsControl))
            {accountMessage=GameText.T("입력한 길이나 문자를 확인하세요.");return;}
            string next=(replaceText?"":accountFields[accountFocus])+text;
            if(next.Length>(accountFocus==0?20:256))
            {accountMessage=GameText.T("입력할 수 있는 글자 수를 초과했습니다.");return;}
            accountFields[accountFocus]=next;
            replaceText=false;
            accountMessage=null;
        }

        void AccountKeys(Keyboard kb)
        {
            WatchKeyboard(kb);
            if(accountBusy)return;
            if(kb.tabKey.wasPressedThisFrame)
            {
                int n=accountRegister?3:2;
                FocusAccount((accountFocus+(kb.shiftKey.isPressed?n-1:1))%n);
                return;
            }
            if(kb.enterKey.wasPressedThisFrame||kb.numpadEnterKey.wasPressedThisFrame)
            {SubmitAccount();return;}
            if(kb.ctrlKey.isPressed&&kb.aKey.wasPressedThisFrame){replaceText=true;return;}
            if(kb.ctrlKey.isPressed&&kb.vKey.wasPressedThisFrame)
            {InsertAccountText(GUIUtility.systemCopyBuffer);return;}
            if(kb.backspaceKey.wasPressedThisFrame||kb.deleteKey.wasPressedThisFrame)
            {
                string current=accountFields[accountFocus];
                int last=current.Length-1;
                if(last>0&&char.IsLowSurrogate(current[last])&&char.IsHighSurrogate(current[last-1]))last--;
                accountFields[accountFocus]=replaceText||last<=0?"":current.Substring(0,last);
                accountMessage=null;
                replaceText=false;
            }
        }

        void SubmitAccount()
        {
            if(!accountOpen||accountBusy||!Endpoint(rankedAddress,out var endpoint))return;
            string name=accountFields[0],password=accountFields[1];
            if(name.Length<4||name.Length>20||!Array.TrueForAll(name.ToCharArray(),IdChar))
            {FocusAccount(0);accountMessage=AccountError(AccountStatus.InvalidName);return;}
            int length=0;
            foreach(var c in password)if(!char.IsLowSurrogate(c))length++;
            if(length<15||length>128)
            {FocusAccount(1);accountMessage=AccountError(AccountStatus.InvalidPassword);return;}
            if(accountRegister&&accountFields[2]!=password)
            {FocusAccount(2);accountMessage=GameText.T("비밀번호가 일치하지 않습니다.");return;}
            try
            {
                ReadRating();
                accountCall=new AccountCall(endpoint,accountRegister?AccountOp.Register:AccountOp.Login,
                    accountRegister?GetIdentity():null,name,password);
                accountMessage=null;
                accountFields[1]=accountFields[2]="";
                FocusAccount(1);
            }
            catch(Exception){accountMessage=GameText.T("이 PC의 프로필이나 서버 주소를 확인하세요.");}
        }

        static string AccountError(AccountStatus status)=>status switch
        {
            AccountStatus.InvalidName=>GameText.T("아이디는 영문, 숫자, 밑줄로 4~20자를 입력하세요."),
            AccountStatus.InvalidPassword=>GameText.T("비밀번호는 15~128자로 입력하세요."),
            AccountStatus.Taken=>GameText.T("이미 사용 중인 아이디입니다."),
            AccountStatus.Linked=>GameText.T("계정이 이미 연결되었습니다. 로그인해 주세요."),
            AccountStatus.Denied=>GameText.T("아이디 또는 비밀번호를 확인하세요."),
            AccountStatus.Expired=>GameText.T("로그인 기간이 만료되었습니다. 다시 로그인해 주세요."),
            AccountStatus.Busy=>GameText.T("잠시 후 다시 시도하세요. 대전 중에는 가입할 수 없습니다."),
            AccountStatus.Storage=>GameText.T("서버 저장에 실패했습니다. 잠시 후 다시 시도하세요."),
            _=>GameText.T("계정 서버에 연결하지 못했습니다. 서버 주소와 연결을 확인하세요.")
        };

        void RestoreSession()
        {
            if(testing||accountBusy||session!=null||!Endpoint(rankedAddress,out var endpoint))return;
            ReadRating();
            if(!PlayerPrefs.HasKey(RememberKey))return;
            var proof=WindowsSession.Open(PlayerPrefs.GetString(RememberKey),preference);
            if(proof==null){ForgetSession();rankedMessage=GameText.T("다시 로그인해 주세요.");return;}
            try{accountCall=new AccountCall(endpoint,AccountOp.Resume,proof);}
            finally{Array.Clear(proof,0,proof.Length);}
        }

        void ForgetSession()
        {
            if(!testing)
            {
                PlayerPrefs.DeleteKey(RememberKey);
                PlayerPrefs.Save();
            }
            if(session!=null)Array.Clear(session,0,session.Length);
            session=null;
            accountName="";
            sessionPreference=null;
            LoadGuestRating();
        }

        void LogoutAccount()
        {
            if(session==null||accountBusy||lan!=null)return;
            rankedMessage=null;
            try
            {
                if(Endpoint(rankedAddress,out var endpoint)&&sessionPreference==preference)
                    accountCall=new AccountCall(endpoint,AccountOp.Logout,session);
            }
            finally{ForgetSession();}
        }

        // Only registration retires a local guest. Signing into an existing
        // account on another PC must leave that PC's guest progress alone.
        void RetireGuest()
        {
            if(testing){testIdentity=null;return;}
            PlayerPrefs.DeleteKey(preference+".profile");
            PlayerPrefs.DeleteKey(preference+".elo");
            PlayerPrefs.DeleteKey(preference+".games");
            PlayerPrefs.Save();
        }

        void PumpAccount()
        {
            var call=accountCall;
            if(call==null||!call.Poll())return;
            accountCall=null;
            if(call.Operation==AccountOp.Logout)
            {
                if(call.Status!=AccountStatus.Ok)
                    rankedMessage=GameText.T("이 PC의 로그인 정보는 삭제됐지만 서버와 연결되지 않았습니다.");
                return;
            }
            if(call.Status!=AccountStatus.Ok)
            {
                if(call.Status==AccountStatus.Expired)ForgetSession();
                if(call.Status==AccountStatus.Linked){RetireGuest();LoadGuestRating();}
                if(accountOpen)accountMessage=AccountError(call.Status);
                else rankedMessage=AccountError(call.Status);
                return;
            }
            if(call.Operation==AccountOp.Register)RetireGuest();
            session=call.Token;
            sessionPreference=preference;
            accountName=call.Name;
            myRating=call.Elo;
            myGames=call.Games;
            rankedMessage=null;
            if(!testing&&call.Operation!=AccountOp.Resume)
            {
                PlayerPrefs.SetString("Coast.Server",rankedAddress);
                PlayerPrefs.DeleteKey(RememberKey);
                if(accountRemember)
                {
                    string sealedToken=WindowsSession.Seal(session,preference);
                    if(sealedToken==null)rankedMessage=GameText.T("로그인했습니다. 이 PC에 로그인 상태를 저장할 수 없습니다.");
                    else PlayerPrefs.SetString(RememberKey,sealedToken);
                }
                PlayerPrefs.Save();
            }
            CloseAccount();
        }

        void ReleaseAccount()
        {
            WatchKeyboard(null);
            accountCall?.Dispose();
            if(session!=null)Array.Clear(session,0,session.Length);
        }
    }
}