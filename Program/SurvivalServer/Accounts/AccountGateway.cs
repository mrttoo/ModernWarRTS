using System.Security.Cryptography;
using System.Text;

namespace Coast;

// Only the guest's proof of possession can link that guest to a new account.
// Linked IDs can join a match or the friend lobby solely with a server session.
internal sealed class AccountGateway(string directory,MatchHub hub)
{
    readonly AccountStore store=new(directory);
    readonly HashSet<string> linking=new();
    readonly Dictionary<string,(double Began,int Count)> attempts=new();
    static readonly UTF8Encoding Strict=new(false,true);

    bool Allow(string key,int limit)
    {
        double now=Clock.Seconds;
        lock(attempts)
        {
            if(!attempts.TryGetValue(key,out var window)||now-window.Began>=60)
            {
                if(attempts.Count>=4096)
                {
                    foreach(var expired in attempts.Where(e=>now-e.Value.Began>=60).Select(e=>e.Key).ToArray())
                        attempts.Remove(expired);
                    if(attempts.Count>=4096)return false;
                }
                window=(now,0);
            }
            if(window.Count>=limit)return false;
            attempts[key]=(window.Began,window.Count+1);
            return true;
        }
    }

    // The caller holds the match lock from this check through the join.
    public string Resolve(bool session,byte[] token)
    {
        if(session)return store.Resume(token).Id;
        var id=Convert.ToHexString(SHA256.HashData(token));
        return store.IsLinked(id)||linking.Contains(id)?null:id;
    }

    public async Task<byte[]> Process(byte[] data,int size,string remote)
    {
        static byte[] Error(AccountStatus reason)=>RankWire.Build(RankOp.Account,w=>w.Write((byte)reason));
        byte[] token=null;
        try
        {
            if(size<6||size>640||BitConverter.ToInt32(data,1)!=RankWire.Version)return Error(AccountStatus.Denied);
            using var stream=new MemoryStream(data,0,size,false);
            using var r=new BinaryReader(stream,Strict);
            stream.Position=5;
            var op=(AccountOp)r.ReadByte();
            if(op!=AccountOp.Login)
            {
                token=r.ReadBytes(32);
                if(token.Length!=32)return Error(AccountStatus.Denied);
            }
            AccountReply reply;
            if(op==AccountOp.Register||op==AccountOp.Login)
            {
                if(!Allow("ip/"+remote,30))return Error(AccountStatus.Busy);
                string username=r.ReadString(),password=r.ReadString();
                if(stream.Position!=size||username.Length>20||password.Length>256)
                    return Error(AccountStatus.Denied);
                if(!Allow("user/"+username.ToLowerInvariant(),10))return Error(AccountStatus.Busy);
                if(op==AccountOp.Register)
                {
                    string id=Convert.ToHexString(SHA256.HashData(token));
                    lock(hub)
                    {
                        if(hub.HasPlayer(id)||!linking.Add(id))return Error(AccountStatus.Busy);
                    }
                    try{reply=await store.RegisterAsync(username,password,id);}
                    finally{lock(hub)linking.Remove(id);}
                }
                else reply=await store.LoginAsync(username,password);
            }
            else if(op==AccountOp.Resume&&size==38)reply=store.Resume(token);
            else if(op==AccountOp.Logout&&size==38)
            {
                store.Logout(token);
                return Error(AccountStatus.Ok);
            }
            else return Error(AccountStatus.Denied);
            if(reply.Status!=AccountStatus.Ok)return Error(reply.Status);
            int elo,games;
            lock(hub)(elo,games)=hub.Stats(reply.Id);
            return RankWire.Build(RankOp.Account,w=>{
                w.Write((byte)AccountStatus.Ok);
                w.Write(reply.Name);
                w.Write(elo);
                w.Write(games);
                w.Write(reply.Token);
            });
        }
        catch(Exception e)when(e is EndOfStreamException or InvalidDataException or ArgumentException or FormatException)
        {return Error(AccountStatus.Denied);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException)
        {return Error(AccountStatus.Storage);}
        finally
        {
            CryptographicOperations.ZeroMemory(data);
            if(token!=null)CryptographicOperations.ZeroMemory(token);
        }
    }
}