using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

internal sealed class LottoDraw
{
    public readonly int Round;
    public readonly string Date;
    public readonly int[] Main;
    public readonly int Bonus;

    public LottoDraw(object[] row)
    {
        Round = (int)row[0];
        Date = (string)row[1];
        Main = ((object[])row[2]).Cast<int>().ToArray();
        Bonus = (int)row[3];
    }
}

internal struct PathPosition
{
    public double X, Y, ReturnRate;

    public double Distance { get { return Math.Sqrt(X * X + Y * Y); } }
}

internal sealed class LottoModel
{
    public const int Combinations = 8145060;
    public const double NumberChance = 6.0 / 45;
    public const double SumMean = 138;
    public const double OddMean = 6.0 * 23 / 45;
    private static readonly double SumDeviation = Math.Sqrt(897);
    private static readonly double OddDeviation = Math.Sqrt(6.0 * 23 / 45 * 22 / 45 * 39 / 44);
    public static readonly int[] Numbers = Enumerable.Range(1, 45).ToArray();
    public static readonly int[] PrizeCombinations = { 1, 6, 228, 11115, 182780 };
    public static readonly double FairPrizeChance = (double)PrizeCombinations.Sum() / Combinations;
    public readonly LottoDraw[] Draws;
    public readonly PathPosition[] Path;

    public static LottoModel Embedded()
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("OfficialDraws.json")))
            return new LottoModel(reader.ReadToEnd());
    }

    public LottoModel(string json)
    {
        var data = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
        Draws = ((object[])data["draws"]).Select(row => new LottoDraw((object[])row)).ToArray();
        if (Draws.Length == 0 || Draws.Where((draw, i) => draw.Round != i + 1 || draw.Main.Length != 6 ||
            draw.Date != new DateTime(2002, 12, 7).AddDays(i * 7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ||
            !draw.Main.SequenceEqual(draw.Main.OrderBy(n => n)) ||
            draw.Main.Concat(new[] { draw.Bonus }).Distinct().Count() != 7 ||
            draw.Main.Concat(new[] { draw.Bonus }).Any(n => n < 1 || n > 45)).Any())
            throw new InvalidDataException("당첨 기록의 회차 또는 번호가 올바르지 않습니다.");

        Path = BuildPath(Draws.Select(draw => draw.Main));
    }

    public static int Odds(int[] ticket)
    {
        return ticket.Count(number => (number & 1) != 0);
    }

    public static PathPosition AddStep(PathPosition previous, int[] ticket)
    {
        return new PathPosition
        {
            X = previous.X + (ticket.Sum() - SumMean) / SumDeviation,
            Y = previous.Y + (Odds(ticket) - OddMean) / OddDeviation
        };
    }

    public static PathPosition[] BuildPath(IEnumerable<int[]> history)
    {
        var path = new List<PathPosition> { new PathPosition() };
        double towardCenter = 0, positionSquared = 0;
        foreach (int[] ticket in history)
        {
            PathPosition previous = path[path.Count - 1];
            PathPosition step = AddStep(new PathPosition(), ticket);
            towardCenter -= previous.X * step.X + previous.Y * step.Y;
            positionSquared += previous.X * previous.X + previous.Y * previous.Y;
            var current = new PathPosition
            {
                X = previous.X + step.X,
                Y = previous.Y + step.Y,
                ReturnRate = positionSquared == 0 ? 0 : Math.Max(0, towardCenter / positionSquared)
            };
            path.Add(current);
        }
        return path.ToArray();
    }

    public static double[] Weights(PathPosition state)
    {
        double magnitude = state.Distance * state.ReturnRate;
        double rate = magnitude > .35 ? state.ReturnRate * .35 / magnitude : state.ReturnRate;
        return Numbers.Select(number => Math.Exp(-rate * (state.X * (number - SumMean / 6) / SumDeviation +
            state.Y * ((number & 1) - OddMean / 6) / OddDeviation))).ToArray();
    }

    private static double[] EmptyMass() { return new double[] { 1, 0, 0, 0, 0, 0, 0 }; }

    private static void AddWeight(double[] mass, double weight)
    {
        for (int k = 6; k > 0; k--) mass[k] += weight * mass[k - 1];
    }

    // suffix[i][k] is the total weight of all k-number subsets starting at index i or later.
    private static double[][] SuffixWeights(double[] weights)
    {
        var suffix = new double[weights.Length + 1][];
        suffix[weights.Length] = EmptyMass();
        for (int i = weights.Length - 1; i >= 0; i--)
        {
            suffix[i] = (double[])suffix[i + 1].Clone();
            AddWeight(suffix[i], weights[i]);
        }
        return suffix;
    }

    internal static PathPosition DotState(PathPosition[] path, int i, out int neighbors)
    {
        PathPosition end = path[i];
        double dx = 0, dy = 0;
        neighbors = 0;
        for (int j = 1; j < i; j++)
        {
            double x = end.X - path[j].X, y = end.Y - path[j].Y;
            if (x * x + y * y > 1 + 1e-10) continue;
            neighbors++;
            dx += path[j + 1].X - path[j].X;
            dy += path[j + 1].Y - path[j].Y;
        }
        if (neighbors == 0) return end;
        return new PathPosition {
            X = (10 * end.X * end.ReturnRate - dx) / (10 + neighbors),
            Y = (10 * end.Y * end.ReturnRate - dy) / (10 + neighbors),
            ReturnRate = 1
        };
    }

    public int[][] Tickets(bool pathMode, int first, int last, int count, Func<uint> next, bool spread = false, bool dots = false)
    {
        if (first < 1 || first > last || last > Draws.Length || count < 1 || count > 100 || (spread && count > 7))
            throw new ArgumentOutOfRangeException();
        var route = first == 1 ? Path : BuildPath(Draws.Skip(first - 1).Take(last - first + 1).Select(d => d.Main));
        int end = last - first + 1, nearby;
        var state = dots && pathMode ? DotState(route, end, out nearby) : route[end];
        double[] original = Weights(state), weights = original;
        int[] pool = Numbers;
        double[][] suffix = SuffixWeights(weights);
        var tickets = new List<int[]>();
        var seen = new HashSet<string>();
        while (tickets.Count < count)
        {
            int[] row = Recommend(pathMode, next, weights, suffix, pool);
            if (!seen.Add(string.Join(",", row))) continue;
            tickets.Add(row);
            if (spread && tickets.Count < count)
            {
                pool = pool.Where(v => !row.Contains(v)).ToArray();
                weights = pool.Select(v => original[v - 1]).ToArray();
                suffix = SuffixWeights(weights);
            }
        }
        return tickets.ToArray();
    }

    private static int[] Recommend(bool pathMode, Func<uint> next, double[] currentWeights, double[][] currentSuffix, int[] pool)
    {
        if (!pathMode) return SampleUniform(next, 6, pool).OrderBy(number => number).ToArray();

        var chosen = new List<int>(6);
        for (int i = 0; i < currentWeights.Length && chosen.Count < 6; i++)
        {
            int remaining = 6 - chosen.Count;
            double include = currentWeights[i] * currentSuffix[i + 1][remaining - 1] / currentSuffix[i][remaining];
            if (remaining == currentWeights.Length - i || next() / 4294967296.0 < include) chosen.Add(pool[i]);
        }
        return chosen.ToArray();
    }

    public static int[] SampleUniform(Func<uint> next, int count, int[] available = null)
    {
        int[] pool = (int[])(available ?? Numbers).Clone();
        for (int i = 0; i < count; i++)
        {
            uint size = (uint)(pool.Length - i);
            long limit = 4294967296L / size * size;
            uint word;
            do { word = next(); } while (word >= limit);
            int other = i + (int)(word % size);
            int temp = pool[i];
            pool[i] = pool[other];
            pool[other] = temp;
        }
        return pool.Take(count).ToArray();
    }

    public static Func<uint> Seeded(uint seed, int round, string purpose)
    {
        uint state = 2166136261;
        foreach (char character in seed + ":" + round + ":" + purpose)
            state = unchecked((state ^ character) * 16777619);
        return () =>
        {
            unchecked
            {
                state += 0x6D2B79F5;
                uint value = (state ^ (state >> 15)) * (state | 1);
                value ^= value + ((value ^ (value >> 7)) * (value | 61));
                return value ^ (value >> 14);
            }
        };
    }

    public double[] MatchDistribution(int index, bool dots = false)
    {
        int nearby;
        double[] weights = Weights(dots ? DotState(Path, index, out nearby) : Path[index]);
        double[] hits = EmptyMass(), misses = EmptyMass();
        var actual = new HashSet<int>(Draws[index].Main);
        for (int i = 0; i < weights.Length; i++) AddWeight(actual.Contains(i + 1) ? hits : misses, weights[i]);
        var mass = hits.Select((value, k) => value * misses[6 - k]).ToArray();
        double normalizer = mass.Sum();
        return mass.Select(value => value / normalizer).ToArray();
    }

    public double[] PathCheck(bool dots = false)
    {
        double prizes = 0, hits = 0;
        for (int i = 0; i < Draws.Length; i++)
        {
            double[] distribution = MatchDistribution(i, dots);
            prizes += distribution.Skip(3).Sum();
            hits += distribution.Select((probability, k) => probability * k).Sum();
        }
        return new[] { prizes / Draws.Length, hits / Draws.Length };
    }

    public static long Choose(int n, int k)
    {
        long combinations = 1;
        for (int i = 1; i <= k; i++) combinations = combinations * (n - i + 1) / i;
        return combinations;
    }

    public static double FairHits(int k)
    {
        return (double)(Choose(6, k) * Choose(39, 6 - k)) / Combinations;
    }
}
