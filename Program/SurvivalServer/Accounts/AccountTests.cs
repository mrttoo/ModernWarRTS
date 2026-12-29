#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Coast;

internal static class AccountTests
{
    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    static void Check(bool valid, string stage)
    {
        if (!valid) throw new InvalidOperationException("Account test failed: " + stage);
    }

    public static async Task<string> RunAsync()
    {
        var directory = Directory.CreateTempSubdirectory("survival-account-test-");
        string file = Path.Combine(directory.FullName, "accounts.json");
        var clock = new Clock();
        string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string other = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        try
        {
            var store = new AccountStore(directory.FullName, clock);
            foreach (string name in new[] { "abc", "A name", "한글이름", "a-name", new string('a', 21) })
                Check((await store.RegisterAsync(name, password, id)).Status == AccountStatus.InvalidName, "name");
            foreach (string invalid in new[] { password[..14], password + "\n", new string('a', 129),
                        password[..13] + "🌊", password + "\uD800" })
                Check((await store.RegisterAsync("hero", invalid, id)).Status == AccountStatus.InvalidPassword, "password");

            var registrations = await Task.WhenAll(store.RegisterAsync("Blue_1", password, id),
                store.RegisterAsync("BLUE_1", password, id));
            var first = registrations.Single(r => r.Status == AccountStatus.Ok);
            Check(first.Id == id && first.Name == "blue_1" && first.Token?.Length == 32 &&
                registrations.Count(r => r.Status == AccountStatus.Linked) == 1 && store.IsLinked(id), "atomic linking");
            Check((await store.RegisterAsync("blue_1", password, other)).Status == AccountStatus.Taken &&
                !store.IsLinked(other), "unique name");
            var second = await store.RegisterAsync("sail", password[..14] + "🌊", other);
            Check(second.Status == AccountStatus.Ok && second.Id == other, "Unicode length");
            var json = File.ReadAllText(file);
            Check(!json.Contains(password) && !json.Contains(Convert.ToBase64String(first.Token!)) &&
                !json.Contains(Convert.ToHexString(first.Token!)), "credentials absent on disk");
            store = new AccountStore(directory.FullName, clock);
            Check(store.Resume(first.Token!).Id == id && store.Resume(new byte[31]).Status == AccountStatus.Expired,
                "session restart");
            Check((await store.LoginAsync("blue_1", password + "!")).Status == AccountStatus.Denied &&
                (await store.LoginAsync("missing", password)).Status == AccountStatus.Denied, "generic denial");
            var login = await store.LoginAsync("BlUe_1", password);
            Check(login.Id == id && login.Token?.Length == 32 && !login.Token.SequenceEqual(first.Token!), "second PC");
            store.Logout(first.Token!);
            store = new AccountStore(directory.FullName, clock);
            Check(store.Resume(first.Token!).Status == AccountStatus.Expired && store.Resume(login.Token!).Id == id,
                "session-specific logout");

            var folder = Directory.CreateDirectory(file + ".tmp");
            try
            {
                var saved = File.ReadAllText(file);
                Check((await store.LoginAsync("blue_1", password)).Status == AccountStatus.Storage &&
                    File.ReadAllText(file) == saved && store.Resume(login.Token!).Id == id, "write failure");
            }
            finally { folder.Delete(); }

            AccountReply newest = login;
            for (int i = 0; i < 5; ++i) newest = await store.LoginAsync("blue_1", password);
            Check(store.Resume(login.Token!).Status == AccountStatus.Expired && store.Resume(newest.Token!).Id == id,
                "five session cap");
            clock.Now = clock.Now.AddDays(30);
            Check(store.Resume(newest.Token!).Status == AccountStatus.Expired, "expiry");

            var data = JsonNode.Parse(File.ReadAllText(file))!;
            var row = data["Accounts"]![0]!.AsObject();
            row.Remove("Sessions");
            foreach (string bad in new[] { data.ToJsonString(), "{" })
            {
                File.WriteAllText(file, bad);
                bool rejected = false;
                try { _ = new AccountStore(directory.FullName, clock); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected && File.ReadAllText(file) == bad, "fail closed");
            }
        }
        finally
        {
            File.Delete(file);
            directory.Delete();
        }
        return "PASS Accounts: linking, cross-PC login, persistence, logout, expiry, rollback, corrupt data";
    }
}
