#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Coast;

// One server owns the data directory. Only server-derived player IDs, final
// placements and ratings go to disk. Every game is committed as one unit.
internal sealed class RatingsStore
{
    const int Start = 1200, K = 32;
    readonly string path;
    readonly Dictionary<string, (int Rating, int Games)> players = new(StringComparer.Ordinal);
    readonly Dictionary<string, Result> history = new(StringComparer.Ordinal);

    sealed record Result(string MatchId, string[] Ids, int[] Places, int[] Scores);
    sealed record Ledger(int Version, Result[] Matches);

    public RatingsStore(string directory)
    {
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "ratings.json");
        try
        {
            using var file = File.OpenRead(path);
            var ledger = JsonSerializer.Deserialize<Ledger>(file);
            if (ledger?.Version != 1 || ledger.Matches is null)
                throw new InvalidDataException("Unsupported ratings ledger.");
            foreach (var result in ledger.Matches)
            {
                if (result is null || !Valid(result.MatchId, result.Ids, result.Places) ||
                    history.ContainsKey(result.MatchId) || result.Scores is null ||
                    !Scores(result.Ids, result.Places).SequenceEqual(result.Scores))
                    throw new InvalidDataException("Inconsistent ratings ledger.");
                Apply(result);
            }
        }
        catch (FileNotFoundException) { /* First launch. */ }
        catch (JsonException e)
        {
            // Never replace unreadable ratings with an empty ladder.
            throw new InvalidDataException("Unreadable ratings ledger.", e);
        }
    }

    public int Rating(string id)
    {
        lock (history) return players.TryGetValue(id, out var p) ? p.Rating : Start;
    }

    public int Games(string id)
    {
        lock (history) return players.TryGetValue(id, out var p) ? p.Games : 0;
    }

    static bool Valid(string matchId, string[] ids, int[] places) =>
        !string.IsNullOrWhiteSpace(matchId) && ids is { Length: >= 2 and <= 4 } &&
        places?.Length == ids.Length && !ids.Any(string.IsNullOrWhiteSpace) &&
        ids.Distinct(StringComparer.Ordinal).Count() == ids.Length &&
        places.All(p => p >= 1 && p <= ids.Length);

    int[] Scores(string[] ids, int[] places)
    {
        var before = ids.Select(Rating).ToArray();
        var change = new double[ids.Length];
        // Each opponent is worth 1/(N-1) of a game. Equal survival ranks draw.
        for (int i = 0; i < ids.Length; i++)
        for (int j = i + 1; j < ids.Length; j++)
        {
            double actual = places[i] == places[j] ? .5 : places[i] < places[j] ? 1 : 0;
            double expected = 1 / (1 + Math.Pow(10, (before[j] - before[i]) / 400.0));
            double delta = K * (actual - expected) / (ids.Length - 1);
            change[i] += delta;
            change[j] -= delta;
        }
        return before.Select((rating, i) =>
            rating + (int)Math.Round(change[i], MidpointRounding.AwayFromZero)).ToArray();
    }

    public int[] Settle(string matchId, string[] ids, int[] places)
    {
        if (!Valid(matchId, ids, places)) throw new ArgumentException("Invalid match standings.");
        lock (history)
        {
            if (history.TryGetValue(matchId, out var existing))
            {
                if (!existing.Ids.SequenceEqual(ids) || !existing.Places.SequenceEqual(places))
                    throw new InvalidOperationException("Match already settled with different standings.");
                return existing.Scores.ToArray();
            }

            var result = new Result(matchId, ids.ToArray(), places.ToArray(), Scores(ids, places));
            var ledger = new Ledger(1, history.Values.Append(result).ToArray());
            RankingFiles.Save(path, ledger);
            Apply(result);
            return result.Scores.ToArray();
        }
    }

    void Apply(Result result)
    {
        history.Add(result.MatchId, result);
        for (int i = 0; i < result.Ids.Length; i++)
        {
            string id = result.Ids[i];
            players[id] = (result.Scores[i], Games(id) + 1);
        }
    }
}

internal static class RankingFiles
{
    public static void Save<T>(string path, T data)
    {
        string temp = path + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, data);
                file.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            throw;
        }
    }
}
