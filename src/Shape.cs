using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace InputNew
{
    static class Shape
    {
        const int N = 32;

        [ThreadStatic]
        static double[] scratch;

        public static List<Point> Sample(List<Point> input)
        {
            var points = new List<Point>();
            if (input == null || input.Count < 2)
                return points;
            // The buffer never escapes this call. Limit retained memory for unusually large imports.
            if (input.Count <= 8192 && (scratch == null || scratch.Length < input.Count))
                scratch = new double[Math.Min(8192, Math.Max(input.Count, 256) * 2)];
            var lengths = input.Count <= 8192 ? scratch : new double[input.Count];
            for (int i = 1; i < input.Count; i++)
                lengths[i] = lengths[i - 1] + (input[i] - input[i - 1]).Length;
            if (lengths[input.Count - 1] < 3)
                return points;
            int k = 1;
            for (int i = 0; i < N; i++)
            {
                double t = lengths[input.Count - 1] * i / (N - 1);
                while (k < input.Count - 1 && lengths[k] < t)
                    k++;
                double f = (t - lengths[k - 1]) / Math.Max(1e-9, lengths[k] - lengths[k - 1]);
                points.Add(input[k - 1] + (input[k] - input[k - 1]) * f);
            }
            double minX = points.Min(p => p.X),
                minY = points.Min(p => p.Y);
            double dx = points.Max(p => p.X) - minX,
                dy = points.Max(p => p.Y) - minY;
            double size = Math.Max(dx, dy);
            if (size < 1)
                return new List<Point>();
            return points
                .Select(p => new Point(
                    255 * ((p.X - minX - dx / 2) / size + .5),
                    255 * ((p.Y - minY - dy / 2) / size + .5)
                ))
                .ToList();
        }

        public static string Encode(List<Point> raw)
        {
            var pts = Sample(raw);
            return pts.Count != N
                ? ""
                : "~"
                    + String.Concat(
                        pts.Select(p =>
                            ((int)Math.Round(p.X)).ToString("X2")
                            + ((int)Math.Round(p.Y)).ToString("X2")
                        )
                    );
        }

        public static List<Point> Decode(string id)
        {
            var result = new List<Point>();
            for (int i = 1; i + 3 < id.Length; i += 4)
                result.Add(
                    new Point(
                        Convert.ToInt32(id.Substring(i, 2), 16),
                        Convert.ToInt32(id.Substring(i + 2, 2), 16)
                    )
                );
            return result;
        }

        public static string Square()
        {
            return Encode(
                new List<Point>
                {
                    new Point(0, 0),
                    new Point(100, 0),
                    new Point(100, 100),
                    new Point(0, 100),
                    new Point(0, 0),
                }
            );
        }

        public static string LetterC()
        {
            return Encode(
                Enumerable
                    .Range(0, 61)
                    .Select(i =>
                    {
                        double a = (i * 4 + 60) * Math.PI / 180;
                        return new Point(Math.Cos(a) * 100, -Math.Sin(a) * 100);
                    })
                    .ToList()
            );
        }

        public static Canvas Draw(string id, double size)
        {
            var canvas = new Canvas
            {
                Width = size,
                Height = size,
                IsHitTestVisible = false,
            };
            var pts = Sample(Matcher.Path(id))
                .Select(p => new Point(5 + p.X * (size - 10) / 255, 5 + p.Y * (size - 10) / 255))
                .ToList();
            if (pts.Count < 2)
                return canvas;
            Visuals.Put(
                canvas,
                new Polyline
                {
                    Points = new PointCollection(pts),
                    Stroke = Visuals.Color("#6355DC"),
                    StrokeThickness = size > 45 ? 3 : 2.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                }
            );
            var end = Visuals.Put(
                canvas,
                new Ellipse
                {
                    Fill = Visuals.Color("#F06458"),
                    Stroke = Brushes.White,
                    StrokeThickness = 1,
                    Width = 7,
                    Height = 7,
                }
            );
            Canvas.SetLeft(end, pts.Last().X - 3.5);
            Canvas.SetTop(end, pts.Last().Y - 3.5);
            return canvas;
        }
    }
}
