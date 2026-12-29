using System.Security.Cryptography;
using Coast;

internal static class AccountIntegration
{
    // The existing duel left A with 1184 points, B with 1216 and a mutual
    // friendship. Use their real records, without reading the server's files.
    public static void Run(string dll, string directory, byte[] guestA, byte[] guestB,
        string codeA, string codeB)
    {
        string name = "pilot_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(5)).ToLowerInvariant();
        string password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        byte[] first = null, second = null;
        try
        {
            using (var server = new TestServer(dll, directory))
            {
                first = Authenticate(server, AccountOp.Register, guestA, name, password);
                Check(!first.SequenceEqual(guestA), "registration issues a new session");
                Rejected(server, guestA, false, RejectCode.Linked, "linked guest token retired");
                using (var duplicate = new AccountCall(server.Endpoint, AccountOp.Register, guestB,
                    name.ToUpperInvariant(), password))
                    Expect(server, duplicate, AccountStatus.Taken);
                CheckRating(server, guestB, false, 1216);
                Console.WriteLine("PASS account links ranked guest, retires guest key and preserves unrelated profile");
            }

            using (var server = new TestServer(dll, directory))
            {
                // PC 2 only knows the account name and password. PC 1 has a
                // saved session that should survive the service restart.
                second = Authenticate(server, AccountOp.Login, null, name.ToUpperInvariant(), password);
                Check(!first.SequenceEqual(second), "distinct sessions");
                VerifyResume(server, first, name);
                var queued = server.Join(first, session: true);
                server.Wait(() => queued.Queued, "first PC joined after restart");
                Rejected(server, second, true, RejectCode.Duplicate, "same account cannot join twice");
                Check(!queued.Closed && queued.Elo == 1184 && queued.Games == 1, "first PC retains queue");
                queued.Dispose();
                server.WaitForEmpty();
                using (var logout = new AccountCall(server.Endpoint, AccountOp.Logout, first, "", ""))
                    Expect(server, logout, AccountStatus.Ok);
                VerifyResume(server, second, name);
                CheckRating(server, second, true, 1184);
                Console.WriteLine("PASS independent PC sessions, single active seat and targeted logout");
            }

            using (var server = new TestServer(dll, directory))
            {
                using (var expired = new AccountCall(server.Endpoint, AccountOp.Resume, first, "", ""))
                    Expect(server, expired, AccountStatus.Expired);
                Rejected(server, first, true, RejectCode.Expired, "revoked session cannot queue after restart");
                Rejected(server, guestA, false, RejectCode.Linked, "linked guest cannot queue after restart");
                VerifyResume(server, second, name);
                var a = server.Join(second, social: true, session: true);
                var b = server.Join(guestB, social: true);
                server.Wait(() => a.Online.Contains(codeB) && b.Online.Contains(codeA), "mutual presence");
                Check(a.MyCode == codeA && b.MyCode == codeB &&
                    a.Friends.SequenceEqual(new[] { codeB }) && b.Friends.SequenceEqual(new[] { codeA }),
                    "same friend codes and lists on PC 2");
                a.FriendCommand(6, codeB);
                server.Wait(() => b.Invites.Contains(codeA), "invitation from migrated account");
                Console.WriteLine("PASS cross-PC ELO, friend codes, lists, invites and logout survive restart");
            }
        }
        finally
        {
            if (first != null) CryptographicOperations.ZeroMemory(first);
            if (second != null) CryptographicOperations.ZeroMemory(second);
        }
    }

    static byte[] Authenticate(TestServer server, AccountOp op, byte[] token, string name, string password)
    {
        using var call = new AccountCall(server.Endpoint, op, token, name, password);
        Expect(server, call, AccountStatus.Ok);
        Check(string.Equals(call.Name, name, StringComparison.OrdinalIgnoreCase) &&
            call.Token?.Length == 32 && call.Elo == 1184 && call.Games == 1, "migrated profile");
        return call.Token;
    }

    static void VerifyResume(TestServer server, byte[] session, string name)
    {
        var resumed = Authenticate(server, AccountOp.Resume, session, name, "");
        Check(resumed.SequenceEqual(session), "resume keeps session");
        CryptographicOperations.ZeroMemory(resumed);
    }

    static void Expect(TestServer server, AccountCall call, AccountStatus expected)
    {
        server.Wait(call.Poll, "account response", 25);
        Check(call.Status == expected, $"expected {expected}, received {call.Status}");
    }

    static void Rejected(TestServer server, byte[] token, bool session, RejectCode reason, string step)
    {
        using var client = server.Join(token, session: session);
        server.Wait(() => client.Closed || client.Queued, step);
        Check(client.Rejection == reason && client.Closed && !client.Queued && client.Match == null, step);
    }

    static void CheckRating(TestServer server, byte[] token, bool session, int expected)
    {
        using var client = server.Join(token, session: session);
        server.Wait(() => client.Queued, "read rating");
        Check(client.Elo == expected && client.Games == 1, "rating and games");
        client.Dispose();
        server.WaitForEmpty();
    }

    static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("Account integration test failed: " + step);
    }
}
