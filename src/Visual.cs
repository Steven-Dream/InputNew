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
            Polyline line = null;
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
                    new Polyline
                    {
                        Stroke = Color(Blue),
                        StrokeThickness = 4,
                        StrokeLineJoin = PenLineJoin.Round,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                    }
                );
                line.Points.Add(pt);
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
                if (canvas.IsMouseCaptured && points.Count < 4096)
                {
                    var p = e.GetPosition(canvas);
                    if ((p - points.Last()).Length > 2)
                    {
                        line.Points.Add(p);
                        points.Add(p);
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
                    line.Points.Add(points.Last());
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

    class Trail : Visuals
    {
        Window w;
        Canvas canvas;
        Polyline line;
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
                if (w != null)
                    w.Hide();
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
                line = Put(
                    canvas,
                    new Polyline
                    {
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round,
                    }
                );
                label = Text("", 15, White, true);
                badge = Put(canvas, Box(label, Ink, 10, 0));
                badge.BorderThickness = new Thickness(0);
            }
            if (!w.IsVisible)
            {
                w.Left = SystemParameters.VirtualScreenLeft;
                w.Top = SystemParameters.VirtualScreenTop;
                w.Width = SystemParameters.VirtualScreenWidth;
                w.Height = SystemParameters.VirtualScreenHeight;
                line.Stroke = Color(s.Color);
                line.StrokeThickness = s.Width;
                w.Show();
                scale = PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice.M11;
            }
            line.Visibility = s.Trail ? Visibility.Visible : Visibility.Hidden;
            if (s.Trail)
                line.Points = new PointCollection(
                    pts.Select(p => new Point(p.X * scale - w.Left, p.Y * scale - w.Top))
                );
            badge.Visibility = s.Hint && hint.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            label.Text = hint;
            Point last = pts.Last();
            badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(
                badge,
                Math.Min(w.Width - badge.DesiredSize.Width, last.X * scale - w.Left + 22)
            );
            Canvas.SetTop(badge, Math.Max(0, last.Y * scale - w.Top - 58));
        }
    }
}
