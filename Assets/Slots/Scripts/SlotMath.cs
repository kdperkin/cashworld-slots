using System;
using System.Collections.Generic;
using System.Linq;

namespace CashWorld.Slots
{
    // ------------------------------------------------------------------ results (same shape as the server's /api/slots/spin answer)

    [Serializable]
    public class SpinLine
    {
        public int line;            // payline index 0..9
        public string symbol;       // symbol id
        public int count;           // 3, 4 or 5 in a row from the left
        public int multiplier;      // wild multipliers on this line, multiplied together
        public double win;            // points, already times the bet and any free-spin multiplier
    }

    [Serializable]
    public class SpinView
    {
        public string[] cells;      // cells[reel * 3 + row] = symbol id
        public int[] wildMults;     // same layout; 1 unless the cell is a wild
        public SpinLine[] lines;
        public int crabs;           // bonus scatters showing
        public double scatterWin;     // points
        public int freeSpinsAwarded;
        public int addedSpins;      // free spins added by crabs during free spins
        public int multiplier;      // free-spin multiplier for this spin (1 on the paid spin)
        public double win;            // points this spin paid
    }

    [Serializable]
    public class SpinResult
    {
        public string spinId;
        public double bet;
        public double win;            // points credited for the spin and its whole bonus
        public double fullWin;        // before a daily cap or max-win clamp
        public bool limitClamped;
        public double balance;        // wallet after the spin
        public int totalMultiple;
        public SpinView @base;
        public SpinView[] free;
        public bool duplicate;
        public string error;        // set by the client when the spin failed
        public bool demo;
    }

    /// <summary>
    /// Galaxy Fortune maths for DEMO play only (signed out). Signed-in spins are always decided by the server
    /// (cashworld-backend/src/slots); this is a straight port of that engine so demo play feels the same.
    /// Keep the tables here in step with src/slots/paytable.js.
    /// </summary>
    public static class SlotMath
    {
        public const string Wild = "Wild", Bonus = "Bonus";
        /// <summary>Bets in dollars, the same list the server accepts (galaxy BET_LADDER).</summary>
        public static readonly double[] BetLadder = { 0.25, 0.5, 1, 2, 3, 5, 10, 15, 20, 30, 50, 100 };

        public static readonly Dictionary<string, int[]> Pays = new Dictionary<string, int[]>
        {
            { "PurpleStarfish", new[] { 1, 2, 5 } },
            { "MoonPuffer", new[] { 1, 2, 5 } },
            { "StarJelly", new[] { 1, 3, 6 } },
            { "RegalTideOtter", new[] { 1, 3, 8 } },
            { "CyberSharkFrenzy", new[] { 2, 5, 12 } },
            { "NeonTreasureMermaid", new[] { 2, 6, 15 } },
            { "CelestialMedusa", new[] { 3, 10, 30 } },
            { "NeonAbyssDragon", new[] { 5, 20, 75 } },
            { Wild, new[] { 10, 50, 250 } },
        };

        public static readonly int[][] Lines =
        {
            new[] { 1, 1, 1, 1, 1 }, new[] { 0, 0, 0, 0, 0 }, new[] { 2, 2, 2, 2, 2 },
            new[] { 0, 1, 2, 1, 0 }, new[] { 2, 1, 0, 1, 2 }, new[] { 0, 0, 1, 2, 2 },
            new[] { 2, 2, 1, 0, 0 }, new[] { 1, 0, 0, 0, 1 }, new[] { 1, 2, 2, 2, 1 }, new[] { 0, 1, 1, 1, 0 },
        };

        static readonly Dictionary<int, int> ScatterPay = new Dictionary<int, int> { { 3, 1 }, { 4, 5 }, { 5, 25 } };
        static readonly Dictionary<int, int> ScatterSpins = new Dictionary<int, int> { { 3, 10 }, { 4, 12 }, { 5, 20 } };
        const int RetriggerSpins = 5, MaxFreeSpins = 50, LineMultCap = 25;
        public static readonly int[] FreeLadder = { 1, 2, 3, 5, 8, 10 };
        static readonly int[][] WildMults = { new[] { 1, 55 }, new[] { 2, 28 }, new[] { 3, 12 }, new[] { 5, 5 } };

        static readonly string[] Order =
            { "PurpleStarfish", "MoonPuffer", "StarJelly", "RegalTideOtter", "CyberSharkFrenzy", "NeonTreasureMermaid", "CelestialMedusa", "NeonAbyssDragon", Wild, Bonus };
        static readonly int[] BaseCounts = { 6, 6, 6, 5, 4, 4, 3, 2 };
        static readonly int[] WildPerReel = { 0, 1, 2, 1, 0 };
        static readonly int[] BonusPerReel = { 2, 1, 2, 1, 2 };

        static List<string>[] _strips;
        public static List<string>[] Strips => _strips ?? (_strips = BuildStrips());

        static List<string>[] BuildStrips()
        {
            var strips = new List<string>[5];
            for (int r = 0; r < 5; r++)
            {
                var counts = new List<(string id, int n)>();
                for (int i = 0; i < BaseCounts.Length; i++) counts.Add((Order[i], BaseCounts[i]));
                counts.Add((Wild, WildPerReel[r]));
                counts.Add((Bonus, BonusPerReel[r]));
                strips[r] = BuildStrip(counts);
            }
            return strips;
        }

        /// <summary>Spread each symbol evenly along the strip; never two crabs within 3 cells (same as the server).</summary>
        static List<string> BuildStrip(List<(string id, int n)> counts)
        {
            var slots = new List<(string id, double key)>();
            foreach (var c in counts.Where(c => c.n > 0))
                for (int i = 0; i < c.n; i++) slots.Add((c.id, (i + 0.5) / c.n + c.id.Length * 1e-4));
            var strip = slots.OrderBy(s => s.key).Select(s => s.id).ToList();   // OrderBy is stable, like JS sort
            int total = strip.Count;
            for (int i = 0; i < strip.Count; i++)
                if (strip[i] == Bonus)
                    for (int k = 1; k <= 2; k++)
                    {
                        int j = (i + k) % strip.Count;
                        if (strip[j] == Bonus) { int m = (j + 3) % total; var tmp = strip[j]; strip[j] = strip[m]; strip[m] = tmp; }
                    }
            return strip;
        }

        static int PickWildMult(Func<double> rng)
        {
            int total = WildMults.Sum(w => w[1]);
            double r = rng() * total;
            foreach (var w in WildMults) { r -= w[1]; if (r < 0) return w[0]; }
            return WildMults[WildMults.Length - 1][0];
        }

        static SpinView Grid(Func<double> rng)
        {
            var v = new SpinView { cells = new string[15], wildMults = new int[15] };
            for (int r = 0; r < 5; r++)
            {
                var s = Strips[r];
                int stop = (int)Math.Floor(rng() * s.Count);
                for (int k = 0; k < 3; k++)
                {
                    string id = s[(stop + k) % s.Count];
                    v.cells[r * 3 + k] = id;
                    v.wildMults[r * 3 + k] = id == Wild ? PickWildMult(rng) : 1;
                }
            }
            return v;
        }

        /// <summary>Fills lines, crabs, scatter and free spins awarded. Wins are multiples of the total bet.</summary>
        static long Evaluate(SpinView v, out int freeSpins)
        {
            var lines = new List<SpinLine>();
            long total = 0;
            for (int li = 0; li < Lines.Length; li++)
            {
                var syms = new string[5];
                for (int r = 0; r < 5; r++) syms[r] = v.cells[r * 3 + Lines[li][r]];
                string baseSym = null;
                foreach (var s in syms) { if (s == Bonus) break; if (s != Wild) { baseSym = s; break; } }
                string bestSym = null; int bestCount = 0, bestPay = 0;
                if (baseSym != null)
                {
                    int n = 0; while (n < 5 && (syms[n] == baseSym || syms[n] == Wild)) n++;
                    if (n >= 3) { bestSym = baseSym; bestCount = n; bestPay = Pays[baseSym][n - 3]; }
                }
                int w = 0; while (w < 5 && syms[w] == Wild) w++;
                if (w >= 3 && (bestSym == null || Pays[Wild][w - 3] > bestPay)) { bestSym = Wild; bestCount = w; bestPay = Pays[Wild][w - 3]; }
                if (bestSym == null) continue;
                int mult = 1;
                for (int r = 0; r < bestCount; r++) if (syms[r] == Wild) mult *= v.wildMults[r * 3 + Lines[li][r]];
                mult = Math.Min(mult, LineMultCap);
                long win = (long)bestPay * mult;
                total += win;
                lines.Add(new SpinLine { line = li, symbol = bestSym, count = bestCount, multiplier = mult, win = win });
            }
            int crabs = v.cells.Count(c => c == Bonus);
            int cn = Math.Min(crabs, 5);
            long scatter = cn >= 3 ? ScatterPay[cn] : 0;
            freeSpins = cn >= 3 ? ScatterSpins[cn] : 0;
            v.lines = lines.ToArray();
            v.crabs = crabs;
            v.scatterWin = scatter;
            return total + scatter;
        }

        /// <summary>One demo spin with its whole free-spin bonus, priced in points for this bet.</summary>
        public static SpinResult Play(double bet, double balanceBefore, Func<double> rng = null)
        {
            rng = rng ?? (() => UnityEngine.Random.value * 0.9999999);
            var b = Grid(rng);
            long baseMult = Evaluate(b, out int fs);
            b.freeSpinsAwarded = fs; b.multiplier = 1;
            ScaleView(b, bet, 1, baseMult);
            long totalMult = baseMult;
            var free = new List<SpinView>();
            int left = fs, awarded = fs, step = 0;
            while (left > 0)
            {
                left--;
                var f = Grid(rng);
                long m = Evaluate(f, out _);
                int ladder = FreeLadder[step];
                int added = 0;
                if (f.crabs >= 3 && awarded < MaxFreeSpins) { added = Math.Min(RetriggerSpins, MaxFreeSpins - awarded); left += added; awarded += added; }
                f.addedSpins = added; f.multiplier = ladder;
                ScaleView(f, bet, ladder, m);
                free.Add(f);
                totalMult += m * ladder;
                if (m > 0 && step < FreeLadder.Length - 1) step++;
            }
            double win = totalMult * bet;
            return new SpinResult
            {
                spinId = Guid.NewGuid().ToString("N"), bet = bet, win = win, fullWin = win, balance = balanceBefore - bet + win,
                totalMultiple = (int)totalMult, @base = b, free = free.ToArray(), demo = true,
            };
        }

        static void ScaleView(SpinView v, double bet, int freeMult, long multiple)
        {
            foreach (var l in v.lines) l.win *= bet * freeMult;
            v.scatterWin *= bet * freeMult;
            v.win = multiple * freeMult * bet;
        }
    }
}
