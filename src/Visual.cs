using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace InputNew
{
    class Visuals
    {
        protected const string Ink = "#26263B",
            Muted = "#73748B",
            Blue = "#6050D6",
            Line = "#E6E6F0",
            White = "#FFFFFF",
            Green = "#008160",
            Red = "#C73742";

        public static Brush Color(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
            b.Freeze();
            return b;
        }

        public static T Put<T>(Panel host, T control)
            where T : UIElement
        {
            host.Children.Add(control);
            return control;
        }

        public static TextBlock Text(
            string s,
            double size = 14,
            string color = Ink,
            bool bold = false
        )
        {
            return new TextBlock
            {
                Text = s,
                FontSize = size,
                Foreground = Color(color),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
        }

        public static TextBlock Label(Panel p, string s)
        {
            var t = Put(p, Text(s, 13, Muted, true));
            t.Margin = new Thickness(0, 14, 0, 7);
            return t;
        }

        public static Button Btn(string name, Action action, bool primary = false)
        {
            var b = new Button { Content = name };
            if (primary)
            {
                b.Background = Color(Blue);
                b.Foreground = Color(White);
                b.BorderBrush = b.Background;
            }
            b.Click += (o, e) =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        ex.GetBaseException().Message,
                        "InputNew",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                }
            };
            return b;
        }

        public static StackPanel Row()
        {
            return new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static Button AddBtn(Panel panel, string name, Action action, bool primary = false)
        {
            var b = Put(panel, Btn(name, action, primary));
            if (panel.Children.Count > 1)
                b.Margin = new Thickness(8, 0, 0, 0);
            return b;
        }

        public static Border Box(
            UIElement content,
            string bg = White,
            int pad = 16,
            int bottom = 10
        )
        {
            return new Border
            {
                Child = content,
                Background = Color(bg),
                BorderBrush = Color(Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(pad),
                Margin = new Thickness(0, 0, 0, bottom),
            };
        }

        public static StackPanel Section(Panel p, string name, string info)
        {
            var c = new StackPanel();
            Put(p, Box(c, White, 20, 14));
            Put(c, Text(name, 16, Ink, true));
            if (info != "")
                Put(c, Text(info, 13, Muted)).Margin = new Thickness(0, 7, 0, 7);
            return c;
        }

        public static ComboBox Select(IEnumerable<string> items, string selected, int width = 0)
        {
            var c = new ComboBox { ItemsSource = items.ToList(), SelectedItem = selected };
            if (width > 0)
                c.Width = width;
            return c;
        }

        public static TextBox Field(string s, int width = 0)
        {
            var t = new TextBox { Text = s };
            if (width > 0)
                t.Width = width;
            return t;
        }

        public static CheckBox Check(Panel p, string name, bool val)
        {
            return Put(
                p,
                new CheckBox
                {
                    Content = name,
                    IsChecked = val,
                    Margin = new Thickness(0, 12, 0, 4),
                }
            );
        }

        public static Grid Cols(params double[] widths)
        {
            var g = new Grid();
            foreach (double w in widths)
                g.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width = w < 0 ? new GridLength(-w, GridUnitType.Star) : new GridLength(w),
                    }
                );
            return g;
        }

        public static T Cell<T>(Grid grid, int col, T content)
            where T : UIElement
        {
            Grid.SetColumn(content, col);
            return Put(grid, content);
        }

        protected static Brush DotGrid()
        {
            var dots = new GeometryDrawing(
                Color("#DCD9EF"),
                null,
                new EllipseGeometry(new Point(8, 8), 1, 1)
            );
            var bg = new DrawingGroup();
            bg.Children.Add(
                new GeometryDrawing(
                    Color("#F8F8FE"),
                    null,
                    new RectangleGeometry(new Rect(0, 0, 18, 18))
                )
            );
            bg.Children.Add(dots);
            var brush = new DrawingBrush(bg)
            {
                Viewport = new Rect(0, 0, 18, 18),
                ViewportUnits = BrushMappingMode.Absolute,
                TileMode = TileMode.Tile,
            };
            brush.Freeze();
            return brush;
        }

        public static Canvas Pad(
            Panel host,
            Action<string> update,
            int height,
            Action<List<Point>> capture = null
        )
        {
            var canvas = new Canvas
            {
                Height = height,
                Background = Color("#F7F6FD"),
                ClipToBounds = true,
                Cursor = System.Windows.Input.Cursors.Cross,
            };
            Put(host, Box(canvas, "#F7F6FD", 3, 0));
            var points = new List<Point>();
            TrailLayer line = null;
            canvas.Background = DotGrid();

            canvas.MouseDown += (o, e) =>
            {
                if (e.ChangedButton == System.Windows.Input.MouseButton.Middle)
                    return;
                e.Handled = true;
                canvas.Children.Clear();
                points.Clear();
                canvas.CaptureMouse();
                var pt = e.GetPosition(canvas);
                points.Add(pt);
                line = Put(
                    canvas,
                    new TrailLayer { Width = canvas.ActualWidth, Height = canvas.ActualHeight }
                );
                line.Begin(Color(Blue), 4);
                var dot = Put(
                    canvas,
                    new Ellipse
                    {
                        Width = 10,
                        Height = 10,
                        Fill = Color("#6554D9"),
                    }
                );
                Canvas.SetTop(dot, pt.Y - 5);
                Canvas.SetLeft(dot, pt.X - 5);
            };
            canvas.MouseMove += (o, e) =>
            {
                if (canvas.IsMouseCaptured)
                {
                    var p = e.GetPosition(canvas);
                    if ((p - points.Last()).Length > 2)
                    {
                        Engine.AppendPoint(ref points, p);
                        line.Append(points, 1, 0, 0);
                    }
                }
            };
            canvas.MouseUp += (o, e) =>
            {
                if (canvas.IsMouseCaptured)
                {
                    e.Handled = true;
                    canvas.ReleaseMouseCapture();
                    points.Add(e.GetPosition(canvas));
                    line.Append(points, 1, 0, 0);
                    var end = Put(
                        canvas,
                        new Ellipse
                        {
                            Fill = Color("#F06458"),
                            Stroke = Brushes.White,
                            StrokeThickness = 1.5,
                            Width = 10,
                            Height = 10,
                        }
                    );
                    Canvas.SetLeft(end, points.Last().X - 5);
                    Canvas.SetTop(end, points.Last().Y - 5);
                    if (capture != null)
                        capture(new List<Point>(points));
                    update(Stroke.Recognize(points, 5));
                }
            };
            return canvas;
        }
    }

    // Keep finished chunks in the visual tree. Only the last partial chunk
    // needs rebuilding as more samples arrive.
    sealed class TrailLayer : FrameworkElement
    {
        const int Segments = 48;
        readonly VisualCollection chunks;
        Pen pen;
        List<Point> source;
        int consumed;

        public TrailLayer()
        {
            chunks = new VisualCollection(this);
            IsHitTestVisible = false;
        }

        protected override int VisualChildrenCount
        {
            get { return chunks.Count; }
        }

        protected override Visual GetVisualChild(int index)
        {
            return chunks[index];
        }

        internal void Reset()
        {
            chunks.Clear();
            consumed = 0;
            source = null;
        }

        internal void Begin(Brush brush, double width)
        {
            Reset();
            pen = new Pen(brush, width)
            {
                LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
            };
            pen.Freeze();
        }

        internal void Append(List<Point> pts, double scale, double left, double top)
        {
            if (source != pts || consumed > pts.Count)
            {
                Reset();
                source = pts;
            }
            if (pts.Count < 2 || consumed == pts.Count)
                return;
            int block = Math.Max(0, consumed - 1) / Segments;
            for (int start = block * Segments; start < pts.Count - 1; start += Segments, block++)
            {
                var visual =
                    block < chunks.Count ? (DrawingVisual)chunks[block] : new DrawingVisual();
                if (block == chunks.Count)
                    chunks.Add(visual);
                var geometry = new StreamGeometry();
                using (var ctx = geometry.Open())
                {
                    var p = pts[start];
                    ctx.BeginFigure(new Point(p.X * scale - left, p.Y * scale - top), false, false);
                    int end = Math.Min(start + Segments, pts.Count - 1);
                    for (int i = start + 1; i <= end; i++)
                    {
                        p = pts[i];
                        ctx.LineTo(new Point(p.X * scale - left, p.Y * scale - top), true, true);
                    }
                }
                geometry.Freeze();
                using (var dc = visual.RenderOpen())
                    dc.DrawGeometry(null, pen, geometry);
            }
            consumed = pts.Count;
        }
    }

    class Trail : Visuals
    {
        Window w;
        Canvas canvas;
        TrailLayer line;
        readonly TranslateTransform offset = new TranslateTransform();
        Border badge;
        TextBlock label;
        double scale;

        public void Close()
        {
            if (w != null)
                w.Close();
        }

        public void Render(Settings s, List<Point> pts, string hint, bool hide)
        {
            if (hide || (!s.Trail && !s.Hint))
            {
                if (w != null && w.IsVisible)
                {
                    w.Hide();
                    line.Reset();
                }
                return;
            }
            if (w == null)
            {
                canvas = new Canvas { IsHitTestVisible = false };
                w = new Window
                {
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    IsHitTestVisible = false,
                    ShowActivated = false,
                    ShowInTaskbar = false,
                    Topmost = true,
                    ResizeMode = ResizeMode.NoResize,
                    Content = canvas,
                    Focusable = false,
                };
                w.SourceInitialized += (a, b) =>
                {
                    IntPtr h = new WindowInteropHelper(w).Handle;
                    Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x080000a0);
                };
                line = Put(canvas, new TrailLayer());
                label = Text("", 15, White, true);
                badge = Put(canvas, Box(label, Ink, 10, 0));
                badge.BorderThickness = new Thickness(0);
                badge.RenderTransform = offset;
            }
            if (!w.IsVisible)
            {
                w.Left = SystemParameters.VirtualScreenLeft;
                w.Top = SystemParameters.VirtualScreenTop;
                w.Width = SystemParameters.VirtualScreenWidth;
                w.Height = SystemParameters.VirtualScreenHeight;
                line.Width = w.Width;
                line.Height = w.Height;
                line.Begin(Color(s.Color), s.Width);
                w.Show();
                scale = PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice.M11;
            }
            if (s.Trail)
                line.Append(pts, scale, w.Left, w.Top);
            if (!s.Hint || string.IsNullOrEmpty(hint))
            {
                badge.Visibility = Visibility.Hidden;
                return;
            }
            if (label.Text != hint || badge.Visibility != Visibility.Visible)
            {
                label.Text = hint;
                badge.Visibility = Visibility.Visible;
                badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }
            Point last = pts[pts.Count - 1];
            offset.X = Math.Max(
                0,
                Math.Min(w.Width - badge.DesiredSize.Width, last.X * scale - w.Left + 22)
            );
            offset.Y = Math.Max(0, last.Y * scale - w.Top - 58);
        }
    }
}
