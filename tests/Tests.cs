using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InputNew
{
    partial class Desktop
    {
        public void Probe()
        {
            engine.ProbeOnly = true;
            try
            {
                Start();
            }
            finally
            {
                Cleanup();
                win.Close();
            }
        }

        public void Inspect()
        {
            win.Show();
            win.UpdateLayout();
            QuickCreate();
            if (engine.Editing)
                throw new Exception("quick create did not release editing guard");
            foreach (
                var template in new[]
                {
                    "新建标签页",
                    "恢复标签页",
                    "截图",
                    "窗口置顶",
                    "左半屏",
                    "右半屏",
                }
            )
            {
                var preset = QuickRule(template, "测试");
                preset.Trigger = "Q";
                Settings.Validate(preset);
                if (preset.Profile != "测试" || preset.Name != template)
                    throw new Exception("template fields");
            }
            using (var trayProfiles = new System.Windows.Forms.ToolStripMenuItem())
            {
                var clone = cfg.Rules[0].Clone();
                clone.Profile = "工作";
                cfg.Rules.Add(clone);
                FillProfiles(trayProfiles);
                if (trayProfiles.DropDownItems.Count != 2)
                    throw new Exception("profile deduplication");
                trayProfiles.DropDownItems[1].PerformClick();
                if (cfg.Profile != "工作" || (string)profile.SelectedItem != "工作")
                    throw new Exception("tray switch");
                engine.Editing = true;
                ChangeProfile("默认");
                engine.Editing = false;
                if (cfg.Profile != "工作")
                    throw new Exception("busy profile switch");
                FillProfiles(trayProfiles);
                if (
                    !((System.Windows.Forms.ToolStripMenuItem)trayProfiles.DropDownItems[1]).Checked
                )
                    throw new Exception("tray state");
                ChangeProfile("默认");
                cfg.Rules.Remove(clone);
                RefreshProfiles();
            }
            Go("常规设置");
            win.UpdateLayout();
            var panel = body.Children[0] as System.Windows.Controls.Border;
            var card = panel == null ? null : panel.Child as System.Windows.Controls.StackPanel;
            if (card == null || !card.Children.OfType<System.Windows.Controls.TextBlock>()
                .Any(x => x.Name == "StartupState" && x.Text == "未注册"))
                throw new Exception("Startup entry is missing from the first settings panel");
            Capture("options");
            Go("应用范围");
            win.UpdateLayout();
            Capture("scope");
            foreach (string n in pages)
            {
                Go(n);
                win.UpdateLayout();
                if (body.Children.Count == 0)
                    throw new Exception(n + " empty");
            }
            foreach (var x in cfg.Rules)
                Edit(x, x.Clone());
            Edit(
                null,
                new Rule
                {
                    Action = "步骤",
                    Kind = "片段",
                    Value = "key Ctrl+A",
                }
            );
            Go("鼠标手势");
            win.UpdateLayout();
            Capture("gallery");
            searchBox.Text = "复制";
            win.UpdateLayout();
            if (body.Children.Count == 0)
                throw new Exception("gallery search");
            searchBox.Clear();
            gallery = false;
            Go("鼠标手势");
            win.UpdateLayout();
            gallery = true;
            Go("手势训练");
            win.UpdateLayout();
            Capture("practice");
            Go("全部操作");
            win.UpdateLayout();
            Capture("preview");
            win.Close();
        }

        void Capture(string file)
        {
            CaptureWindow(win, file);
        }

        static void CaptureWindow(Window win, string file)
        {
            var img = new RenderTargetBitmap(
                (int)win.ActualWidth,
                (int)win.ActualHeight,
                96,
                96,
                PixelFormats.Pbgra32
            );
            img.Render(win);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(img));
            using (var f = File.Create(Path.Combine(Settings.Root, @"tests\" + file + ".png")))
                encoder.Save(f);
        }
    }

    class Tests
    {
        static StringBuilder log = new StringBuilder();

        static void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception(label);
            log.AppendLine("PASS  " + label);
        }

        static string StrokeOf(params int[] p)
        {
            var v = new List<Point>();
            for (int i = 0; i < p.Length; i += 2)
                v.Add(new Point(p[i], p[i + 1]));
            return Stroke.Recognize(v, 5);
        }

        static void CheckTrail()
        {
            var layer = new TrailLayer { Width = 128, Height = 32 };
            layer.Begin(Brushes.Blue, 4);
            var samples = new List<Point>();
            for (int i = 0; i <= 48; i++)
                samples.Add(new Point(i * 2 - 32, 32));
            layer.Append(samples, .5, -20, 0);
            var first = VisualTreeHelper.GetChild(layer, 0);
            for (int i = 49; i <= 110; i++)
            {
                samples.Add(new Point(i * 2 - 32, 32));
                layer.Append(samples, .5, -20, 0);
            }
            Check(
                VisualTreeHelper.GetChildrenCount(layer) == 3
                    && VisualTreeHelper.GetChild(layer, 0) == first,
                "completed trail chunks retained"
            );
            layer.Measure(new Size(128, 32));
            layer.Arrange(new Rect(0, 0, 128, 32));
            var image = new RenderTargetBitmap(128, 32, 96, 96, PixelFormats.Pbgra32);
            image.Render(layer);
            var pixels = new byte[128 * 4];
            image.CopyPixels(new Int32Rect(0, 16, 128, 1), pixels, pixels.Length, 0);
            Check(
                Enumerable.Range(4, 111).All(i => pixels[i * 4 + 3] > 240),
                "no gaps across scaled trail seams"
            );
            var longer = new List<Point>();
            for (int i = 0; i < 12000; i++)
                Engine.AppendPoint(ref longer, new Point(i, 16));
            Check(
                longer.Count <= 4096
                    && longer[0].X == 0
                    && longer[longer.Count - 1024].X == 10976
                    && longer.Last().X == 11999,
                "continuous tail after multiple sample limits"
            );
            layer.Append(longer, 1, 0, 0);
            Check(
                VisualTreeHelper.GetDescendantBounds(layer).Right >= 11999,
                "redraw after resampling"
            );
            layer.Reset();
            Check(VisualTreeHelper.GetChildrenCount(layer) == 0, "trail cleanup");
        }

        public static void Run()
        {
            CheckTrail();
            Check(StrokeOf(1, 1, 2, 3) == "", "click threshold");
            Check(StrokeOf(0, 0, 50, -49) == "E", "diagonal");
            Check(StrokeOf(0, 0, 1, -12, 0, -82, 51, -80) == "UR", "corner");
            Check(StrokeOf(0, 0, 0, 99, 0, 0) == "DU", "return stroke");
            Check(StrokeOf(0, 0, 2, 35, -2, 44, 2, 86) == "D", "jitter");
            var c = Settings.Defaults();
            c.Check();
            Check(c.Match("手势", "U", "explorer.exe").Value == "Alt+Up", "app precedence");
            Check(c.Match("手势", "U", "notepad").Value == "Ctrl+C", "global fallback");
            Check(c.Match("手势", "U", "MSTSC") == null, "ignore");
            Check(c.Match("快捷键", "Ctrl+Alt+N", "notepad") == null, "disabled");
            Check(c.Match("文本扩展", ";date", "notepad").Value == "{date}", "expansion");
            Check(Chord.Parse("Shift+Ctrl+S", true).Text == "Ctrl+Shift+S", "key normalization");
            Check(
                Steps
                    .Parse("key Ctrl+S\nwait 22\nleft -10 10\nwheel -1\ntext abc\nwindow 居中")
                    .Count == 6,
                "macro parser"
            );
            bool rejected = false;
            try
            {
                Steps.Parse("wait -1");
            }
            catch
            {
                rejected = true;
            }
            Check(rejected, "reject malformed steps");
            string temp = Path.Combine(Settings.Root, @"tests\roundtrip.xml");
            c.Save(temp);
            c.Save(temp);
            Check(Settings.Read(temp).Rules.Count == c.Rules.Count, "configuration roundtrip");
            var cPoints = Shape
                .Decode(Shape.LetterC())
                .Select(p => new Point(200 + p.X * .65, -50 + p.Y * .65))
                .ToList();
            Check(c.Gesture(cPoints, "notepad").Value == "居中", "scaled and offset freehand C");
            Check(
                c.Gesture(
                    new List<Point>
                    {
                        new Point(0, 10),
                        new Point(0, 0),
                        new Point(10, 0),
                        new Point(10, 10),
                        new Point(0, 10),
                    },
                    "notepad"
                ).Value == "Win+D",
                "closed shape shifted start"
            );
            Check(
                c.Gesture(new List<Point> { new Point(0, 50), new Point(0, 0) }, "notepad").Value
                    == "Ctrl+C",
                "straight vs templates"
            );
            Check(
                c.Gesture(
                    new List<Point> { new Point(0, 0), new Point(0, 50), new Point(0, 0) },
                    "chrome"
                ).Value == "Ctrl+R",
                "browser reload"
            );
            Check(
                Preview
                    .For(
                        new Rule
                        {
                            Kind = "片段",
                            Name = "test",
                            Action = "步骤",
                            Value = "wait 50\ntext hello\nleft -80 150",
                        }
                    )
                    .Last()
                    .Contains("-80"),
                "step preview with negative screen coordinates"
            );
            Check(
                Preview
                    .For(c.Rules.First(x => x.Kind == "文本扩展"))[0]
                    .Contains(DateTime.Now.ToString("yyyy-MM-dd")),
                "preview expands dates"
            );
            Check(
                Preview.For(c.Rules.First(x => x.Kind == "快捷键"))[0].Contains("notepad.exe"),
                "program preview without launch"
            );
            var drag = Steps.Parse("drag -20 15 120 140 400")[0];
            var flags = new List<int>();
            Engine
                .AnimateDrag(drag, () => flags.Count == 0, (a, b) => { }, flags.Add)
                .GetAwaiter()
                .GetResult();
            Check(
                flags.SequenceEqual(new[] { 2, 4 }),
                "cancel releases held left button using simulated input"
            );
            flags.Clear();
            bool failed = false;
            try
            {
                Engine
                    .AnimateDrag(
                        drag,
                        () => true,
                        (a, b) =>
                        {
                            if (flags.Count == 1)
                                throw new InvalidOperationException();
                        },
                        flags.Add
                    )
                    .GetAwaiter()
                    .GetResult();
            }
            catch (InvalidOperationException)
            {
                failed = true;
            }
            Check(
                failed && flags.SequenceEqual(new[] { 2, 4 }),
                "drag exception releases held button using simulated input"
            );
            bool badDrag = false;
            try
            {
                Steps.Parse("drag 1 2 3 4 -10");
            }
            catch
            {
                badDrag = true;
            }
            Check(badDrag, "reject invalid drag duration");
            Check(
                c.Gesture(
                    new List<Point>
                    {
                        new Point(0, 0),
                        new Point(3, -40),
                        new Point(8, -83),
                        new Point(16, -86),
                    },
                    "notepad"
                ).Name == "复制",
                "short tail does not break upstroke"
            );
            Check(
                c.Gesture(
                    new List<Point>
                    {
                        new Point(0, 0),
                        new Point(4, -49),
                        new Point(11, -56),
                        new Point(97, -54),
                    },
                    "chrome"
                ).Trigger == "UR",
                "unequal rounded elbow"
            );
            Check(
                c.Gesture(
                    new List<Point> { new Point(0, 0), new Point(0, 0), new Point(6, 0) },
                    "notepad"
                ).Trigger == "R",
                "fast release"
            );
            Check(
                c.Gesture(
                    new List<Point> { new Point(0, 0), new Point(1, 2), new Point(2, 1) },
                    "notepad"
                ) == null,
                "tiny movement remains click"
            );
            Check(c.Gesture(Matcher.Path("Q"), "notepad") == null, "unassigned diagonal rejected");
            var trained = Settings.Defaults();
            var line = Matcher.Path("Q");
            trained.Rules[0].Examples.Add(Shape.Encode(line));
            trained.Threshold = 90;
            Check(trained.Gesture(line, "notepad").Trigger == "U", "learn extra sample");
            var copy = trained.Rules[0].Clone();
            copy.Examples.Clear();
            Check(trained.Rules[0].Examples.Count == 1, "clone isolates samples");
            Check(
                trained.Gesture(
                    new List<Point> { new Point(0, 0), new Point(100, 30), new Point(120, 40) },
                    "notepad"
                ) == null,
                "stricter threshold"
            );
            var trainFile = Path.Combine(Settings.Root, @"tests\trained.xml");
            trained.Save(trainFile);
            var again = Settings.Read(trainFile);
            Check(
                again.Threshold == 90 && again.Gesture(line, "notepad").Trigger == "U",
                "training persistence"
            );
            var old = File.ReadAllText(temp)
                .Replace("<Threshold>75</Threshold>", "")
                .Replace("<Examples />", "")
                .Replace("<ExclusiveApps />", "");
            var legacy = Path.Combine(Settings.Root, @"tests\legacy.xml");
            File.WriteAllText(legacy, old);
            Check(Settings.Read(legacy).Threshold == 75, "legacy config defaults");
            var imported = Settings.Defaults();
            imported.ReviewPending = true;
            var importedPath = Path.Combine(Settings.Root, @"tests\review.xml");
            imported.Save(importedPath);
            Check(Settings.Read(importedPath).ReviewPending, "import pause survives restart");
            var active = File.Exists(Settings.FileName)
                ? Settings.Read(Settings.FileName)
                : Settings.Defaults();
            Check(
                active.Rules.All(rule =>
                    rule.Kind != "手势" || Matcher.Path(rule.Trigger).Count > 1
                ),
                "installed gesture templates readable"
            );
            Check(
                new[] { "U", "D", "R", "L", "E", "Z", "UR", "LU", "DU", "EC" }.All(id =>
                    Matcher
                        .Compare(Matcher.Path(id), new[] { new Rule { Trigger = id } })
                        .First()
                        .Score == 100
                ),
                "direction template identity"
            );
            int sameWinner = 0;
            int previous = 0,
                current = 0,
                total = 0;
            var random = new Random(185);
            foreach (
                string intended in new[] { "U", "D", "R", "L", "E", "Z", "UR", "LU", "DU", "EC" }
            )
            {
                var sampleRule = new Rule { Name = intended, Trigger = intended };
                var scenario = Settings.Defaults();
                if (intended == "EC")
                    scenario.Rules.Add(sampleRule);
                for (int rep = 0; rep < 40; rep++)
                {
                    var ideal = Matcher.Path(intended, .55 + random.NextDouble() * 1.15);
                    var trace = new List<Point> { new Point() };
                    double size = .55 + random.NextDouble() * .85;
                    double lean = (random.NextDouble() - .5) * .38;
                    for (int seg = 1; seg < ideal.Count; seg++)
                    {
                        for (int k = 1; k <= 20; k++)
                        {
                            Point p = ideal[seg - 1] + (ideal[seg] - ideal[seg - 1]) * (k / 20.0);
                            trace.Add(
                                new Point(
                                    (p.X + p.Y * lean) * size + random.NextDouble() * 3,
                                    (p.Y - p.X * lean) * size + random.NextDouble() * 3
                                )
                            );
                        }
                    }
                    if (rep % 3 == 0)
                        trace.Add(trace.Last() + new Vector(9, 4));
                    if (Stroke.Recognize(trace, 5) == intended)
                        previous++;
                    var hit = scenario.Gesture(trace, "chrome");
                    var top = scenario.Rank(trace, "chrome").FirstOrDefault();
                    if (hit == (top == null || top.Score < scenario.Threshold ? null : top.Rule))
                        sameWinner++;
                    if (hit != null && hit.Trigger == intended)
                        current++;
                    else
                        log.AppendLine(
                            "MISS "
                                + intended
                                + " sample "
                                + rep
                                + " as "
                                + (hit == null ? "none" : hit.Trigger)
                        );
                    total++;
                }
            }
            log.AppendLine(
                "INFO  synthetic direction traces: legacy "
                    + previous
                    + "/"
                    + total
                    + ", current "
                    + current
                    + "/"
                    + total
            );
            Check(sameWinner == total, "best match agrees with full ranking");
            Check(current >= previous && current == total, "synthetic noisy stroke comparison");
            var measured = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 500; i++)
                c.Gesture(cPoints, "chrome");
            measured.Stop();
            log.AppendLine("INFO  500 recognitions in " + measured.ElapsedMilliseconds + " ms");
            var conflict = new Rule
            {
                Name = "test",
                Trigger = "U",
                Apps = "EXPLORER.EXE",
                Value = "Ctrl+A",
            };
            Check(
                Ruleset.Conflict(c.Rules, conflict, null).Name == "上级文件夹",
                "overlapping process names"
            );
            conflict.Apps = "notepad";
            Check(Ruleset.Conflict(c.Rules, conflict, null) == null, "app override allowed");
            conflict.Apps = "";
            conflict.Enabled = false;
            Check(Ruleset.Conflict(c.Rules, conflict, null) == null, "disabled duplicate allowed");
            conflict.Enabled = true;
            conflict.Trigger = "Q";
            conflict.Examples.Add(Shape.Encode(Matcher.Path("L")));
            Check(
                Ruleset.Conflict(c.Rules, conflict, null).Trigger == "L",
                "learned gesture collision"
            );
            Check(
                Ruleset.Conflict(c.Rules, c.Rules[0], c.Rules[0]) == null,
                "editing original allowed"
            );
            var tiny = Settings.Defaults();
            tiny.Distance = 3;
            Check(
                tiny.Gesture(new List<Point> { new Point(), new Point(3, 0) }, "editor").Trigger
                    == "R",
                "minimum configured stroke length"
            );
            var scoped = Settings.Defaults();
            Check(
                Settings.Read(legacy).ExclusiveApps == ""
                    && Settings.Read(legacy).Gesture(Matcher.Path("U"), "notepad").Name == "复制",
                "1.2 settings preserve fallback"
            );
            Check(
                Settings.AppendApp("Chrome.EXE, Edge", "chrome") == "Chrome.EXE, Edge",
                "picker skips duplicate process names"
            );
            Check(
                Settings.AppendApp("editor", "other.exe") == "editor, other",
                "picker normalizes executable"
            );
            scoped.ExclusiveApps = "Chrome.exe，explorer;notepad";
            Check(
                !scoped.Eligible("手势", "NOTEPAD").Any(),
                "no mouse interception in empty exclusive scope"
            );
            Check(
                scoped.Gesture(Matcher.Path("U"), "explorer").Name == "上级文件夹",
                "specialized rule still matches"
            );
            Check(
                scoped.Gesture(Matcher.Path("U"), "chrome") == null,
                "exclusive scope blocks global upstroke"
            );
            Check(
                scoped.Gesture(Matcher.Path("U"), "paint").Name == "复制",
                "other applications retain global behavior"
            );
            scoped.Rules.Add(
                new Rule
                {
                    Kind = "快捷键",
                    Trigger = "Ctrl+Alt+Y",
                    Name = "测试",
                    Value = "Ctrl+A",
                }
            );
            Check(
                scoped.Match("快捷键", "Ctrl+Alt+Y", "chrome") == null
                    && scoped.Match("快捷键", "Ctrl+Alt+Y", "paint") != null,
                "exclusive keyboard filtering"
            );
            Check(
                scoped.Match("文本扩展", ";date", "notepad") == null,
                "exclusive expansion filtering"
            );
            Check(
                scoped.Gesture(Matcher.Path("UR", 1.8), "chrome").Name == "新建标签页",
                "unequal elbow remains available in exclusive mode"
            );
            var elbow = Shape.Encode(Matcher.Path("UR"));
            Check(
                Matcher
                    .Compare(Matcher.Path("R"), new[] { new Rule { Trigger = elbow } })
                    .First()
                    .Score < 50,
                "straight stroke does not fire a freehand elbow"
            );
            scoped.Ignore = "explorer";
            Check(
                scoped.Gesture(Matcher.Path("U"), "explorer") == null,
                "ignore takes precedence over exclusive"
            );
            string scopePath = Path.Combine(Settings.Root, @"tests\scope.xml");
            scoped.Save(scopePath);
            Check(
                Settings.Read(scopePath).ExclusiveApps == scoped.ExclusiveApps,
                "application policy roundtrip"
            );
            var exe = @"D:\My Apps\InputNew.exe";
            var cmd = StartupEntry.Command(exe);
            Check(
                cmd == "\"D:\\My Apps\\InputNew.exe\" --tray",
                "startup path quoted with tray argument"
            );
            Check(
                StartupEntry.Classify(null, false, false, exe) == StartupEntry.State.Absent,
                "no startup by default"
            );
            Check(
                StartupEntry.Classify(cmd, false, false, exe) == StartupEntry.State.Current,
                "current user registration"
            );
            Check(
                StartupEntry.Classify(cmd, true, true, exe) == StartupEntry.State.Duplicate,
                "legacy duplicate detected"
            );
            Check(
                StartupEntry.Classify(null, true, true, exe) == StartupEntry.State.Legacy,
                "legacy shortcut supported"
            );
            Check(
                StartupEntry.Classify(null, true, false, exe) == StartupEntry.State.Foreign,
                "protect other shortcut"
            );
            Check(
                StartupEntry.Classify(cmd + " --extra", false, false, exe)
                    == StartupEntry.State.Foreign,
                "protect nonstandard command"
            );
            Check(
                StartupEntry.Classify(cmd, false, false, @"E:\InputNew.exe")
                    == StartupEntry.State.Foreign,
                "protect another installation"
            );
            new Desktop(true).Inspect();
            Check(true, "startup controls visible in first settings panel");
            Check(true, "quick create dialog and six templates validated");
            Check(true, "tray profile selection, deduplication and edit guard");
            Check(true, "12 pages and rule editors rendered (no input hooks)");
            var probe = new Desktop(true);
            probe.Probe();
            Check(true, "tray, window handle and pass-through Windows hook registration / cleanup");
            File.WriteAllText(Path.Combine(Settings.Root, @"tests\result.txt"), log.ToString());
        }
    }
}
