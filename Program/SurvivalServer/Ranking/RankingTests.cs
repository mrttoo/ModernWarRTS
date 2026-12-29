#nullable enable
using System;
using System.IO;
using System.Linq;

namespace Coast;

internal static class RankingTests
{
    static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException("Ranking test failed: " + step);
    }

    static void QueueTests()
    {
        var queue = new RankedQueue();
        queue.Enqueue("solo", 2000, 0);
        queue.Enqueue("a", 1200, 1);
        queue.Enqueue("a", 2000, 3);
        queue.Enqueue("b", 1210, 3);
        queue.Enqueue("c", 1220, 4);
        Check(queue.Count == 4 && queue.Take(4) == null, "duplicate and outlier");
        queue.Enqueue("far", 1280, 5);
        queue.Enqueue("d", 1230, 6);
        Check(queue.Take(6)?.SequenceEqual(new[] { "a", "b", "c", "d" }) == true &&
            queue.Count == 2, "closest four past a waiting outlier");
        queue.Remove("far");
        queue.Enqueue("new", 2160, 20);
        Check(queue.Range("solo", 20) == 200 && queue.Range("new", 20) == 100 &&
            queue.Candidates("solo", 20) == 1 && queue.Take(20) == null, "mutual range");
        Check(queue.Take(39) == null && queue.Candidates("new", 40) == 2 &&
            queue.Take(40)?.Length == 2, "range expansion");
        queue.Enqueue("center", 1300, 50);
        queue.Enqueue("left", 1200, 51);
        queue.Enqueue("right", 1400, 52);
        queue.Enqueue("near", 1305, 53);
        Check(queue.Take(54) == null && queue.Take(61.9) == null, "spread and delay");
        Check(queue.Take(62)?.Length == 3 && queue.Count == 1, "three-player fallback");
        queue.Remove("left");
        queue.Remove("right");
        queue.Enqueue("a", 1200, 100);
        queue.Enqueue("b", 1201, 100);
        Check(queue.Take(111.9) == null && queue.Take(112)?.Length == 2 &&
            queue.Count == 0 && queue.Take(200) == null, "two-player fallback and removal");
        queue.Allowed = (a,b) => !(a == "a" && b == "b" || a == "b" && b == "a");
        foreach (var id in new[] { "c", "a", "b", "d", "e" }) queue.Enqueue(id, 1200, 201);
        var count = queue.Candidates("b", 201);
        var group = queue.Take(201);
        Check(count == 4 && group?.Length == 4 && !(group.Contains("a") && group.Contains("b")),
            "skip blocked pairs within a full group");
    }

    public static string Run()
    {
        QueueTests();
        var dir = Directory.CreateTempSubdirectory("survival-rank-test-");
        string path = Path.Combine(dir.FullName, "ratings.json");
        try
        {
            var store = new RatingsStore(dir.FullName);
            Check(store.Games("a") == 0 && store.Rating("a") == 1200, "new player");
            string[] seats = { "a", "b" };
            int[] places = { 1, 2 };
            var scores = store.Settle("one", seats, places);
            Check(scores.SequenceEqual(new[] { 1216, 1184 }), "duel");
            scores[0] = 0;
            var again = store.Settle("one", seats, places);
            Check(again[0] == 1216 && store.Games("a") == 1, "duplicate");
            var upset = store.Settle("two", seats, new[] { 2, 1 });
            Check(upset[0] < 1200 && upset.Sum() == 2400, "upset");
            var four = store.Settle("four", new[] { "c", "d", "e", "f" }, new[] { 1, 2, 2, 4 });
            Check(four.SequenceEqual(new[] { 1216, 1200, 1200, 1184 }), "four-player tie");
            var restored = new RatingsStore(dir.FullName);
            Check(restored.Settle("one", seats, places).SequenceEqual(again) &&
                restored.Games("a") == 2 && restored.Rating("a") == upset[0] &&
                restored.Rating("f") == 1184, "restart and old duplicate");
            bool rejected = false;
            try { restored.Settle("duplicate", new[] { "c", "c" }, places); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected && restored.Games("c") == 1, "duplicate account");
            File.WriteAllText(path, "{");
            rejected = false;
            try { _ = new RatingsStore(dir.FullName); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && File.ReadAllText(path) == "{", "preserve corrupt data");
        }
        finally
        {
            File.Delete(path);
            dir.Delete();
        }
        return "PASS Ranking: closest 2-4, widening, queue cancellation, ELO, ties, retry, restart, corrupt data";
    }
}
