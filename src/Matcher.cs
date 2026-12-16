using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace InputNew
{
    public sealed class Prediction
    {
        public Rule Rule;
        public int Score;
    }

    static class Matcher
    {
        const int N = 36;
        static readonly Dictionary<string, Vector[][]> templates =
            new Dictionary<string, Vector[][]>();

        public static bool Travelled(List<Point> trace, int min)
        {
            return trace.Count > 1 && trace.Any(p => (p - trace[0]).LengthSquared >= min * min);
        }

        public static List<Point> Path(string id, double first = 1)
        {
            if (id.StartsWith("~"))
                return Shape.Decode(id);
            var path = new List<Point> { new Point() };
            foreach (char code in id)
            {
                int k = Stroke.Directions.IndexOf(code);
                if (k < 0)
                    continue;
                double angle = k * Math.PI / 4;
                path.Add(
                    path.Last()
                        + new Vector(Math.Cos(angle), -Math.Sin(angle))
                            * (path.Count == 1 ? first : 1)
                            * 100
                );
            }
            return path;
        }

        // Smooth once at a fixed spatial resolution, independent of mouse polling rate.
        static Vector[] Profile(List<Point> raw)
        {
            var p = Shape.Sample(raw);
            if (p.Count < 2)
                return null;
            var smooth = new List<Point> { p[0] };
            for (int i = 1; i < p.Count - 1; i++)
                smooth.Add(p[i] + ((p[i - 1] - p[i]) + (p[i + 1] - p[i])) * .22);
            smooth.Add(p.Last());
            var lengths = new double[smooth.Count];
            for (int i = 1; i < smooth.Count; i++)
                lengths[i] = lengths[i - 1] + (smooth[i] - smooth[i - 1]).Length;
            var result = new Vector[N];
            int j = 1;
            Point last = smooth[0];
            for (int i = 1; i <= N; i++)
            {
                double target = lengths.Last() * i / N;
                while (j < smooth.Count - 1 && lengths[j] < target)
                    j++;
                double f = (target - lengths[j - 1]) / Math.Max(1e-9, lengths[j] - lengths[j - 1]);
                Point next = smooth[j - 1] + (smooth[j] - smooth[j - 1]) * f;
                Vector direction = next - last;
                if (direction.LengthSquared > .000001)
                    direction.Normalize();
                result[i - 1] = direction;
                last = next;
            }
            return result;
        }

        static double Similarity(Vector[] a, Vector[] b, int offset)
        {
            double diff = 0;
            for (int i = 0; i < N; i++)
            {
                Vector u = a[i],
                    v = b[(i + offset) % N];
                double dot = Math.Max(-1, Math.Min(1, u * v));
                double radians = Math.Acos(dot);
                // At the default threshold, a missing diagonal must not fire an adjacent axis.
                diff += radians + .08 * Math.Sin(2 * radians);
            }
            return 100 * (1 - diff / (Math.PI * N));
        }

        // The magnitude of the mean unit direction is close to one on a straight stroke.
        // With only app-specific candidates, an absent straight binding must not turn into an elbow.
        static double Straightness(Vector[] profile)
        {
            var sum = new Vector();
            foreach (var direction in profile)
                sum += direction;
            return sum.Length / profile.Length;
        }

        static double CompareOne(Vector[] trace, double straightness, string id)
        {
            Vector[][] refs;
            if (!templates.TryGetValue(id, out refs))
            {
                // Short and long arms of two-leg gestures are both common.
                var ratios = id.Length == 2 ? new[] { 1.0, .56, 1.8 } : new[] { 1.0 };
                refs = ratios.Select(n => Profile(Path(id, n))).Where(p => p != null).ToArray();
                if (templates.Count >= 2048)
                    templates.Clear();
                templates[id] = refs;
            }
            double best = 0;
            foreach (var r in refs)
            {
                double reference = Straightness(r);
                // A brief tail can shorten net travel even for a mostly straight input.
                // Reject missing turns; score a slightly bent input against a straight template normally.
                if (straightness > .94 && reference < .82)
                    continue;
                best = Math.Max(best, Similarity(trace, r, 0));
                if (id == square)
                    for (int k = 9; k < N; k += 9)
                        best = Math.Max(best, Similarity(trace, r, k));
            }
            return best;
        }

        static readonly string square = Shape.Square();

        static int Score(Vector[] trace, double straightness, Rule rule)
        {
            double score = CompareOne(trace, straightness, rule.Trigger);
            foreach (string e in rule.Examples)
                score = Math.Max(score, CompareOne(trace, straightness, e));
            return (int)Math.Round(score);
        }

        // Live hints and release only need one result. Keep stable order and
        // the same application-specific tie break as the training view.
        internal static Rule Best(List<Point> raw, IEnumerable<Rule> rules, int threshold)
        {
            var trace = Profile(raw);
            if (trace == null)
                return null;
            var straightness = Straightness(trace);
            Rule best = null;
            int top = threshold - 1;
            foreach (var rule in rules)
            {
                int score = Score(trace, straightness, rule);
                if (
                    score > top
                    || (
                        score == top
                        && best != null
                        && best.Apps.Trim() == ""
                        && rule.Apps.Trim() != ""
                    )
                )
                {
                    best = rule;
                    top = score;
                    if (top == 100 && best.Apps.Trim() != "")
                        break;
                }
            }
            return best;
        }

        public static List<Prediction> Compare(List<Point> raw, IEnumerable<Rule> rules)
        {
            var trace = Profile(raw);
            var hits = new List<Prediction>();
            if (trace == null)
                return hits;
            double straightness = Straightness(trace);
            foreach (var rule in rules)
            {
                hits.Add(new Prediction { Rule = rule, Score = Score(trace, straightness, rule) });
            }
            return hits.OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Rule.Apps.Trim() != "")
                .ToList();
        }
    }
}
