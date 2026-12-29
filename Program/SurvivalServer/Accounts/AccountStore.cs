#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Coast;

internal sealed record AccountReply(AccountStatus Status, string? Id = null, string? Name = null, byte[]? Token = null);

// Registration binds the current guest's existing player ID permanently.
// Ratings, friend codes and blocks continue to use that ID across all PCs.
internal sealed class AccountStore
{
    const int Iterations = 220_000, MaxSessions = 5;
    static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    static readonly JsonSerializerOptions Format = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    static readonly PasswordHasher<string> Hasher = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3, IterationCount = Iterations
    }));
    static readonly string DummyHash = Hasher.HashPassword("", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    sealed record Session(string Digest, DateTimeOffset Expires);
    sealed record Account(string Name, string Id, string Hash, Session[] Sessions);
    sealed record Ledger(int Version, Account[] Accounts);

    // Publish an immutable snapshot only after the atomic file replacement.
    // Checking a session or guest link never waits on password hashing or disk.
    sealed class Index
    {
        public readonly Dictionary<string, Account> Names = new(StringComparer.Ordinal);
        public readonly HashSet<string> Players = new(StringComparer.Ordinal);
        public readonly Dictionary<string, (Account Owner, DateTimeOffset Expires)> Tokens = new(StringComparer.Ordinal);

        public Index(IEnumerable<Account> accounts)
        {
            foreach (var a in accounts)
            {
                if (a == null || !ValidName(a.Name) || a.Name != a.Name.ToLowerInvariant() ||
                    !DigestValid(a.Id) || !HashValid(a.Hash) || a.Sessions is not { Length: <= MaxSessions } ||
                    !Names.TryAdd(a.Name, a) || !Players.Add(a.Id))
                    throw new InvalidDataException("Invalid account record.");
                foreach (var s in a.Sessions)
                    if (s == null || !DigestValid(s.Digest) || s.Expires <= DateTimeOffset.UnixEpoch ||
                        !Tokens.TryAdd(s.Digest, (a, s.Expires)))
                        throw new InvalidDataException("Invalid session record.");
            }
        }
    }

    readonly string path;
    readonly TimeProvider time;
    readonly object writes = new();
    readonly SemaphoreSlim hashSlots = new(2, 2);
    volatile Index current;

    public AccountStore(string directory, TimeProvider? clock = null)
    {
        time = clock ?? TimeProvider.System;
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "accounts.json");
        try
        {
            using var file = File.OpenRead(path);
            var ledger = JsonSerializer.Deserialize<Ledger>(file, Format);
            if (ledger?.Version != 1 || ledger.Accounts == null)
                throw new InvalidDataException("Unsupported account data.");
            current = new Index(ledger.Accounts);
        }
        catch (FileNotFoundException) { current = new Index(Array.Empty<Account>()); }
        catch (JsonException e) { throw new InvalidDataException("Unreadable account data.", e); }
    }

    static bool DigestValid(string text) => text?.Length == 64 && text.All(char.IsAsciiHexDigitUpper);
    static bool ValidName(string text) => text is { Length: >= 4 and <= 20 } &&
        text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    static bool ValidPassword(string text)
    {
        if (text is not { Length: >= 15 and <= 256 }) return false;
        int count = 0;
        for (int i = 0; i < text.Length;)
        {
            if (!Rune.TryGetRuneAt(text, i, out var rune) || Rune.IsControl(rune) || ++count > 128) return false;
            i += rune.Utf16SequenceLength;
        }
        return count >= 15;
    }

    // Identity V3 metadata for the configured SHA-512 hasher. Reject malformed
    // or excessive work factors before handing persisted data to Identity.
    static bool HashValid(string text)
    {
        Span<byte> bytes = stackalloc byte[61];
        return text?.Length == 84 && Convert.TryFromBase64String(text, bytes, out var n) && n == bytes.Length &&
            bytes[0] == 1 && BinaryPrimitives.ReadUInt32BigEndian(bytes[1..]) == 2 &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[5..]) is >= Iterations and <= 1_000_000 &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[9..]) == 16;
    }

    static string Digest(byte[] token) => Convert.ToHexString(SHA256.HashData(token));
    public bool IsLinked(string id) => current.Players.Contains(id);

    public Task<AccountReply> RegisterAsync(string username, string password, string id)
    {
        if (!ValidName(username)) return Task.FromResult(new AccountReply(AccountStatus.InvalidName));
        if (!ValidPassword(password)) return Task.FromResult(new AccountReply(AccountStatus.InvalidPassword));
        if (!DigestValid(id)) return Task.FromResult(new AccountReply(AccountStatus.Denied));
        string name = username.ToLowerInvariant();
        return HashAsync(() =>
        {
            string hash = Hasher.HashPassword(name, password);
            lock (writes)
            {
                if (IsLinked(id)) return new AccountReply(AccountStatus.Linked);
                if (current.Names.ContainsKey(name)) return new AccountReply(AccountStatus.Taken);
                return Issue(new Account(name, id, hash, Array.Empty<Session>()));
            }
        });
    }

    public Task<AccountReply> LoginAsync(string username, string password)
    {
        if (!ValidName(username) || !ValidPassword(password)) return Task.FromResult(new AccountReply(AccountStatus.Denied));
        string name = username.ToLowerInvariant();
        return HashAsync(() =>
        {
            current.Names.TryGetValue(name, out var saved);
            var verified = Hasher.VerifyHashedPassword(name, saved?.Hash ?? DummyHash, password);
            if (saved == null || verified == PasswordVerificationResult.Failed) return new AccountReply(AccountStatus.Denied);
            lock (writes) return Issue(current.Names[name]);
        });
    }

    async Task<AccountReply> HashAsync(Func<AccountReply> work)
    {
        if (!hashSlots.Wait(0)) return new AccountReply(AccountStatus.Busy);
        try { return await Task.Run(work).ConfigureAwait(false); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new AccountReply(AccountStatus.Storage);
        }
        finally { hashSlots.Release(); }
    }

    AccountReply Issue(Account account)
    {
        var now = time.GetUtcNow();
        var token = RandomNumberGenerator.GetBytes(32);
        var sessions = account.Sessions.Where(s => s.Expires > now).TakeLast(MaxSessions - 1)
            .Append(new Session(Digest(token), now + Lifetime)).ToArray();
        Commit(account with { Sessions = sessions });
        return new AccountReply(AccountStatus.Ok, account.Id, account.Name, token);
    }

    public AccountReply Resume(byte[] token)
    {
        if (token?.Length != 32 || !current.Tokens.TryGetValue(Digest(token), out var entry) ||
            entry.Expires <= time.GetUtcNow()) return new AccountReply(AccountStatus.Expired);
        return new AccountReply(AccountStatus.Ok, entry.Owner.Id, entry.Owner.Name, token);
    }

    public void Logout(byte[] token)
    {
        if (token?.Length != 32) return;
        var digest = Digest(token);
        lock (writes)
        {
            if (!current.Tokens.TryGetValue(digest, out var entry)) return;
            Commit(entry.Owner with { Sessions = entry.Owner.Sessions.Where(s => s.Digest != digest).ToArray() });
        }
    }

    void Commit(Account account)
    {
        var rows = current.Names.Values.Where(a => a.Name != account.Name).Append(account).ToArray();
        var next = new Index(rows);
        RankingFiles.Save(path, new Ledger(1, rows));
        current = next;
    }
}
