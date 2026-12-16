using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Xml;
using System.Xml.Serialization;

namespace InputNew
{
    public class Rule
    {
        public bool Enabled = true;
        public string Name = "",
            Kind = "手势",
            Trigger = "",
            Apps = "",
            Action = "按键",
            Value = "",
            Profile = "默认",
            Note = "";
        public List<string> Examples = new List<string>();

        public Rule Clone()
        {
            var r = (Rule)MemberwiseClone();
            r.Examples = new List<string>(Examples);
            return r;
        }

        public bool For(string app)
        {
            return Apps.Trim() == "" || Settings.Contains(Apps, app);
        }

        [XmlIgnore]
        public string Display
        {
            get { return Kind == "手势" ? Stroke.Label(Trigger) : Trigger; }
        }
    }

    public class Settings
    {
        public string Profile = "默认",
            Ignore = "mstsc, vmware, VirtualBoxVM, TeamViewer, AnyDesk",
            Color = "#266BFF",
            Button = "右键";

        // Empty in older configurations, so global fallback remains enabled.
        public string ExclusiveApps = "";
        public int Threshold = 75;
        public int Distance = 5,
            Hold = 500,
            Width = 4;
        public bool ReviewPending = false;
        public bool Trail = true,
            Hint = true,
            Expansion = false,
            Sound = false,
            CloseToTray = true;
        public List<Rule> Rules = new List<Rule>();

        public static string Normalize(string s)
        {
            return Regex.Replace(s.Trim().ToLowerInvariant(), @"\.exe$", "");
        }

        public static bool Contains(string names, string app)
        {
            return names
                .Split(',', '，', ';', '\n')
                .Any(n => Normalize(n) != "" && Normalize(n) == Normalize(app));
        }

        public static string AppendApp(string names, string app)
        {
            string normalized = Normalize(app);
            if (normalized.Length == 0 || Contains(names, normalized))
                return names;
            return names.Trim().Length == 0 ? normalized : names.Trim() + ", " + normalized;
        }

        // Use the same candidates in the live hook, the trainer and the keyboard matcher.
        public IEnumerable<Rule> Eligible(string kind, string app)
        {
            if (Contains(Ignore, app))
                return Enumerable.Empty<Rule>();
            bool localOnly = Contains(ExclusiveApps, app);
            return Rules.Where(x =>
                x.Enabled
                && x.Profile == Profile
                && x.Kind == kind
                && (x.Apps.Trim() == "" ? !localOnly : Contains(x.Apps, app))
            );
        }

        public List<Prediction> Rank(List<Point> points, string app)
        {
            if (!Matcher.Travelled(points, Distance))
                return new List<Prediction>();
            return Matcher.Compare(points, Eligible("手势", app));
        }

        public Rule Gesture(List<Point> points, string app)
        {
            if (!Matcher.Travelled(points, Distance))
                return null;
            return Matcher.Best(points, Eligible("手势", app), Threshold);
        }

        public Rule Match(string kind, string t, string app)
        {
            return Eligible(kind, app)
                .Where(x => x.Trigger == t)
                .OrderByDescending(x => x.Apps.Trim() != "")
                .FirstOrDefault();
        }

        public static Settings Defaults()
        {
            var s = new Settings();
            Action<string, string, string, string, string> add = (n, t, a, v, p) =>
                s.Rules.Add(
                    new Rule
                    {
                        Name = n,
                        Trigger = t,
                        Action = a,
                        Value = v,
                        Apps = p,
                    }
                );
            add("复制", "U", "按键", "Ctrl+C", "");
            add("粘贴", "D", "按键", "Ctrl+V", "");
            add("后退", "L", "按键", "Alt+Left", "");
            add("前进", "R", "按键", "Alt+Right", "");
            add("最大化或还原", "E", "窗口", "最大化或还原", "");
            add("最小化", "Z", "窗口", "最小化", "");
            add("窗口居中", Shape.LetterC(), "窗口", "居中", "");
            add("显示桌面", Shape.Square(), "按键", "Win+D", "");
            add("上级文件夹", "U", "按键", "Alt+Up", "explorer");
            const string browsers = "chrome, msedge, firefox, brave, vivaldi";
            add("新建标签页", "UR", "按键", "Ctrl+T", browsers);
            add("恢复标签页", "LU", "按键", "Ctrl+Shift+T", browsers);
            add("重新加载", "DU", "按键", "Ctrl+R", browsers);
            s.Rules.Add(
                new Rule
                {
                    Name = "插入今天的日期",
                    Kind = "文本扩展",
                    Trigger = ";date",
                    Action = "输入文字",
                    Value = "{date}",
                }
            );
            s.Rules.Add(
                new Rule
                {
                    Name = "打开记事本",
                    Kind = "快捷键",
                    Trigger = "Ctrl+Alt+N",
                    Action = "启动程序",
                    Value = "notepad.exe",
                    Enabled = false,
                }
            );
            return s;
        }

        public void Check()
        {
            if (
                Threshold < 50
                || Threshold > 100
                || Profile == null
                || Profile.Trim() == ""
                || Ignore == null
                || ExclusiveApps == null
                || Rules == null
                || Rules.Count > 5000
                || Distance < 3
                || Distance > 100
                || Hold < 100
                || Hold > 3000
                || Width < 1
                || Width > 16
                || !Regex.IsMatch(Color ?? "", "^#[A-Fa-f0-9]{6}$")
                || (Button != "右键" && Button != "中键")
            )
                throw new Exception("常规设置无效");
            foreach (var x in Rules)
                Validate(x);
        }

        public static void Validate(Rule x)
        {
            if (
                x == null
                || String.IsNullOrWhiteSpace(x.Name)
                || String.IsNullOrWhiteSpace(x.Profile)
                || x.Apps == null
                || x.Value == null
                || x.Note == null
            )
                throw new Exception("请填写名称和方案。");
            if (
                x.Examples == null
                || x.Examples.Count > 8
                || x.Examples.Any(z => !Regex.IsMatch(z ?? "", "^~[0-9A-F]{128}$"))
            )
                throw new Exception("手势样本无效");
            if (x.Value.Length > 65536)
                throw new Exception("单个动作内容不能超过 65536 字符");
            if (x.Kind == "手势")
            {
                if (!Regex.IsMatch(x.Trigger ?? "", "^([UDLREQZC]{1,64}|~[0-9A-F]{128})$"))
                    throw new Exception("请绘制手势，或输入方向代码。");
            }
            else if (x.Kind == "快捷键")
            {
                x.Trigger = Chord.Parse(x.Trigger, true).Text;
                if (x.Trigger == "Ctrl+Alt+Shift+F9" || x.Trigger == "Ctrl+Alt+Shift+F8")
                    throw new Exception("这是系统保留的暂停或停止键。");
            }
            else if (x.Kind == "文本扩展")
            {
                if (!Regex.IsMatch(x.Trigger ?? "", "^;[a-z0-9]{1,40}$") || x.Action != "输入文字")
                    throw new Exception("文本扩展请用英文分号加小写字母或数字，动作选择输入文字。");
            }
            else if (x.Kind != "片段")
                throw new Exception("未知触发方式");
            if (x.Action == "按键")
                Chord.Parse(x.Value, false);
            else if (x.Action == "窗口")
            {
                if (!Steps.Windows.Contains(x.Value))
                    throw new Exception("不支持的窗口操作");
            }
            else if (x.Action == "步骤")
                Steps.Parse(x.Value);
            else if (x.Action == "启动程序")
            {
                if (
                    x.Value.IndexOfAny(Path.GetInvalidPathChars()) >= 0
                    || !x.Value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    || !(x.Value == "notepad.exe" || x.Value == "calc.exe" || Steps.Local(x.Value))
                )
                    throw new Exception("请选择本地磁盘上的 .exe 文件。");
            }
            else if (x.Action != "输入文字")
                throw new Exception("未知动作");
            else if (x.Value.Length == 0)
                throw new Exception("请输入要发送的文字。");
        }

        public static string Root = AppDomain.CurrentDomain.BaseDirectory;
        public static string FileName = Path.Combine(Root, @"data\settings.xml");

        public static Settings Read(string path)
        {
            using (
                var r = XmlReader.Create(
                    path,
                    new XmlReaderSettings
                    {
                        DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null,
                        MaxCharactersInDocument = 8388608,
                    }
                )
            )
            {
                var s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(r);
                s.Check();
                return s;
            }
        }

        public void Save(string path)
        {
            Check();
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var w = new StreamWriter(tmp, false, new UTF8Encoding(false)))
                    new XmlSerializer(typeof(Settings)).Serialize(w, this);
                if (new FileInfo(tmp).Length > 8000000)
                    throw new Exception("配置超过 8 MB");
                if (File.Exists(path))
                    File.Replace(tmp, path, path == FileName ? path + ".bak" : null);
                else
                    File.Move(tmp, path);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }
    }

    public class Chord
    {
        public int Mods,
            Vk;
        public string Text;

        public static Chord Parse(string input, bool hot)
        {
            int m = 0;
            var a = input.Trim().Split('+');
            for (int i = 0; i < a.Length - 1; i++)
                switch (a[i].Trim().ToLowerInvariant())
                {
                    case "ctrl":
                        m |= 2;
                        break;
                    case "alt":
                        m |= 1;
                        break;
                    case "shift":
                        m |= 4;
                        break;
                    case "win":
                        m |= 8;
                        break;
                    default:
                        throw new Exception("未知修饰键 " + a[i]);
                }
            string last = a.Last().Trim();
            Key k;
            if (Regex.IsMatch(last, @"^[0-9]$"))
                last = "D" + last;
            if (
                !Enum.TryParse<Key>(last, true, out k)
                || Regex.IsMatch(last, @"^\d")
                || !Enum.IsDefined(typeof(Key), k)
            )
                throw new Exception("按键无效：" + input);
            int v = KeyInterop.VirtualKeyFromKey(k);
            if (v == 0 || Modifier(v) != 0 || v < 8)
                throw new Exception("请设置有效按键");
            if (hot && (m & 11) == 0 && (v < 112 || v > 135))
                throw new Exception("全局快捷键请加 Ctrl、Alt 或 Win，或使用功能键。");
            return new Chord
            {
                Mods = m,
                Vk = v,
                Text = Format(v, m),
            };
        }

        public static int Modifier(int v)
        {
            return v == 17 || v == 162 || v == 163 ? 2
                : v == 18 || v == 164 || v == 165 ? 1
                : v == 16 || v == 160 || v == 161 ? 4
                : v == 91 || v == 92 ? 8
                : 0;
        }

        public static string Format(int v, int m)
        {
            return ((m & 2) > 0 ? "Ctrl+" : "")
                + ((m & 1) > 0 ? "Alt+" : "")
                + ((m & 4) > 0 ? "Shift+" : "")
                + ((m & 8) > 0 ? "Win+" : "")
                + KeyInterop.KeyFromVirtualKey(v);
        }
    }

    public static class Stroke
    {
        public static readonly string Directions = "REUQLZDC";

        public static string Label(string s)
        {
            if (s.StartsWith("~"))
                return "自绘手势";
            string[] words = { "右", "右上", "上", "左上", "左", "左下", "下", "右下" };
            return String.Join(
                "、",
                s.Where(c => Directions.Contains(c)).Select(c => words[Directions.IndexOf(c)])
            );
        }

        public static string Recognize(List<Point> raw, double min)
        {
            if (raw.Count < 2)
                return "";
            var points = new List<Point>();
            points.Add(raw[0]);
            double length = 0;
            for (int i = 1; i < raw.Count; i++)
            {
                if ((raw[i] - points.Last()).Length >= 2 || i == raw.Count - 1)
                {
                    length += (raw[i] - points.Last()).Length;
                    points.Add(raw[i]);
                }
            }
            if (length < min || points.Count < 2)
                return "";
            double eps = Math.Max(3, Math.Min(22, length * .085));
            var keep = new SortedSet<int> { 0, points.Count - 1 };
            Simplify(points, 0, points.Count - 1, eps, keep, 0);
            string result = "";
            Point last = points[0];
            foreach (int index in keep.Skip(1))
            {
                Vector v = points[index] - last;
                if (v.Length < Math.Min(min, Math.Max(3, length * .045)))
                    continue;
                int d = (int)Math.Round(Math.Atan2(-v.Y, v.X) * 4 / Math.PI);
                char c = Directions[(8 + d) % 8];
                if (result.Length == 0 || result.Last() != c)
                    result += c;
                last = points[index];
            }
            return result;
        }

        static void Simplify(
            List<Point> p,
            int a,
            int b,
            double eps,
            SortedSet<int> keep,
            int depth
        )
        {
            if (b <= a + 1 || depth > 16 || keep.Count > 64)
                return;
            int split = -1;
            double max = eps;
            Vector line = p[b] - p[a];
            for (int i = a + 1; i < b; i++)
            {
                Vector v = p[i] - p[a];
                double t =
                    line.LengthSquared == 0
                        ? 0
                        : Math.Max(0, Math.Min(1, (v * line) / line.LengthSquared));
                double distance = (v - line * t).Length;
                if (distance > max)
                {
                    max = distance;
                    split = i;
                }
            }
            if (split > 0)
            {
                keep.Add(split);
                Simplify(p, a, split, eps, keep, depth + 1);
                Simplify(p, split, b, eps, keep, depth + 1);
            }
        }
    }

    public class Step
    {
        public string Op,
            Arg;
        public int A,
            B,
            X,
            Y,
            Duration;
    }

    public static class Steps
    {
        public static readonly string[] Windows =
        {
            "最大化或还原",
            "最大化",
            "最小化",
            "还原",
            "左半屏",
            "右半屏",
            "居中",
            "置顶切换",
            "关闭",
        };

        public static bool Local(string path)
        {
            return Regex.IsMatch(path, @"^[A-Za-z]:\\")
                && new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Fixed;
        }

        public static List<Step> Parse(string input)
        {
            var result = new List<Step>();
            int total = 0,
                line = 0;
            foreach (string raw in input.Replace("\r", "").Split('\n'))
            {
                line++;
                string s = raw.TrimStart();
                if (s.Trim() == "" || s.StartsWith("#"))
                    continue;
                var parts = s.Split(new[] { ' ' }, 2);
                var x = new Step
                {
                    Op = parts[0].ToLowerInvariant(),
                    Arg = parts.Length == 2 ? parts[1] : "",
                };
                var args = x.Arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                bool ok = true;
                switch (x.Op)
                {
                    case "key":
                        Chord.Parse(x.Arg, false);
                        break;
                    case "text":
                        ok = x.Arg.Length > 0;
                        break;
                    case "window":
                        ok = Windows.Contains(x.Arg);
                        break;
                    case "wait":
                        ok = int.TryParse(x.Arg, out x.A) && x.A >= 0 && x.A <= 60000;
                        total += x.A;
                        break;
                    case "wheel":
                        ok = int.TryParse(x.Arg, out x.A) && Math.Abs((long)x.A) <= 100;
                        break;
                    case "drag":
                    case "rdrag":
                    case "mdrag":
                        ok =
                            args.Length == 5
                            && int.TryParse(args[0], out x.A)
                            && int.TryParse(args[1], out x.B)
                            && int.TryParse(args[2], out x.X)
                            && int.TryParse(args[3], out x.Y)
                            && int.TryParse(args[4], out x.Duration)
                            && x.Duration >= 20
                            && x.Duration <= 60000;
                        if (ok)
                            total += x.Duration;
                        break;
                    case "left":
                    case "right":
                    case "middle":
                    case "move":
                        ok =
                            args.Length == 2
                            && int.TryParse(args[0], out x.A)
                            && int.TryParse(args[1], out x.B);
                        break;
                    default:
                        ok = false;
                        break;
                }
                if (!ok)
                    throw new Exception("第 " + line + " 行格式错误：" + s);
                result.Add(x);
                if (result.Count > 2000 || total > 300000)
                    throw new Exception("步骤上限 2000 行，等待上限 5 分钟。");
            }
            if (result.Count == 0)
                throw new Exception("请添加动作步骤。");
            return result;
        }

        public static string Expand(string s)
        {
            return s.Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"))
                .Replace("{time}", DateTime.Now.ToString("HH:mm"))
                .Replace("{newline}", "\r\n");
        }
    }
}
