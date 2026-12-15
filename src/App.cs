using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace InputNew
{
    partial class Desktop : Visuals
    {
        Window win;
        Settings cfg;
        Engine engine;
        Forms.NotifyIcon tray;
        Trail trail = new Trail();
        StackPanel nav,
            body,
            tools,
            filters;
        ComboBox profile;
        string page = "全部操作",
            search = "",
            scope = "全部范围";
        bool exiting,
            loading,
            test;
        TextBox searchBox;
        bool gallery = true;
        readonly string[] pages =
        {
            "全部操作",
            "鼠标手势",
            "快捷键",
            "文本扩展",
            "动作片段",
            "宏录制",
            "应用范围",
            "手势训练",
            "动作预览",
            "常规设置",
            "备份与恢复",
            "使用帮助",
        };
        readonly string[] icons =
        {
            "\uE80F",
            "\uEDA4",
            "\uE765",
            "\uE8D2",
            "\uE8FD",
            "\uE7C8",
            "\uECAA",
            "\uE929",
            "\uE7C1",
            "\uE713",
            "\uE896",
            "\uE897",
        };

        T Find<T>(string name)
            where T : class
        {
            return (T)win.FindName(name);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            bool smoke = args.Contains("--test");
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (smoke)
                {
                    Directory.CreateDirectory(Path.Combine(Settings.Root, "tests"));
                    Tests.Run();
                    return 0;
                }
                bool first;
                using (var mutex = new Mutex(true, @"Local\InputNew.UserSession", out first))
                {
                    if (!first)
                    {
                        MessageBox.Show("InputNew 已在运行，双击托盘图标可打开。", "InputNew");
                        return 0;
                    }
                    var d = new Desktop(false);
                    try
                    {
                        d.Start();
                        if (!args.Contains("--tray"))
                            d.win.Show();
                        return app.Run();
                    }
                    finally
                    {
                        d.Cleanup();
                    }
                }
            }
            catch (Exception e)
            {
                if (smoke)
                    File.WriteAllText(
                        Path.Combine(Settings.Root, @"tests\result.txt"),
                        "FAIL\n" + e
                    );
                else
                    MessageBox.Show(
                        e.GetBaseException().Message,
                        "InputNew 启动失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                return 1;
            }
        }

        public Desktop(bool testing)
        {
            test = testing;
            Directory.CreateDirectory(Path.Combine(Settings.Root, "data"));
            if (testing)
                cfg = Settings.Defaults();
            else if (File.Exists(Settings.FileName))
                cfg = Settings.Read(Settings.FileName);
            else
            {
                cfg = Settings.Defaults();
                cfg.Save(Settings.FileName);
            }
            using (
                var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")
            )
                win = (Window)XamlReader.Load(stream);
            win.MaxHeight = SystemParameters.WorkArea.Height;
            win.MaxWidth = SystemParameters.WorkArea.Width;
            nav = Find<StackPanel>("Nav");
            body = Find<StackPanel>("Body");
            filters = Find<StackPanel>("Filters");
            tools = Find<StackPanel>("Tools");
            profile = Find<ComboBox>("Profiles");
            engine = new Engine(cfg)
            {
                Status = Report,
                Toggle = Toggle,
                Finish = EndRecording,
                Count = n =>
                {
                    if (recText != null)
                        recText.Text = "录制中  ·  " + n + " 条步骤";
                },
                Paint = (p, h, hide) => trail.Render(cfg, p, h, hide),
            };
            profile.SelectionChanged += (a, b) =>
            {
                if (!loading && profile.SelectedItem != null)
                {
                    ChangeProfile((string)profile.SelectedItem);
                }
            };
            Find<Button>("Quick").Click += (a, b) => QuickCreate();
            Find<Button>("Pause").Click += (a, b) => Toggle();
            win.Closing += (a, b) =>
            {
                if (exiting || test)
                    return;
                b.Cancel = true;
                if (cfg.CloseToTray)
                    win.Hide();
                else
                    Exit();
            };
            win.PreviewKeyDown += (a, e) =>
            {
                if (
                    e.Key == System.Windows.Input.Key.N
                    && System.Windows.Input.Keyboard.Modifiers
                        == System.Windows.Input.ModifierKeys.Control
                )
                {
                    e.Handled = true;
                    if (!e.IsRepeat)
                        QuickCreate();
                    return;
                }
                if (e.Key == System.Windows.Input.Key.F1)
                    Go("使用帮助");
                if (
                    e.Key == System.Windows.Input.Key.K
                    && System.Windows.Input.Keyboard.Modifiers
                        == System.Windows.Input.ModifierKeys.Control
                )
                {
                    if (searchBox == null)
                        Go("全部操作");
                    searchBox.Focus();
                    searchBox.SelectAll();
                    e.Handled = true;
                }
            };
            win.SourceInitialized += (a, b) => engine.Main = new WindowInteropHelper(win).Handle;
            RefreshProfiles();
            ShowState();
            Go(page);
        }

        void Start()
        {
            var icon = System.Drawing.Icon.ExtractAssociatedIcon(
                Assembly.GetExecutingAssembly().Location
            );
            tray = new Forms.NotifyIcon
            {
                Icon = icon,
                Text = "InputNew · 输入自动化",
                Visible = true,
            };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开 InputNew", null, (a, b) => Open());
            var profiles = new Forms.ToolStripMenuItem("切换方案");
            menu.Items.Add(profiles);
            menu.Opening += (sender, args) =>
            {
                profiles.Enabled = !engine.Editing && !engine.Recording && !engine.Busy;
                FillProfiles(profiles);
            };
            menu.Items.Add("暂停 / 恢复", null, (a, b) => Toggle());
            menu.Items.Add("立即停止动作", null, (a, b) => engine.Stop());
            menu.Items.Add("退出", null, (a, b) => Exit());
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (a, b) => Open();
            engine.Main = new WindowInteropHelper(win).EnsureHandle();
            if (!test && cfg.ReviewPending)
            {
                engine.Paused = true;
                Report("已导入新配置。请在动作预览中检查后再恢复。");
                ShowState();
            }
            else if (!test && Process.GetProcessesByName("Input.Observer").Length > 0)
            {
                engine.Paused = true;
                Report("检测到 Input.Observer，已暂停。请先退出原版，再点「恢复」。");
                Find<TextBlock>("State").ToolTip = "请先退出 Input.Observer，避免手势冲突。";
                ShowState();
            }
            engine.Start();
        }

        void Cleanup()
        {
            engine.Dispose();
            trail.Close();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
        }

        void Open()
        {
            win.Show();
            win.WindowState = WindowState.Normal;
            win.Activate();
        }

        void Exit()
        {
            exiting = true;
            Application.Current.Shutdown();
        }

        void Toggle()
        {
            if (engine.Paused && cfg.ReviewPending)
            {
                if (
                    MessageBox.Show(
                        "请先检查导入的按键、鼠标动作和程序路径。确认启用这些规则吗？",
                        "启用导入的配置",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    ) != MessageBoxResult.Yes
                )
                    return;
                cfg.ReviewPending = false;
                Save();
            }
            engine.Stop();
            engine.Paused = !engine.Paused;
            ShowState();
        }

        void ShowState()
        {
            var s = Find<TextBlock>("State");
            s.Text = engine.Paused ? "●   已暂停" : "●   运行中";
            s.Foreground = Color(engine.Paused ? Muted : Green);
            Find<Button>("Pause").Content = engine.Paused ? "恢复" : "暂停";
            if (tray != null)
                tray.Text = "InputNew · " + (engine.Paused ? "已暂停" : "运行中");
        }

        void Report(string s)
        {
            var t = Find<TextBlock>("Status");
            t.Text = s;
            t.ToolTip = s;
        }

        void Save()
        {
            try
            {
                if (!test)
                    cfg.Save(Settings.FileName);
                Report("已保存   ·   " + DateTime.Now.ToString("HH:mm:ss"));
            }
            catch (Exception ex)
            {
                MessageBox.Show("更改仅在内存中生效，未写入磁盘。\n" + ex.Message);
            }
            RefreshProfiles();
        }

        void RefreshProfiles()
        {
            loading = true;
            profile.ItemsSource = Profiles();
            profile.SelectedItem = cfg.Profile;
            loading = false;
        }

        void Go(string name)
        {
            if (page != name)
            {
                scope = "全部范围";
                search = "";
            }
            page = name;
            searchBox = null;
            body.Children.Clear();
            filters.Children.Clear();
            tools.Children.Clear();
            nav.Children.Clear();
            Find<ScrollViewer>("Scroll").ScrollToTop();
            Find<TextBlock>("Heading").Text = name;
            Find<TextBlock>("Bread").Text =
                (
                    Array.IndexOf(pages, name) < 6 ? "自动化"
                    : Array.IndexOf(pages, name) < 9 ? "调试与范围"
                    : "系统"
                )
                + "     /     "
                + cfg.Profile;
            for (int i = 0; i < pages.Length; i++)
            {
                string n = pages[i];
                if (i == 0 || i == 6 || i == 9)
                    Put(
                        nav,
                        Text(
                            i == 0 ? "自动化"
                                : i == 6 ? "调试与范围"
                                : "系统",
                            12,
                            "#83849A"
                        )
                    ).Margin = new Thickness(12, i == 0 ? 0 : 13, 0, 6);
                var row = Row();
                var ico = Put(row, Text(icons[i], 16, n == page ? Blue : "#70738B"));
                ico.FontFamily = new FontFamily("Segoe MDL2 Assets");
                ico.Width = 30;
                Put(row, Text(n, 14, n == page ? Blue : "#48495F", n == page));
                var b = Put(nav, Btn("", () => Go(n)));
                b.Content = row;
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.Padding = new Thickness(12, 7, 0, 7);
                b.Margin = new Thickness(0, 1, 0, 1);
                b.Background = Color(n == page ? "#E5E1FC" : "#F3F3F9");
                b.BorderBrush = b.Background;
            }
            if (Array.IndexOf(pages, page) < 5)
                Library();
            else if (page == "应用范围")
                Groups();
            else if (page == "常规设置")
                Options();
            else if (page == "手势训练")
                Practice();
            else if (page == "动作预览")
                Sandbox();
            else if (page == "宏录制")
                Recorder();
            else if (page == "备份与恢复")
                Files();
            else
                Help();
        }

        void Caption(string s)
        {
            Find<TextBlock>("Caption").Text = s;
        }

        string Kind()
        {
            return page == "鼠标手势" ? "手势"
                : page == "动作片段" ? "片段"
                : page == "全部操作" ? ""
                : page;
        }

        static void LineText(Panel host, string s, int size, string tint, bool bold)
        {
            var t = Put(host, Text(s, size, tint, bold));
            t.TextWrapping = TextWrapping.NoWrap;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.ToolTip = s;
        }

        void Library()
        {
            string kind = Kind();
            Caption(
                kind == "文本扩展"
                    ? (
                        cfg.Expansion
                            ? "英文输入法下键入缩写并按空格展开"
                            : "当前已关闭 · 可在常规设置中启用"
                    )
                : kind == "片段" ? "保存可复用的动作，使用「绑定」添加触发方式。"
                : kind == "手势" ? "按住" + cfg.Button + "绘制，松开执行。按住 Ctrl 可跳过。"
                : kind == "快捷键" ? "按组合键触发操作，应用专属规则优先。"
                : "单击操作即可编辑，红点标记手势终点。"
            );
            if (kind == "手势")
                AddBtn(tools, gallery ? "列表视图" : "手势图库", () =>
                {
                    gallery = !gallery;
                    Go(page);
                });
            if (kind == "片段")
                AddBtn(tools, "动作预览", () => Go("动作预览"));
            if (kind == "手势" || kind == "")
                AddBtn(tools, "手势训练", () => Go("手势训练"));
            if (kind == "文本扩展")
                AddBtn(tools, "常规设置", () => Go("常规设置"));
            AddBtn(
                tools,
                "＋   新建操作",
                () =>
                    Edit(
                        null,
                        new Rule
                        {
                            Profile = cfg.Profile,
                            Kind = kind == "" ? "手势" : kind,
                            Action = kind == "文本扩展" ? "输入文字" : "按键",
                        }
                    ),
                true
            );
            var panel = Put(filters, Cols(-1, 12, 133, 82));
            var box = searchBox = Cell(panel, 0, Field(search));
            box.PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == System.Windows.Input.Key.Escape)
                {
                    box.Clear();
                    args.Handled = true;
                }
            };
            box.Padding = new Thickness(37, 8, 8, 8);
            var magnify = Cell(panel, 0, Text("\uE721", 14, Muted));
            magnify.FontFamily = new FontFamily("Segoe MDL2 Assets");
            magnify.Margin = new Thickness(13, 0, 0, 0);
            magnify.IsHitTestVisible = false;
            box.ToolTip = "按名称、按键、应用或说明搜索";
            var tip = Cell(panel, 0, Text("搜索名称、按键或应用    Ctrl + K", 13, "#8291AB"));
            tip.Margin = new Thickness(38, 0, 0, 0);
            tip.IsHitTestVisible = false;
            var filter = Cell(
                panel,
                2,
                Select(new[] { "全部范围", "全局", "指定应用", "已停用" }, scope)
            );
            var count = Cell(panel, 3, Text("", 13, Muted));
            count.HorizontalAlignment = HorizontalAlignment.Right;
            Action fill = null;
            fill = () =>
            {
                body.Children.Clear();
                tip.Visibility = search == "" ? Visibility.Visible : Visibility.Hidden;
                var list = cfg
                    .Rules.Where(r =>
                        r.Profile == cfg.Profile
                        && (kind == "" || r.Kind == kind)
                        && (
                            scope == "全部范围"
                            || scope == "已停用" && !r.Enabled
                            || scope == "指定应用" && r.Apps != ""
                            || scope == "全局" && r.Apps == ""
                        )
                        && (
                            r.Name
                            + " "
                            + r.Trigger
                            + " "
                            + r.Display
                            + " "
                            + r.Apps
                            + " "
                            + r.Note
                            + " "
                            + r.Value
                        ).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                    )
                    .ToList();
                count.Text = list.Count + " 条操作";
                if (list.Count == 0)
                {
                    Section(body, "没有匹配的操作", "可以更换筛选条件，或新建一个操作。");
                    return;
                }
                if (kind == "手势" && gallery)
                {
                    ShowGallery(list, fill);
                    return;
                }
                var table = new StackPanel();
                var frame = Put(body, Box(table, White, 0, 12));
                frame.CornerRadius = new CornerRadius(12);
                var title = Put(table, Cols(-1.55, -1.05, -1, 60, 56));
                title.Margin = new Thickness(19, 12, 16, 12);
                string[] titles = { "操作与触发方式", "执行内容", "生效范围", "启用", "" };
                for (int i = 0; i < titles.Length; i++)
                {
                    var text = Cell(title, i, Text(titles[i], 12, Muted, true));
                    if (i == 3)
                        text.HorizontalAlignment = HorizontalAlignment.Center;
                }
                foreach (var r in list)
                {
                    var g = Cols(-1.55, -1.05, -1, 60, 56);
                    var card = Put(
                        table,
                        new Border
                        {
                            Child = g,
                            Background = Brushes.White,
                            BorderBrush = Color("#EEEEF5"),
                            BorderThickness = new Thickness(0, 1, 0, 0),
                            Padding = new Thickness(18, 10, 15, 10),
                            CornerRadius = new CornerRadius(0, 0, 10, 10),
                            Cursor = System.Windows.Input.Cursors.Hand,
                        }
                    );
                    card.MouseEnter += (a, b) => card.Background = Color("#F8F7FF");
                    card.MouseLeave += (a, b) => card.Background = Brushes.White;
                    var head = Cell(g, 0, Cols(45, -1));
                    bool gesture = r.Kind == "手势";
                    var thumb = Cell(
                        head,
                        0,
                        new Border
                        {
                            Width = 39,
                            Height = 39,
                            HorizontalAlignment = HorizontalAlignment.Left,
                            CornerRadius = new CornerRadius(10),
                            Background = Color(
                                gesture ? "#F0EEFF"
                                : r.Kind == "快捷键" ? "#E6F6F2"
                                : "#FFF0E7"
                            ),
                        }
                    );
                    if (gesture)
                        thumb.Child = Shape.Draw(r.Trigger, 32);
                    else
                    {
                        var ico = Text(
                            r.Kind == "快捷键" ? "\uE765"
                                : r.Kind == "片段" ? "\uE8FD"
                                : "\uE8D2",
                            17,
                            r.Kind == "快捷键" ? "#148B78" : "#C46625"
                        );
                        ico.FontFamily = new FontFamily("Segoe MDL2 Assets");
                        ico.HorizontalAlignment = HorizontalAlignment.Center;
                        thumb.Child = ico;
                    }
                    var txt = Cell(
                        head,
                        1,
                        new StackPanel
                        {
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(6, 0, 8, 0),
                        }
                    );
                    LineText(txt, r.Name, 14, Ink, true);
                    LineText(
                        txt,
                        gesture
                                ? "鼠标手势"
                                    + (
                                        r.Examples.Count > 0
                                            ? "  ·  " + (1 + r.Examples.Count) + " 个样本"
                                            : ""
                                    )
                            : r.Kind == "片段" ? "动作片段"
                            : r.Display,
                        12,
                        Muted,
                        false
                    );
                    var value =
                        r.Action == "步骤" ? Steps.Parse(r.Value).Count + " 个步骤"
                        : r.Action == "启动程序" ? Path.GetFileName(r.Value)
                        : r.Value.Replace("\n", " ").Replace("\r", "");
                    var act = Cell(
                        g,
                        1,
                        new StackPanel
                        {
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 0, 12, 0),
                        }
                    );
                    if (r.Action == "按键")
                    {
                        var keycaps = Put(act, new WrapPanel());
                        foreach (var key in value.Split('+'))
                        {
                            var keyLabel = Text(key, 12, "#484960", true);
                            keyLabel.FontFamily = new FontFamily("Segoe UI");
                            var cap = Put(keycaps, Box(keyLabel, "#F9F9FC", 0, 0));
                            cap.CornerRadius = new CornerRadius(5);
                            cap.Margin = new Thickness(0, 1, 4, 1);
                            cap.Padding = new Thickness(6, 3, 6, 3);
                        }
                    }
                    else
                        LineText(act, value, 13, Ink, false);
                    var range = Cell(
                        g,
                        2,
                        new StackPanel
                        {
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(0, 0, 6, 0),
                        }
                    );
                    LineText(
                        range,
                        r.Apps == "" ? "全局" : r.Apps,
                        13,
                        r.Apps == "" ? Muted : Blue,
                        false
                    );
                    var check = Cell(
                        g,
                        3,
                        new CheckBox
                        {
                            Style = (Style)win.FindResource("Switch"),
                            IsChecked = r.Enabled,
                            ToolTip = "启用或停用",
                        }
                    );
                    check.Click += (a, e) =>
                    {
                        if (SetEnabled(r, check))
                        {
                            if (scope == "已停用")
                                fill();
                            else
                                head.Opacity = r.Enabled ? 1 : .5;
                        }
                    };
                    if (!r.Enabled)
                        head.Opacity = .5;
                    var edit = Cell(g, 4, Btn("\uE70F", () => Edit(r, r.Clone())));
                    edit.FontFamily = new FontFamily("Segoe MDL2 Assets");
                    edit.ToolTip = "编辑操作";
                    edit.Padding = new Thickness(8);
                    edit.Foreground = Color(Muted);
                    edit.Background = edit.BorderBrush = Brushes.Transparent;
                    card.MouseLeftButtonUp += (a, e) =>
                    {
                        if (!check.IsMouseOver && !edit.IsMouseOver)
                            Edit(r, r.Clone());
                    };
                }
            };
            box.TextChanged += (a, b) =>
            {
                search = box.Text;
                fill();
            };
            filter.SelectionChanged += (a, b) =>
            {
                scope = (string)filter.SelectedItem;
                fill();
            };
            fill();
        }

        void Groups()
        {
            Caption("忽略优先于专属规则。拖动「选取窗口」到目标程序，再松开鼠标。");
            ScopePanel();
            foreach (
                var group in cfg
                    .Rules.Where(x => x.Profile == cfg.Profile && x.Apps != "")
                    .GroupBy(x => x.Apps)
            )
            {
                var c = Section(
                    body,
                    group.Count() + " 个应用专属操作",
                    String.Join("、", group.Select(z => z.Name))
                );
                var field = Put(c, Field(group.Key));
                var save = Put(c, Btn("更新这组应用", () =>
                    {
                        if (field.Text.Trim() == "")
                            throw new Exception("请填写进程名称");
                        var batch = group.ToList();
                        foreach (var x in batch)
                        {
                            var draft = x.Clone();
                            draft.Apps = field.Text.Trim();
                            var collision = Ruleset.Conflict(cfg.Rules.Except(batch), draft, null);
                            if (collision != null)
                                throw new Exception(
                                    "与「" + collision.Name + "」触发方式重复，未改动应用组。"
                                );
                        }
                        foreach (var x in batch)
                            x.Apps = field.Text.Trim();
                        Save();
                        Go(page);
                    }));
                save.HorizontalAlignment = HorizontalAlignment.Left;
                save.Margin = new Thickness(0, 12, 0, 0);
            }
        }

        string PickExe()
        {
            var d = new OpenFileDialog { Filter = "应用程序|*.exe" };
            return d.ShowDialog() == true ? d.FileName : null;
        }

        void Options()
        {
            Caption("调整输入方式、轨迹和启动行为。");
            var p = Section(body, "输入与轨迹", "按住不移动超过等待时间后，将恢复原本的鼠标拖动。");
            var grid = Put(p, Cols(-1, -1, -1, -1));
            Func<int, string, StackPanel> col = (i, s) =>
            {
                var a = Cell(grid, i, new StackPanel { Margin = new Thickness(0, 0, 12, 0) });
                Label(a, s);
                return a;
            };
            var btn = Put(col(0, "触发键"), Select(new[] { "右键", "中键" }, cfg.Button));
            var dist = Put(col(1, "最短距离 · px"), Field(cfg.Distance.ToString()));
            var hold = Put(col(2, "等待 · ms"), Field(cfg.Hold.ToString()));
            var width = Put(col(3, "线宽 · px"), Field(cfg.Width.ToString()));
            var colors = Put(p, Row());
            colors.Margin = new Thickness(0, 16, 0, 0);
            var color = Put(colors, Field(cfg.Color, 112));
            foreach (
                string hex in new[]
                {
                    "#266BFF",
                    "#7348E5",
                    "#008F79",
                    "#EF6C36",
                    "#DA3D67",
                    "#131B2C",
                }
            )
            {
                var b = AddBtn(colors, "", () => color.Text = hex);
                b.Width = b.Height = 30;
                b.Padding = new Thickness(0);
                b.Background = Color(hex);
                b.ToolTip = hex;
            }
            var trailOn = Check(p, "显示手势轨迹", cfg.Trail);
            var hint = Check(p, "显示匹配提示", cfg.Hint);
            var sound = Check(p, "执行时播放系统提示音", cfg.Sound);
            var q = Section(
                body,
                "运行方式",
                "文本扩展仅匹配分号开头的英文缩写。不要在密码框中使用。"
            );
            var exp = Check(q, "启用文本扩展", cfg.Expansion);
            var close = Check(q, "关闭窗口时最小化到托盘", cfg.CloseToTray);
            string startup = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "InputNew.lnk"
            );
            bool exists = File.Exists(startup);
            var auto = Check(q, "登录 Windows 后运行（在启动文件夹创建快捷方式）", exists);
            AddBtn(
                tools,
                "保存设置",
                () =>
                {
                    int d,
                        h,
                        w;
                    if (
                        !int.TryParse(dist.Text, out d)
                        || d < 3
                        || d > 100
                        || !int.TryParse(hold.Text, out h)
                        || h < 100
                        || h > 3000
                        || !int.TryParse(width.Text, out w)
                        || w < 1
                        || w > 16
                    )
                        throw new Exception("距离 3–100，等待 100–3000，线宽 1–16。");
                    if (
                        !System.Text.RegularExpressions.Regex.IsMatch(
                            color.Text,
                            "^#[0-9a-fA-F]{6}$"
                        )
                    )
                        throw new Exception("颜色格式为 #RRGGBB");
                    if (auto.IsChecked != exists && !test)
                    {
                        dynamic shell = Activator.CreateInstance(
                            Type.GetTypeFromProgID("WScript.Shell")
                        );
                        dynamic link = shell.CreateShortcut(startup);
                        string exe = Assembly.GetExecutingAssembly().Location;
                        if (
                            File.Exists(startup)
                            && !String.Equals(
                                (string)link.TargetPath,
                                exe,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                            throw new Exception("存在同名启动项，请先核对。");
                        if (auto.IsChecked == true)
                        {
                            link.TargetPath = exe;
                            link.Arguments = "--tray";
                            link.WorkingDirectory = Settings.Root;
                            link.Save();
                        }
                        else if (File.Exists(startup))
                            File.Delete(startup);
                        exists = auto.IsChecked == true;
                    }
                    cfg.Distance = d;
                    cfg.Hold = h;
                    cfg.Width = w;
                    cfg.Color = color.Text;
                    cfg.Button = (string)btn.SelectedItem;
                    cfg.Trail = trailOn.IsChecked == true;
                    cfg.Hint = hint.IsChecked == true;
                    cfg.Sound = sound.IsChecked == true;
                    cfg.Expansion = exp.IsChecked == true;
                    cfg.CloseToTray = close.IsChecked == true;
                    Save();
                },
                true
            );
            var z = Section(body, "新建方案", "复制当前方案的操作，之后可以独立编辑。");
            var row = Put(z, Row());
            var newName = Put(row, Field("", 240));
            AddBtn(row, "复制方案", () =>
            {
                string n = newName.Text.Trim();
                if (n == "" || n == cfg.Profile || cfg.Rules.Any(x => x.Profile == n))
                    throw new Exception("请输入不同的方案名称。");
                foreach (var x in cfg.Rules.Where(x => x.Profile == cfg.Profile).ToList())
                {
                    var r = x.Clone();
                    r.Profile = n;
                    cfg.Rules.Add(r);
                }
                cfg.Profile = n;
                Save();
                Go("全部操作");
            });
        }

        void Files()
        {
            Caption("配置和宏保存在本机，导出文件包含已保存的全部方案。");
            var p = Section(body, "本地配置", Settings.FileName);
            var row = Put(p, Row());
            AddBtn(
                row,
                "导出配置",
                () =>
                {
                    var d = new SaveFileDialog
                    {
                        Filter = "InputNew XML|*.xml",
                        FileName = "InputNew-" + DateTime.Now.ToString("yyyyMMdd-HHmm"),
                        InitialDirectory = Path.GetDirectoryName(Settings.FileName),
                    };
                    if (d.ShowDialog() == true)
                        cfg.Save(d.FileName);
                },
                true
            );
            AddBtn(row, "导入配置", () =>
            {
                var d = new OpenFileDialog
                {
                    Filter = "InputNew XML|*.xml",
                    InitialDirectory = Path.GetDirectoryName(Settings.FileName),
                };
                if (d.ShowDialog() == true)
                    Replace(Settings.Read(d.FileName));
            });
            AddBtn(row, "恢复上次保存", () => Replace(Settings.Read(Settings.FileName + ".bak")));
            AddBtn(row, "恢复默认", () => Replace(Settings.Defaults()));
            Section(
                body,
                "导入之前",
                "请只导入可信的文件。操作可能会模拟键鼠输入或启动程序。每次保存自动保留上一份配置 settings.xml.bak。"
            );
        }

        void Replace(Settings other)
        {
            if (
                MessageBox.Show(
                    "将用 "
                        + other.Rules.Count
                        + " 条操作替换所有方案。导入后将暂停，请检查操作后再恢复。",
                    "替换配置",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Warning
                ) != MessageBoxResult.OK
            )
                return;
            engine.Stop();
            engine.Paused = true;
            ShowState();
            other.ReviewPending = true;
            cfg = engine.Config = other;
            Save();
            Go("动作预览");
        }

        void Help()
        {
            Section(
                body,
                "快速创建与应用范围",
                "Ctrl + N 新建操作。把「选取窗口」拖到目标程序并松开即可填写进程名。只想启用该程序的专属操作时，在应用范围中选择「仅专属」。右键托盘图标可切换方案。"
            );
            Caption("InputNew  1.3   ·   Windows x64    /    独立开发    /    离线运行");
            Section(
                body,
                "开始使用",
                "请先退出其他手势工具。在记事本中按住"
                    + cfg.Button
                    + "向右上画，松开可最大化或还原。向上复制，向下粘贴，左右分别后退和前进。C 形居中，左上角起顺时针画方框显示桌面。按 Ctrl 可以绕过本次手势。"
            );
            Section(
                body,
                "暂停和停止",
                "Ctrl + Alt + Shift + F8  暂停或恢复引擎\nCtrl + Alt + Shift + F9  停止正在执行的动作\nF8  结束宏录制。双击托盘图标打开主界面，右击可彻底退出。"
            );
            Section(
                body,
                "步骤语法",
                "每行一个操作。示例：\nkey Ctrl+A\nwait 200\ntext 今天是 {date}，现在 {time}\nwindow 最大化或还原\n\nleft 300 420  表示单击屏幕坐标。其他指令有 right、middle、move、wheel。只在可信窗口测试宏。"
            );
            Section(
                body,
                "范围与限制",
                "手势取起笔窗口，快捷键与扩展取前台窗口。相同触发方式优先使用指定应用规则，同优先级按列表顺序匹配。按整条笔划的方向相似度匹配，非原产品脚本或插件运行环境。配置为明文，请勿保存密码。"
            );
            AddBtn(tools, "退出程序", Exit);
        }
    }
}
