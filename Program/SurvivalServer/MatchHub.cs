#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Coast;

// All mutations, including disconnects and match settlement, run on the
// server's simulation loop. A socket never supplies a seat or a result.
internal sealed class MatchHub
{
    const int MaxMatches = 24, MaxWaiting = 64;
    const double IdleLimit = 600, Step = 1.0 / Battle.Hz;
    readonly RankedQueue queue = new();
    readonly RatingsStore ratings;
    readonly SocialHub social;
    readonly Dictionary<string, Player> players = new(StringComparer.Ordinal);
    readonly List<Arena> games = new();
    double clock;
    bool stopping;

    sealed class Player(Peer peer, double now)
    {
        public readonly Peer Peer = peer;
        public readonly double Joined = now;
        public double NextUpdate, LastOrder;
        public Arena? Game;
        public int Team;
        public bool Left, SendFailed;
    }

    sealed class Arena
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        public readonly Player[] Seats;
        public readonly SurvivalLan Simulation;
        public readonly bool Ranked;
        public double LastUpdate, Accumulator;

        public Arena(Player[] seats, bool ranked, double now)
        {
            Seats = seats;
            Ranked = ranked;
            LastUpdate = now;
            Simulation = SurvivalLan.Dedicated(seats.Length, Send, seats.All(p => p.Peer.SupportsRepairs),
                seats.All(p => p.Peer.SupportsMedics), seats.All(p => p.Peer.SupportsTiers),
                seats.All(p => p.Peer.SupportsTierEconomy), seats.All(p => p.Peer.SupportsTurrets),
                seats.All(p => p.Peer.SupportsTierSight), seats.All(p => p.Peer.SupportsBaseHealth),
                seats.Select((p,i)=>p.Peer.SupportsCrashes?1<<(i+1):0).Sum(),
                seats.Select((p,i)=>p.Peer.SupportsFireRoutes?1<<(i+1):0).Sum(),
                seats.All(p=>p.Peer.SupportsCover),
                seats.Select((p,i)=>p.Peer.SupportsFortHP?1<<(i+1):0).Sum(),
                seats.Select((p,i)=>p.Peer.SupportsForest?1<<(i+1):0).Sum(),
                seats.All(p=>p.Peer.SupportsWeather),
                seats.All(p=>p.Peer.SupportsStrikes),
                seats.Select((p,i)=>p.Peer.SupportsUpgradeTimers?1<<(i+1):0).Sum(),
                seats.Select((p,i)=>p.Peer.SupportsAutoUpgrades?1<<(i+1):0).Sum());
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].Team = i + 1;
                seats[i].Game = this;
                seats[i].LastOrder = now;
            }
        }

        void Send(int team, byte[] packet)
        {
            var player = Seats[team - 1];
            if (player.Left || player.SendFailed) return;
            try { player.Peer.Game(packet); }
            // Defer departure until iteration over the recipients has ended.
            catch (Exception) { player.SendFailed = true; }
        }
    }

    public int Waiting => queue.Count;
    public int Matches => games.Count;
    public int Connected => players.Count;
    public bool HasPlayer(string id) => players.ContainsKey(id);
    public (int,int) Stats(string id) => (ratings.Rating(id),ratings.Games(id));

    public MatchHub(string dataDirectory)
    {
        ratings = new RatingsStore(dataDirectory);
        social = new SocialHub(dataDirectory);
        queue.Allowed = social.Allowed;
        social.CanLaunch = () => !stopping && games.Count < MaxMatches;
        social.Launch = group => Start(group.Select(p => players[p.Id]).ToArray(), false);
    }

    // Old socket callbacks cannot remove a newer session with the same ID.
    Player? Current(Peer p) => players.TryGetValue(p.Id, out var player) &&
        ReferenceEquals(player.Peer, p) && !player.Left ? player : null;

    static bool Reject(Peer peer, RejectCode code)
    {
        try { peer.Reject(code); }
        catch (Exception) { /* The peer may already have disconnected. */ }
        return false;
    }

    public bool Join(Peer p, double now)
    {
        clock = now;
        if (players.ContainsKey(p.Id)) return Reject(p, RejectCode.Duplicate);
        if (stopping || players.Count - games.Sum(g => g.Seats.Length) >= MaxWaiting)
            return Reject(p, RejectCode.Busy);
        var player = new Player(p, now);
        players.Add(p.Id, player);
        try
        {
            if (p.Friendly) social.Join(p);
            else
            {
                queue.Enqueue(p.Id, ratings.Rating(p.Id), now);
                Status(player);
            }
            return true;
        }
        catch (Exception)
        {
            Leave(p);
            return Reject(p, RejectCode.Storage);
        }
    }

    void Status(Player player)
    {
        var id = player.Peer.Id;
        player.NextUpdate = clock + 1;
        player.Peer.QueueStatus(ratings.Rating(id), ratings.Games(id), queue.Candidates(id, clock),
            queue.Range(id, clock), (int)Math.Max(0, clock - player.Joined));
    }

    public void Leave(Peer p)
    {
        if (stopping || Current(p) is not { } player) return;
        player.Left = true;
        if (player.Game is not { } game)
        {
            players.Remove(p.Id);
            if (!p.Friendly) queue.Remove(p.Id);
            else
            {
                try { social.Leave(p); }
                catch (Exception e) { Console.Error.WriteLine($"Social leave failed ({e.GetType().Name})"); }
            }
            return;
        }
        // Keep the player's ID reserved until all placements are final. Only
        // their socket and troops are gone, the rating still counts this game.
        try
        {
            game.Simulation.DedicatedLeave(player.Team);
            if (game.Simulation.Match.Finished) Finish(game);
        }
        catch (Exception e) { Abort(game, e); }
    }

    void Disconnect(Player player, RejectCode code)
    {
        Reject(player.Peer, code);
        Leave(player.Peer);
    }

    public void SocialInput(Peer p, byte op, string code)
    {
        if (Current(p) is not { } player) return;
        if (!p.Friendly) { Disconnect(player, RejectCode.Invalid); return; }
        // A refresh or a second click on Start may already be in transit.
        if (player.Game != null) return;
        try { social.Input(p, op, code); }
        catch (Exception) { Disconnect(player, RejectCode.Storage); }
    }

    public void Input(Peer p, byte[] framed, double now)
    {
        clock = now;
        if (Current(p) is not { } player) return;
        if (player.Game is not { } game) { Disconnect(player, RejectCode.Invalid); return; }
        try
        {
            game.Simulation.DedicatedInput(player.Team, framed);
            if (framed.Length > 5) player.LastOrder = now;
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            Disconnect(player, RejectCode.Invalid);
        }
        catch (Exception e) { Abort(game, e); }
    }

    void Start(Player[] seats, bool ranked)
    {
        Arena? game = null;
        try
        {
            if (ranked) Random.Shared.Shuffle(seats);
            game = new Arena(seats, ranked, clock);
            games.Add(game);
            game.Simulation.DedicatedStart();
        }
        catch (Exception e)
        {
            if (game != null) Abort(game, e);
            else foreach (var s in seats) Disconnect(s, RejectCode.Invalid);
        }
    }

    public void Tick(double now)
    {
        if (stopping) return;
        clock = now;
        for (int i = games.Count - 1; i >= 0; --i)
        {
            var game = games[i];
            try { Advance(game); }
            catch (Exception e) { Abort(game, e); }
        }
        while (games.Count < MaxMatches && queue.Take(now) is { } ids)
            Start(ids.Select(id => players[id]).ToArray(), true);

        if (Waiting == 0) return;
        foreach (var player in players.Values)
        {
            if (player.Game != null || player.Peer.Friendly || player.NextUpdate > now) continue;
            try { Status(player); }
            catch (Exception) { Disconnect(player, RejectCode.Timeout); }
        }
    }

    void Advance(Arena game)
    {
        var room = game.Simulation;
        foreach (var seat in game.Seats)
        {
            if (seat.Left) continue;
            if (seat.SendFailed || !room.Match.Eliminated(seat.Team) && clock - seat.LastOrder >= IdleLimit)
            {
                Disconnect(seat, RejectCode.Timeout);
                if (room.Closed) return;
            }
        }

        // Bound catch-up work after a stall so other matches keep making progress.
        game.Accumulator += Math.Clamp(clock - game.LastUpdate, 0, 5 * Step);
        game.LastUpdate = clock;
        while (game.Accumulator + 1e-9 >= Step && !room.Match.Finished)
        {
            game.Accumulator -= Step;
            room.DedicatedStep();
        }
        if (room.Match.Finished) Finish(game);
    }

    void Release(Arena game)
    {
        games.Remove(game);
        game.Simulation.Dispose();
        foreach (var seat in game.Seats) players.Remove(seat.Peer.Id);
    }

    void Abort(Arena game, Exception error)
    {
        Console.Error.WriteLine($"Match {game.Id} aborted ({error.GetType().Name})");
        Release(game);
        foreach (var s in game.Seats)
            if (!s.Left) Reject(s.Peer, RejectCode.Invalid);
    }

    void Finish(Arena game)
    {
        var match = game.Simulation.Match;
        var seats = game.Seats;
        var ids = seats.Select(s => s.Peer.Id).ToArray();
        // The conqueror beats a player eliminated on the final tick. Otherwise
        // equal survival times are tied, even when everyone has forfeited.
        var duration = seats.Select(s => s.Team == match.Winner ? int.MaxValue : match.SurvivalTicks(s.Team)).ToArray();
        var places = duration.Select(t => 1 + duration.Count(other => other > t)).ToArray();
        Release(game);
        if (game.Ranked)
        {
            try { ratings.Settle(game.Id, ids, places); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"Rating commit for {game.Id} failed ({e.GetType().Name})");
                foreach (var s in seats)
                    if (!s.Left) Reject(s.Peer, RejectCode.Storage);
                return;
            }
        }
        for (int i = 0; i < seats.Length; ++i)
        {
            if (seats[i].Left) continue;
            try { seats[i].Peer.Result(ratings.Rating(ids[i]), ratings.Games(ids[i]), places[i]); }
            catch (Exception) { /* A disconnected player can read their rating on the next join. */ }
        }
    }

    public void Shutdown()
    {
        if (stopping) return;
        stopping = true;
        foreach (var game in games) game.Simulation.Dispose();
        games.Clear();
        foreach (string id in players.Keys) queue.Remove(id);
        players.Clear();
    }
}
