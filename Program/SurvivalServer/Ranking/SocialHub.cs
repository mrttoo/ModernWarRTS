#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace Coast;

// The match hub serializes access. Friendships and blocks are durable.
// Presence, invitations and parties live only for a social connection.
internal sealed class SocialHub
{
    const int Limit = 60;
    sealed record Account(string Code, HashSet<string> Friends, HashSet<string> Pending,
        HashSet<string> Sent, HashSet<string> Blocked)
    {
        public Account Copy() => new(Code, new(Friends), new(Pending), new(Sent), new(Blocked));
    }
    sealed record Book(int Version, Dictionary<string, Account> Users);
    sealed class Party(string host)
    {
        public readonly List<string> Members = new() { host };
        public readonly HashSet<string> Invited = new();
        public string Host => Members[0];
    }

    readonly string path;
    Dictionary<string, Account> users = new();
    readonly Dictionary<string, string> byCode = new();
    readonly Dictionary<string, Peer> online = new();
    readonly Dictionary<string, HashSet<string>> invitations = new();
    readonly Dictionary<string, Party> parties = new();
    readonly HashSet<string> changed = new();
    public Action<Peer[]>? Launch { get; set; }
    public Func<bool>? CanLaunch { get; set; }

    public SocialHub(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        path = Path.Combine(dataDirectory, "friends.json");
        try
        {
            using var file = File.OpenRead(path);
            var book = JsonSerializer.Deserialize<Book>(file);
            if (book?.Version != 1 || book.Users is null)
                throw new InvalidDataException("Unsupported friend list.");
            users = book.Users;
            foreach (var (id, a) in users)
                if (a == null || !CodeValid(a.Code) || !byCode.TryAdd(a.Code, id) ||
                    new[] { a.Friends, a.Pending, a.Sent, a.Blocked }.Any(set => set == null || set.Count > Limit))
                    throw new InvalidDataException("Invalid friend code or list.");
            foreach (var a in users.Values)
            {
                var all = new HashSet<string> { a.Code };
                bool Valid(string code) => CodeValid(code) && byCode.ContainsKey(code) && all.Add(code);
                if (!a.Friends.All(c => Valid(c) && Lookup(c).Friends.Contains(a.Code)) ||
                    !a.Pending.All(c => Valid(c) && Lookup(c).Sent.Contains(a.Code)) ||
                    !a.Sent.All(c => Valid(c) && Lookup(c).Pending.Contains(a.Code)) ||
                    !a.Blocked.All(Valid))
                    throw new InvalidDataException("Inconsistent friend list.");
            }
        }
        catch (FileNotFoundException) { }
        catch (JsonException e) { throw new InvalidDataException("Unreadable friend list.", e); }
    }

    static bool CodeValid(string code) => code?.Length == 8 && code.All(char.IsAsciiDigit);
    Account Lookup(string code) => users[byCode[code]];
    static bool Pair(Account a, Account b) => !a.Blocked.Contains(b.Code) && !b.Blocked.Contains(a.Code);
    public bool Allowed(string id, string other) =>
        !users.TryGetValue(id, out var a) || !users.TryGetValue(other, out var b) || Pair(a, b);

    void Commit(Dictionary<string, Account> next)
    {
        RankingFiles.Save(path, new Book(1, next));
        users = next;
    }

    public void Join(Peer p)
    {
        if (!users.TryGetValue(p.Id, out var a))
        {
            string fresh;
            do fresh = RandomNumberGenerator.GetInt32(10000000, 100000000).ToString(CultureInfo.InvariantCulture);
            while (byCode.ContainsKey(fresh));
            a = new Account(fresh, new(), new(), new(), new());
            Commit(new(users) { [p.Id] = a });
            byCode.Add(fresh, p.Id);
        }
        if (!online.TryAdd(a.Code, p)) return;
        invitations.Add(a.Code, new());
        changed.UnionWith(a.Friends);
        Publish(a.Code);
    }

    bool Present(Peer p) => users.TryGetValue(p.Id, out var a) &&
        online.TryGetValue(a.Code, out var current) && current == p;

    public void Leave(Peer p)
    {
        if (!Present(p)) return;
        string me = users[p.Id].Code;
        LeaveParty(me);
        Offline(me);
        Publish();
    }

    void Offline(string me)
    {
        ClearIncoming(me);
        invitations.Remove(me);
        online.Remove(me);
        changed.UnionWith(Lookup(me).Friends);
    }

    void Publish(string? me = null, string message = "")
    {
        if (me != null) changed.Add(me);
        foreach (string code in changed)
        {
            if (!online.TryGetValue(code, out var p)) continue;
            var a = users[p.Id];
            var friends = a.Friends.Order(StringComparer.Ordinal).ToArray();
            p.Social(a.Code, friends, friends.Where(online.ContainsKey).ToArray(),
                a.Pending.ToArray(), a.Sent.ToArray(), a.Blocked.ToArray(), invitations[code].ToArray(),
                parties.TryGetValue(code, out var group) ? group.Members.ToArray() : Array.Empty<string>(),
                code == me ? message : "");
        }
        changed.Clear();
    }

    public void Input(Peer p, byte op, string code)
    {
        if (!Present(p)) return;
        string me = users[p.Id].Code;
        if (op == 11) { Publish(me); return; }
        if (op == 9) { LeaveParty(me); Publish(me, "방에서 나왔습니다."); return; }
        if (op == 10) { Start(me); return; }
        if (!CodeValid(code) || code == me || !byCode.ContainsKey(code))
        {
            Publish(me, "친구 코드 8자리를 확인하세요.");
            return;
        }
        string message = op switch
        {
            >= 1 and <= 5 => UpdateContacts(op, me, code),
            6 => Invite(me, code),
            7 => Accept(me, code),
            8 => Withdraw(code, me) ? "초대를 거절했습니다." : "이미 끝난 초대입니다.",
            _ => "사용할 수 없는 명령입니다."
        };
        Publish(me, message);
    }

    string UpdateContacts(byte op, string me, string code)
    {
        var a = Lookup(me).Copy();
        var b = Lookup(code).Copy();
        string message;
        switch (op)
        {
            case 1:
                if (!Pair(a, b)) return "친구 요청을 보낼 수 없습니다.";
                if (a.Friends.Contains(code)) return "이미 친구입니다.";
                if (a.Pending.Contains(code)) return "받은 요청에서 수락하세요.";
                if (a.Sent.Contains(code)) return "이미 요청을 보냈습니다.";
                if (a.Sent.Count >= Limit || b.Pending.Count >= Limit) return "친구 요청이 가득 찼습니다.";
                a.Sent.Add(code);
                b.Pending.Add(me);
                message = "친구 요청을 보냈습니다.";
                break;
            case 2:
                if (!Pair(a, b) || !a.Pending.Remove(code)) return "이미 끝난 요청입니다.";
                if (a.Friends.Count >= Limit || b.Friends.Count >= Limit) return "친구 목록이 가득 찼습니다.";
                b.Sent.Remove(me);
                a.Friends.Add(code);
                b.Friends.Add(me);
                message = "친구가 되었습니다.";
                break;
            case 3:
            case 4:
                if (op == 4)
                {
                    if (a.Blocked.Count >= Limit) return "차단 목록이 가득 찼습니다.";
                    if (!a.Blocked.Add(code)) return "이미 차단했습니다.";
                    message = "차단했습니다.";
                }
                else if (a.Friends.Contains(code)) message = "친구를 삭제했습니다.";
                else if (a.Pending.Contains(code) || a.Sent.Contains(code)) message = "요청을 삭제했습니다.";
                else return "이미 삭제했습니다.";
                a.Friends.Remove(code);
                b.Friends.Remove(me);
                a.Pending.Remove(code);
                b.Pending.Remove(me);
                a.Sent.Remove(code);
                b.Sent.Remove(me);
                break;
            default:
                if (!a.Blocked.Remove(code)) return "차단 목록에 없습니다.";
                message = "차단을 해제했습니다.";
                break;
        }
        Commit(new(users) { [byCode[me]] = a, [byCode[code]] = b });
        changed.Add(code);
        if (op is 3 or 4)
        {
            if (parties.TryGetValue(me, out var party) && party.Members.Contains(code))
            {
                if (party.Host == me) LeaveParty(code);
                else if (party.Host == code || op == 4) LeaveParty(me);
            }
            if (parties.TryGetValue(me, out party) && (party.Host == me || op == 4)) Withdraw(party.Host, code);
            if (parties.TryGetValue(code, out party) && (party.Host == code || op == 4)) Withdraw(party.Host, me);
        }
        return message;
    }

    string Invite(string me, string code)
    {
        if (!Lookup(me).Friends.Contains(code)) return "친구에게만 초대할 수 있습니다.";
        if (!online.ContainsKey(code) || parties.ContainsKey(code)) return "지금은 초대할 수 없습니다.";
        if (parties.TryGetValue(me, out var group))
        {
            if (group.Host != me) return "방장만 초대할 수 있습니다.";
            if (group.Members.Count == 4 || !Compatible(group, code)) return "지금은 초대할 수 없습니다.";
            if (group.Invited.Contains(code)) return "이미 초대했습니다.";
        }
        if (group?.Invited.Count >= Limit || invitations[code].Count >= Limit) return "초대 목록이 가득 찼습니다.";
        if (group == null)
        {
            ClearIncoming(me);
            parties.Add(me, group = new Party(me));
        }
        group.Invited.Add(code);
        invitations[code].Add(me);
        changed.Add(code);
        return "친구를 초대했습니다.";
    }

    bool Compatible(Party group, string code) =>
        group.Members.All(member => Pair(Lookup(member), Lookup(code)));

    string Accept(string me, string host)
    {
        if (parties.ContainsKey(me)) return "현재 방에서 먼저 나가세요.";
        if (!parties.TryGetValue(host, out var group) || group.Host != host ||
            !group.Invited.Contains(me) || !Lookup(me).Friends.Contains(host) ||
            group.Members.Count >= 4 || !Compatible(group, me)) return "참가할 수 없는 초대입니다.";
        group.Members.Add(me);
        parties.Add(me, group);
        ClearIncoming(me);
        changed.UnionWith(group.Members);
        foreach (var invited in group.Invited.ToArray())
            if (group.Members.Count == 4 || !Compatible(group, invited)) Withdraw(host, invited);
        return "방에 참가했습니다.";
    }

    bool Withdraw(string host, string guest)
    {
        if (!parties.TryGetValue(host, out var group) || group.Host != host || !group.Invited.Remove(guest))
            return false;
        invitations[guest].Remove(host);
        changed.Add(guest);
        if (group.Members.Count == 1 && group.Invited.Count == 0)
        {
            parties.Remove(host);
            changed.Add(host);
        }
        return true;
    }

    void ClearIncoming(string code)
    {
        foreach (string host in invitations[code].ToArray()) Withdraw(host, code);
    }

    void LeaveParty(string me)
    {
        if (!parties.TryGetValue(me, out var group)) return;
        changed.UnionWith(group.Members);
        if (group.Host == me)
        {
            foreach (var guest in group.Invited.ToArray()) Withdraw(me, guest);
            foreach (var member in group.Members) parties.Remove(member);
        }
        else
        {
            parties.Remove(me);
            group.Members.Remove(me);
            if (group.Members.Count == 1 && group.Invited.Count == 0) parties.Remove(group.Host);
        }
    }

    void Start(string me)
    {
        if (!parties.TryGetValue(me, out var group) || group.Host != me || group.Members.Count < 2)
        {
            Publish(me, "방장이 2~4명으로 시작할 수 있습니다.");
            return;
        }
        if (Launch == null || CanLaunch?.Invoke() == false)
        {
            Publish(me, "서버가 혼잡합니다. 잠시 후 다시 시작하세요.");
            return;
        }
        var players = group.Members.Select(c => online[c]).ToArray();
        LeaveParty(me);
        foreach (var member in group.Members) Offline(member);
        Publish();
        Launch(players);
    }
}
