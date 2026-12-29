#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast;

// All timestamps come from the server's monotonic clock.
internal sealed class RankedQueue
{
    const int InitialRange = 100, RangeStep = 50, MaxRange = 600;
    const double StepSeconds = 10, SmallMatchDelay = 12;
    readonly Dictionary<string, Entry> waiting = new(StringComparer.Ordinal);
    long nextOrder;

    sealed record Entry(string Id, int Rating, double Joined, long Order)
    {
        internal int Range(double now) => InitialRange + RangeStep *
            (int)Math.Clamp((now - Joined) / StepSeconds, 0, (MaxRange - InitialRange) / RangeStep);
    }

    public int Count { get { lock (waiting) return waiting.Count; } }
    public Func<string,string,bool>? Allowed { get; set; }

    public void Enqueue(string id, int rating, double now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        lock (waiting)
            waiting.TryAdd(id, new Entry(id, rating, now, nextOrder++));
    }

    public void Remove(string id)
    {
        lock (waiting) waiting.Remove(id);
    }

    public int Range(string id, double now)
    {
        lock (waiting) return waiting.TryGetValue(id, out var e) ? e.Range(now) : 0;
    }

    public int Candidates(string id, double now)
    {
        lock (waiting)
        {
            if (!waiting.TryGetValue(id, out var me)) return 0;
            int range = me.Range(now);
            return waiting.Values.Count(e =>
                Math.Abs((long)e.Rating - me.Rating) <= Math.Min(range, e.Range(now)) &&
                (e == me || Allowed?.Invoke(id, e.Id) != false));
        }
    }

    public string[]? Take(double now)
    {
        lock (waiting)
        {
            if (waiting.Count < 2) return null;
            // The oldest eligible player gets the largest, closest group.
            // Blocked players may sit anywhere in rating order, so consider
            // non-contiguous groups as well. Search depth is at most three.
            var players = waiting.Values.OrderBy(e => e.Order).ToArray();
            foreach (var first in players)
            {
                int minimum = now - first.Joined < SmallMatchDelay ? 4 : 2;
                int range = first.Range(now);
                long Distance(Entry e) => Math.Abs((long)e.Rating - first.Rating);
                var near = players.Where(e => e.Order > first.Order &&
                    Distance(e) <= Math.Min(range, e.Range(now)) &&
                    Allowed?.Invoke(first.Id, e.Id) != false).OrderBy(Distance).ToArray();
                if (near.Length < minimum - 1) continue;
                var selected = new Entry[4];
                selected[0] = first;
                int bestSize = 0, bestSpread = int.MaxValue;
                var best = new string[4];

                void Search(int start, int size, int low, int high, int limit)
                {
                    if (size >= minimum && (size > bestSize || size == bestSize && high - low < bestSpread))
                    {
                        bestSize = size;
                        bestSpread = high - low;
                        for (int i = 0; i < size; i++) best[i] = selected[i].Id;
                    }
                    if (size == 4) return;
                    for (int i = start; i < near.Length; i++)
                    {
                        var next = near[i];
                        if (size + near.Length - i < Math.Max(minimum, bestSize)) break;
                        if (bestSize == 4 && Distance(next) >= bestSpread) break;
                        int min = Math.Min(low, next.Rating), max = Math.Max(high, next.Rating);
                        int bound = Math.Min(limit, next.Range(now));
                        if (max - min > bound) continue;
                        bool blocked = false;
                        for (int j = 1; j < size; j++)
                            if (Allowed?.Invoke(selected[j].Id, next.Id) == false) { blocked = true; break; }
                        if (blocked) continue;
                        selected[size] = next;
                        Search(i + 1, size + 1, min, max, bound);
                    }
                }
                Search(0, 1, first.Rating, first.Rating, range);
                if (bestSize == 0) continue;
                var result = best[..bestSize];
                foreach (var id in result) waiting.Remove(id);
                return result;
            }
            return null;
        }
    }
}
