using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace InputNew
{
    class Engine : IDisposable
    {
        public Settings Config;
        public bool ProbeOnly,
            Paused,
            Editing,
            Recording,
            Busy;
        public Action<string> Status;
        public Action Toggle,
            Finish;
        public Action<List<Point>, string, bool> Paint;
        public List<string> Macro = new List<string>();
        public Action<int> Count;
        public IntPtr Main,
            RecordBar;
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        readonly DispatcherTimer timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16),
        };
        readonly Stopwatch clock = Stopwatch.StartNew();
        List<Point> points = new List<Point>(256);
        Rule[] candidates;
        bool rendering,
            pendingHint;
        string hint = "";
        long lastFrame,
            lastHint;
        readonly HashSet<int> swallowed = new HashSet<int>();
        readonly IntPtr eat = new IntPtr(1);
        Native.Callback mouse,
            keyboard;
        IntPtr mh,
            kh,
            target,
            typingWindow;
        int epoch,
            flag,
            up;
        long lastMove,
            lastEvent,
            recordStart,
            pressTime;
        Native.XY pressed;
        int pressButton;
        bool drawing,
            moved,
            dirty;
        string app = "",
            prefix = "";

        public Engine(Settings s)
        {
            Config = s;
            timer.Tick += (a, b) => Tick();
        }

        public void Start()
        {
            mouse = OnMouse;
            keyboard = OnKey;
            IntPtr module = Native.GetModuleHandle(null);
            mh = Native.SetWindowsHookEx(14, mouse, module, 0);
            kh = Native.SetWindowsHookEx(13, keyboard, module, 0);
            if (mh == IntPtr.Zero || kh == IntPtr.Zero)
            {
                Dispose();
                throw new Exception("无法启动全局输入，请检查 Windows 权限。");
            }
        }

        internal static void AppendPoint(ref List<Point> samples, Point p)
        {
            // Keep the start and the latest 1024 samples at full precision.
            // A new list also tells the renderer to rebuild the simplified prefix.
            if (samples.Count >= 4096)
            {
                var reduced = new List<Point>(4096);
                int split = samples.Count - 1024;
                for (int i = 0; i < split; i += 2)
                    reduced.Add(samples[i]);
                for (int i = split; i < samples.Count; i++)
                    reduced.Add(samples[i]);
                samples = reduced;
            }
            samples.Add(p);
        }

        void EndFrames()
        {
            if (rendering)
                CompositionTarget.Rendering -= OnFrame;
            rendering = pendingHint = dirty = false;
            candidates = null;
            hint = "";
            if (!Recording)
                timer.Stop();
        }

        void OnFrame(object sender, EventArgs args)
        {
            if (drawing && moved)
                DrawFrame(clock.ElapsedMilliseconds);
        }

        void DrawFrame(long now)
        {
            if (!dirty && !pendingHint)
            {
                if (rendering && now - lastMove >= 120)
                {
                    CompositionTarget.Rendering -= OnFrame;
                    rendering = false;
                }
                return;
            }
            lastFrame = now;
            bool paint = dirty;
            dirty = false;
            if (pendingHint && now - lastHint >= 32)
            {
                pendingHint = false;
                lastHint = now;
                if (candidates == null)
                    candidates = Config.Eligible("手势", app).ToArray();
                var rule = Matcher.Best(points, candidates, Config.Threshold);
                string next = rule == null ? "" : rule.Name;
                paint |= next != hint;
                hint = next;
            }
            if (paint)
                Paint(points, hint, false);
        }

        public void Stop()
        {
            epoch++;
            prefix = "";
            timer.Stop();
            EndFrames();
            if (drawing)
            {
                drawing = false;
                Paint(null, "", true);
            }
            if (Recording)
            {
                Recording = false;
                Post(Finish);
            }
        }

        public void Dispose()
        {
            timer.Stop();
            EndFrames();
            epoch++;
            if (mh != IntPtr.Zero)
                Native.UnhookWindowsHookEx(mh);
            if (kh != IntPtr.Zero)
                Native.UnhookWindowsHookEx(kh);
            mh = kh = IntPtr.Zero;
        }

        void Post(Action a)
        {
            dispatcher.BeginInvoke(a);
        }

        void Error(Exception ex)
        {
            Post(() => Status(ex.Message));
        }

        void Tick()
        {
            if (Recording && clock.ElapsedMilliseconds - recordStart >= 120000)
            {
                Recording = false;
                Post(Finish);
            }
            if (!drawing)
            {
                if (!Recording)
                    timer.Stop();
                return;
            }
            if (!moved && clock.ElapsedMilliseconds - lastMove >= Config.Hold)
            {
                drawing = false;
                EndFrames();
                try
                {
                    Native.Button(flag);
                }
                catch (Exception e)
                {
                    Error(e);
                }
                return;
            }
            // When WPF has no visible windows it may not raise a rendering event.
            if (moved && (dirty || pendingHint) && clock.ElapsedMilliseconds - lastFrame >= 32)
                DrawFrame(clock.ElapsedMilliseconds);
        }

        public void Record()
        {
            Stop();
            pressButton = 0;
            Macro.Clear();
            recordStart = lastEvent = clock.ElapsedMilliseconds;
            Recording = true;
            timer.Start();
        }

        void Add(string line, long started = 0)
        {
            long now = clock.ElapsedMilliseconds;
            long interval = (started == 0 ? now : started) - lastEvent;
            if (Macro.Count > 0 && interval > 40)
                Macro.Add("wait " + Math.Min(60000, interval));
            lastEvent = now;
            Macro.Add(line);
            Post(() => Count(Macro.Count));
            if (Macro.Count >= 1900)
            {
                Recording = false;
                Post(Finish);
            }
        }

        IntPtr OnMouse(int code, IntPtr msg, IntPtr data)
        {
            if (code >= 0 && !ProbeOnly && (drawing || (int)msg != 512))
                try
                {
                    Native.Mouse x;
                    if ((int)msg == 512)
                    {
                        // WM_MOUSEMOVE only needs POINT and flags from MSLLHOOKSTRUCT.
                        x = new Native.Mouse();
                        x.pt.x = Marshal.ReadInt32(data);
                        x.pt.y = Marshal.ReadInt32(data, 4);
                        x.flags = Marshal.ReadInt32(data, 12);
                    }
                    else
                        x = (Native.Mouse)Marshal.PtrToStructure(data, typeof(Native.Mouse));
                    if ((x.flags & 1) == 0 && HandleMouse((int)msg, x))
                        return eat;
                }
                catch (Exception e)
                {
                    drawing = false;
                    EndFrames();
                    Post(() =>
                    {
                        if (!drawing)
                            Paint(null, "", true);
                    });
                    Error(e);
                }
            return Native.CallNextHookEx(mh, code, msg, data);
        }

        bool HandleMouse(int m, Native.Mouse x)
        {
            if (m != 512)
                prefix = "";
            if (Recording)
            {
                if (pressButton != 0 && m == pressButton + 1)
                {
                    int down = pressButton;
                    pressButton = 0;
                    long elapsed = clock.ElapsedMilliseconds - pressTime;
                    if (Math.Abs(x.pt.x - pressed.x) >= 5 || Math.Abs(x.pt.y - pressed.y) >= 5)
                        Add(
                            (
                                down == 513 ? "drag "
                                : down == 516 ? "rdrag "
                                : "mdrag "
                            )
                                + pressed.x
                                + " "
                                + pressed.y
                                + " "
                                + x.pt.x
                                + " "
                                + x.pt.y
                                + " "
                                + Math.Max(20, Math.Min(60000, elapsed)),
                            pressTime
                        );
                    else
                        Add(
                            (
                                down == 513 ? "left "
                                : down == 516 ? "right "
                                : "middle "
                            )
                                + pressed.x
                                + " "
                                + pressed.y,
                            pressTime
                        );
                    return false;
                }
                if (m == 513 || m == 516 || m == 519 || m == 522)
                {
                    var source = Native.GetAncestor(Native.WindowFromPoint(x.pt), 2);
                    if (source == Main || source == RecordBar)
                        return false;
                    if (m == 522)
                        Add("wheel " + ((short)(x.data >> 16) / 120));
                    else
                    {
                        pressButton = m;
                        pressed = x.pt;
                        pressTime = clock.ElapsedMilliseconds;
                    }
                }
                return false;
            }
            if (Paused || Editing || Busy)
                return false;
            var p = new Point(x.pt.x, x.pt.y);
            if (!drawing)
            {
                if (m != (Config.Button == "右键" ? 516 : 519) || Native.Down(17))
                    return false;
                target = Native.GetAncestor(Native.WindowFromPoint(x.pt), 2);
                if (!Native.Safe(target))
                    return false;
                app = Native.App(target);
                if (app == "" || app == "inputnew")
                    return false;
                if (!Config.Eligible("手势", app).Any())
                    return false;
                flag = m == 516 ? 8 : 32;
                up = m + 1;
                points.Clear();
                points.Add(p);
                lastMove = clock.ElapsedMilliseconds;
                drawing = true;
                moved = dirty = false;
                lastHint = -32;
                timer.Start();
                return true;
            }
            if (m == 512)
            {
                if ((p - points[points.Count - 1]).LengthSquared >= 4)
                {
                    AppendPoint(ref points, p);
                    lastMove = clock.ElapsedMilliseconds;
                    if (
                        !moved
                        && (p - points[0]).LengthSquared >= Config.Distance * Config.Distance
                    )
                        moved = true;
                    if (moved && (Config.Trail || Config.Hint))
                    {
                        dirty = true;
                        pendingHint = Config.Hint;
                        if (!rendering)
                        {
                            rendering = true;
                            lastFrame = lastMove;
                            CompositionTarget.Rendering += OnFrame;
                            // Bootstrap a hidden tray window outside the mouse callback.
                            dispatcher.BeginInvoke(
                                DispatcherPriority.Render,
                                new Action(() =>
                                {
                                    if (drawing && moved && dirty)
                                        DrawFrame(clock.ElapsedMilliseconds);
                                })
                            );
                        }
                    }
                }
                return false;
            }
            if (m == up)
            {
                drawing = false;
                EndFrames();
                if (!moved && (p - points[0]).Length < Config.Distance)
                {
                    int f = flag;
                    Post(() =>
                    {
                        try
                        {
                            Native.Click(f);
                        }
                        catch (Exception e)
                        {
                            Error(e);
                        }
                    });
                    return true;
                }
                points.Add(p);
                var finished = points;
                points = new List<Point>(256);
                string process = app;
                int generation = epoch;
                IntPtr h = target;
                Post(() =>
                {
                    if (!drawing || !moved)
                        Paint(null, "", true);
                    if (generation != epoch || Paused || Editing)
                        return;
                    var rule = Config.Gesture(finished, process);
                    if (rule != null)
                        Run(rule, h, 0);
                });
                return true;
            }
            return false;
        }

        IntPtr OnKey(int code, IntPtr msg, IntPtr data)
        {
            if (code >= 0 && !ProbeOnly)
                try
                {
                    var k = (Native.Keyboard)Marshal.PtrToStructure(data, typeof(Native.Keyboard));
                    if ((k.flags & 16) == 0 && HandleKey(k.vk, (k.flags & 128) != 0))
                        return eat;
                }
                catch (Exception e)
                {
                    Error(e);
                }
            return Native.CallNextHookEx(kh, code, msg, data);
        }

        bool HandleKey(int v, bool release)
        {
            if (release)
                return swallowed.Remove(v);
            if (swallowed.Contains(v))
                return true;
            if (Chord.Modifier(v) != 0)
            {
                prefix = "";
                return false;
            }
            int mods = Native.Mods();
            if ((v == 120 && mods == 7) || (v == 119 && mods == 0 && Recording))
            {
                Stop();
                swallowed.Add(v);
                Post(() => Status("已停止"));
                return true;
            }
            if (v == 119 && mods == 7)
            {
                Stop();
                Post(Toggle);
                swallowed.Add(v);
                return true;
            }
            if (Recording)
            {
                if (
                    ((mods & 11) != 0 || v >= 112 && v <= 135 || v >= 33 && v <= 40)
                    && v != 231
                    && Native.GetForegroundWindow() != Main
                )
                {
                    string text = Chord.Format(v, mods);
                    try
                    {
                        Chord.Parse(text, false);
                        Add("key " + text);
                    }
                    catch { }
                }
                return false;
            }
            if (Paused || Editing || Busy || drawing)
            {
                prefix = "";
                return false;
            }
            bool chord = (mods & 11) != 0 || v >= 112 && v <= 135;
            if (!chord && !Config.Expansion)
            {
                prefix = "";
                return false;
            }
            var h = Native.GetForegroundWindow();
            if (h != typingWindow)
            {
                prefix = "";
                typingWindow = h;
            }
            if (!Native.Safe(h) || h == Main || h == RecordBar)
            {
                prefix = "";
                return false;
            }
            if (chord)
            {
                prefix = "";
                string t = Chord.Format(v, mods);
                if (!Config.Rules.Any(x => x.Kind == "快捷键" && x.Trigger == t && x.Enabled))
                    return false;
                var r = Config.Match("快捷键", t, Native.App(h));
                if (r == null)
                    return false;
                swallowed.Add(v);
                Post(() => Run(r, h, 0));
                return true;
            }
            if (mods != 0)
            {
                prefix = "";
                return false;
            }
            if (v == 186)
            {
                prefix = ";";
                return false;
            }
            if (prefix.Length == 0)
                return false;
            if (v == 32)
            {
                var r = Config.Match("文本扩展", prefix, Native.App(h));
                int n = prefix.Length;
                prefix = "";
                if (r != null)
                {
                    swallowed.Add(v);
                    Post(() => Run(r, h, n));
                    return true;
                }
            }
            else if (v == 8)
                prefix = prefix.Substring(0, prefix.Length - 1);
            else if ((v >= 65 && v <= 90) || (v >= 48 && v <= 57))
            {
                prefix += char.ToLowerInvariant((char)v);
                if (
                    !Config.Rules.Any(r =>
                        r.Kind == "文本扩展"
                        && r.Trigger.StartsWith(prefix, StringComparison.Ordinal)
                    )
                )
                    prefix = "";
            }
            else
                prefix = "";
            return false;
        }

        internal static async Task AnimateDrag(
            Step x,
            Func<bool> active,
            Action<int, int> move,
            Action<int> button
        )
        {
            int flag =
                x.Op == "drag" ? 2
                : x.Op == "rdrag" ? 8
                : 32;
            move(x.A, x.B);
            if (!active())
                return;
            button(flag);
            try
            {
                var watch = Stopwatch.StartNew();
                while (active())
                {
                    double t = Math.Min(1, (double)watch.ElapsedMilliseconds / x.Duration);
                    move(
                        (int)Math.Round(x.A + (x.X - (double)x.A) * t),
                        (int)Math.Round(x.B + (x.Y - (double)x.B) * t)
                    );
                    if (t >= 1)
                        break;
                    await Task.Delay(12);
                }
            }
            finally
            {
                button(flag * 2);
            }
        }

        async Task Drag(Step x, int id)
        {
            if (!Native.OnScreen(x.X, x.Y))
                throw new Exception("拖动终点超出屏幕范围");
            await AnimateDrag(x, () => id == epoch, Native.Move, Native.Button);
        }

        public async void Run(Rule r, IntPtr h, int erase)
        {
            if (Busy || Recording || Paused || Editing)
                return;
            int id = epoch;
            Busy = true;
            try
            {
                Settings.Validate(r);
                if (!Native.Safe(h))
                    throw new Exception("未找到目标窗口。");
                if ((r.Kind == "手势" || r.Kind == "片段") && Native.GetForegroundWindow() != h)
                {
                    Native.SetForegroundWindow(h);
                    for (
                        int retry = 0;
                        retry < 8 && id == epoch && Native.GetForegroundWindow() != h;
                        retry++
                    )
                        await Task.Delay(12);
                }
                for (int i = 0; i < 100 && Native.Mods() != 0 && id == epoch; i++)
                    await Task.Delay(15);
                if (id != epoch)
                    return;
                if (Native.Mods() != 0 || Native.GetForegroundWindow() != h)
                    throw new Exception("目标窗口或组合键状态改变，动作已取消");
                if (Config.Sound)
                    System.Media.SystemSounds.Asterisk.Play();
                Status("执行中 · " + r.Name);
                for (int i = 0; i < erase; i++)
                    Native.Press(Chord.Parse("Back", false));
                switch (r.Action)
                {
                    case "窗口":
                        Native.WindowAction(h, r.Value);
                        break;
                    case "按键":
                        Native.Press(Chord.Parse(r.Value, false));
                        break;
                    case "输入文字":
                        Native.Type(Steps.Expand(r.Value));
                        break;
                    case "启动程序":
                        string path = r.Value.Contains("\\")
                            ? r.Value
                            : Path.Combine(Environment.SystemDirectory, r.Value);
                        if (!File.Exists(path))
                            throw new Exception("找不到 " + path);
                        Process.Start(new ProcessStartInfo(path) { UseShellExecute = false });
                        break;
                    case "步骤":
                        foreach (Step x in Steps.Parse(r.Value))
                        {
                            if (id != epoch)
                                return;
                            if (x.Op == "wait")
                            {
                                for (int left = x.A; left > 0 && id == epoch; left -= 50)
                                    await Task.Delay(Math.Min(50, left));
                                continue;
                            }
                            if (x.Op == "key" || x.Op == "text" || x.Op == "window")
                            {
                                var dest = Native.GetForegroundWindow();
                                if (
                                    !Native.Safe(dest)
                                    || dest == Main
                                    || Settings.Contains(Config.Ignore, Native.App(dest))
                                )
                                    throw new Exception("宏已在受保护窗口停止");
                                if (x.Op == "key")
                                    Native.Press(Chord.Parse(x.Arg, false));
                                else if (x.Op == "text")
                                    Native.Type(Steps.Expand(x.Arg));
                                else
                                    Native.WindowAction(dest, x.Arg);
                            }
                            else
                            {
                                var hit =
                                    x.Op == "wheel"
                                        ? Native.GetForegroundWindow()
                                        : Native.GetAncestor(
                                            Native.WindowFromPoint(
                                                new Native.XY { x = x.A, y = x.B }
                                            ),
                                            2
                                        );
                                if (
                                    hit == Main
                                    || Settings.Contains(Config.Ignore, Native.App(hit))
                                )
                                    throw new Exception("已停止向忽略窗口发送鼠标操作");
                                if (x.Op.EndsWith("drag"))
                                {
                                    var end = Native.GetAncestor(
                                        Native.WindowFromPoint(new Native.XY { x = x.X, y = x.Y }),
                                        2
                                    );
                                    if (
                                        end == Main
                                        || Settings.Contains(Config.Ignore, Native.App(end))
                                    )
                                        throw new Exception("拖动终点位于忽略窗口");
                                    await Drag(x, id);
                                }
                                else
                                    Native.MouseStep(x);
                            }
                            await Task.Delay(12);
                        }
                        break;
                }
                if (id == epoch)
                    Status("已完成 · " + r.Name);
            }
            catch (Exception e)
            {
                Status(e.Message);
            }
            finally
            {
                Busy = false;
            }
        }
    }
}
