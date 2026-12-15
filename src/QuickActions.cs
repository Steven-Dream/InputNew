using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace InputNew
{
    partial class Desktop
    {
        string[] Profiles()
        {
            return cfg
                .Rules.Select(r => r.Profile)
                .Concat(new[] { "默认", cfg.Profile })
                .Distinct()
                .ToArray();
        }

        void ChangeProfile(string name)
        {
            if (name == cfg.Profile)
                return;
            if (engine.Busy || engine.Recording || engine.Editing)
            {
                RefreshProfiles();
                Report("请先完成当前操作再切换方案");
                return;
            }
            engine.Stop();
            cfg.Profile = name;
            Save();
            Go("全部操作");
            Report("当前方案  ·  " + name);
        }

        void FillProfiles(Forms.ToolStripMenuItem parent)
        {
            while (parent.DropDownItems.Count > 0)
            {
                var previous = parent.DropDownItems[0];
                parent.DropDownItems.RemoveAt(0);
                previous.Dispose();
            }
            foreach (string name in Profiles())
            {
                var option = new Forms.ToolStripMenuItem(name.Replace("&", "&&"))
                {
                    Checked = name == cfg.Profile,
                };
                option.Click += (s, e) => ChangeProfile(name);
                parent.DropDownItems.Add(option);
            }
        }

        // Capture only while the user holds the picker. No window titles or paths are stored.
        static string UnderCursor()
        {
            var position = Forms.Cursor.Position;
            IntPtr h = Native.GetAncestor(
                Native.WindowFromPoint(new Native.XY { x = position.X, y = position.Y }),
                2
            );
            if (!Native.Safe(h))
                return "";
            var name = Native.App(h);
            if (name == "inputnew" || name.IndexOfAny(new[] { ',', '，', ';', '\n' }) >= 0)
                return "";
            return name;
        }

        Button PickTarget(TextBox field, bool append)
        {
            var button = Btn("选取窗口", () => Report("按住「选取窗口」，拖到另一个窗口后松开。"));
            button.ToolTip = "按住左键拖到目标窗口，松开选择；Esc 取消";
            button.Padding = new Thickness(6, 6, 6, 6);
            button.Foreground = Color(Blue);
            button.Cursor = Cursors.Cross;
            string saved = null;
            Action cancel = () =>
            {
                if (saved == null)
                    return;
                field.Text = saved;
                saved = null;
                button.Content = "选取窗口";
                button.ReleaseMouseCapture();
            };
            button.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                button.Focus();
                if (!button.CaptureMouse())
                    return;
                saved = field.Text;
                button.Content = "拖到窗口";
            };
            button.PreviewMouseMove += (s, e) =>
            {
                if (saved == null)
                    return;
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    cancel();
                    return;
                }
                string name = UnderCursor();
                string value =
                    name == "" ? saved
                    : append ? Settings.AppendApp(saved, name)
                    : name;
                if (value != field.Text)
                    field.Text = value;
            };
            button.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (saved == null)
                    return;
                e.Handled = true;
                var name = UnderCursor();
                string before = saved;
                saved = null;
                button.ReleaseMouseCapture();
                button.Content = "选取窗口";
                field.Text =
                    name == "" ? before
                    : append ? Settings.AppendApp(before, name)
                    : name;
                Report(name == "" ? "未选中其他应用，已保留原值" : "已选取 " + name);
            };
            button.LostMouseCapture += (s, e) => cancel();
            button.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && saved != null)
                {
                    e.Handled = true;
                    cancel();
                }
            };
            return button;
        }

        void ScopePanel()
        {
            var panel = Section(
                body,
                "应用策略",
                "使用进程名匹配。多个应用用逗号分隔，未列出的应用沿用默认行为。"
            );
            Func<string, string, string, TextBox> addField = (title, help, initial) =>
            {
                var g = Put(panel, Cols(96, -1, 8, 96, 8, 96));
                g.Margin = new Thickness(0, 13, 0, 4);
                Cell(g, 0, Text(title, 14, Ink, true));
                var text = Cell(g, 1, Field(initial));
                Cell(g, 3, PickTarget(text, true));
                Cell(g, 5, Btn("选择文件", () =>
                    {
                        var f = PickExe();
                        if (f != null)
                            text.Text = Settings.AppendApp(
                                text.Text,
                                System.IO.Path.GetFileNameWithoutExtension(f)
                            );
                    })).Padding = new Thickness(6);
                Put(panel, Text(help, 12, Muted)).Margin = new Thickness(96, 0, 0, 0);
                return text;
            };
            var ignore = addField(
                "忽略应用",
                "保留原有键鼠行为，关闭该应用的手势、快捷键和文本扩展。",
                cfg.Ignore
            );
            var only = addField(
                "仅专属",
                "只响应明确绑定到该应用的规则，不使用全局规则。",
                cfg.ExclusiveApps
            );
            var controls = Put(panel, Row());
            controls.Margin = new Thickness(0, 18, 0, 0);
            AddBtn(
                controls,
                "保存策略",
                () =>
                {
                    cfg.Ignore = ignore.Text.Trim();
                    cfg.ExclusiveApps = only.Text.Trim();
                    Save();
                    Go(page);
                },
                true
            );
            AddBtn(controls, "撤销编辑", () =>
            {
                ignore.Text = cfg.Ignore;
                only.Text = cfg.ExclusiveApps;
            });
            var preview = Section(
                body,
                "检查生效范围",
                "选择程序或填写进程名，查看当前方案中已保存的规则。这里只检查，不执行。"
            );
            var line = Put(preview, Cols(-1, 8, 96, 10, 112));
            line.Margin = new Thickness(0, 8, 0, 10);
            var probe = Cell(line, 0, Field("explorer"));
            Cell(line, 2, PickTarget(probe, false));
            Cell(line, 4, Btn("添加专属操作", () =>
                {
                    string name = Settings.Normalize(probe.Text);
                    if (
                        name == ""
                        || name.IndexOfAny(new[] { ',', '，', ';' }) >= 0
                        || Settings.Contains(cfg.Ignore, name)
                    )
                        throw new Exception("先选择未忽略的应用。");
                    Edit(null, new Rule { Profile = cfg.Profile, Apps = name });
                })).Padding = new Thickness(6);
            var summary = Put(preview, Text("", 13, Blue, true));
            Action show = () =>
            {
                var app = Settings.Normalize(probe.Text);
                if (app == "")
                {
                    summary.Text = "请输入应用进程名";
                    return;
                }
                if (Settings.Contains(cfg.Ignore, app))
                {
                    summary.Text = "已忽略   ·   此应用不响应规则";
                    return;
                }
                int gestures = cfg.Eligible("手势", app).Select(x => x.Trigger).Distinct().Count();
                int hotkeys = cfg.Eligible("快捷键", app).Select(x => x.Trigger).Distinct().Count();
                int expansions = cfg.Expansion
                    ? cfg.Eligible("文本扩展", app).Select(x => x.Trigger).Distinct().Count()
                    : 0;
                summary.Text =
                    (Settings.Contains(cfg.ExclusiveApps, app) ? "仅专属" : "专属优先，全局补充")
                    + "    ·    "
                    + gestures
                    + " 个手势    "
                    + hotkeys
                    + " 个快捷键    "
                    + expansions
                    + " 个文本扩展";
            };
            probe.TextChanged += (s, e) => show();
            show();
        }

        static Rule QuickRule(string template, string active)
        {
            var r = new Rule { Profile = active };
            switch (template)
            {
                case "鼠标手势":
                    break;
                case "快捷键":
                    r.Kind = "快捷键";
                    break;
                case "文本扩展":
                    r.Kind = "文本扩展";
                    r.Action = "输入文字";
                    break;
                case "新建标签页":
                    r.Name = template;
                    r.Value = "Ctrl+T";
                    break;
                case "恢复标签页":
                    r.Name = template;
                    r.Value = "Ctrl+Shift+T";
                    break;
                case "窗口置顶":
                    r.Name = template;
                    r.Action = "窗口";
                    r.Value = "置顶切换";
                    break;
                case "左半屏":
                case "右半屏":
                    r.Name = template;
                    r.Action = "窗口";
                    r.Value = template;
                    break;
                case "截图":
                    r.Name = template;
                    r.Value = "Win+Shift+S";
                    break;
                default:
                    throw new ArgumentException("未知模板");
            }
            return r;
        }

        void QuickCreate()
        {
            if (engine.Editing || engine.Recording || engine.Busy)
            {
                Report("请先完成当前操作");
                return;
            }
            var dialog = new Window
            {
                Owner = win,
                Title = "快速创建",
                Width = 570,
                SizeToContent = SizeToContent.Height,
                MaxHeight = SystemParameters.WorkArea.Height - 24,
                ResizeMode = ResizeMode.NoResize,
                Background = Color("#FAFAFD"),
                FontFamily = win.FontFamily,
                FontSize = 14,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Resources = win.Resources,
            };
            var root = new StackPanel { Margin = new Thickness(24) };
            dialog.Content = new ScrollViewer
            {
                Content = root,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            string choice = null;
            Action<string> choose = value =>
            {
                choice = value;
                dialog.Close();
            };
            Put(root, Text("快速创建", 23, Ink, true));
            Put(root, Text("当前方案   /   " + cfg.Profile, 13, Muted)).Margin = new Thickness(
                0,
                5,
                0,
                16
            );
            string[] names = { "鼠标手势", "快捷键", "文本扩展", "应用范围" };
            string[] details =
            {
                "画一笔，绑定动作",
                "按组合键执行",
                "用缩写插入文字",
                "忽略或限定应用",
            };
            int[] items = { 1, 2, 3, 6 };
            var cards = Put(
                root,
                new System.Windows.Controls.Primitives.UniformGrid
                {
                    Columns = 2,
                    Margin = new Thickness(-5, 0, -5, 0),
                }
            );
            for (int i = 0; i < names.Length; i++)
            {
                string title = names[i];
                var b = Put(cards, Btn("", () => choose(title)));
                b.Margin = new Thickness(5);
                b.Padding = new Thickness(14, 15, 14, 15);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                var cell = Cols(40, -1);
                var ico = Cell(cell, 0, Text(icons[items[i]], 21, Blue));
                ico.FontFamily = new FontFamily("Segoe MDL2 Assets");
                var labels = Cell(cell, 1, new StackPanel());
                Put(labels, Text(title, 15, Ink, true));
                Put(labels, Text(details[i], 12, Muted)).Margin = new Thickness(0, 4, 0, 0);
                b.Content = cell;
            }
            Label(root, "常用动作   ·   选择后再设置触发方式");
            var templates = Put(
                root,
                new System.Windows.Controls.Primitives.UniformGrid
                {
                    Columns = 3,
                    Margin = new Thickness(-4, 0, -4, 0),
                }
            );
            foreach (
                string name in new[]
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
                var b = Put(templates, Btn(name, () => choose(name)));
                b.Margin = new Thickness(4);
                b.Foreground = Color(Blue);
            }
            var cancel = Put(root, Btn("取消", () => dialog.Close()));
            cancel.IsCancel = true;
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Margin = new Thickness(0, 12, 0, 0);
            engine.Stop();
            engine.Editing = true;
            try
            {
                if (test)
                {
                    dialog.Show();
                    dialog.UpdateLayout();
                    CaptureWindow(dialog, "quick");
                    dialog.Close();
                }
                else
                    dialog.ShowDialog();
            }
            finally
            {
                engine.Editing = false;
            }
            if (choice == "应用范围")
                Go(choice);
            else if (choice != null)
                Edit(null, QuickRule(choice, cfg.Profile));
        }
    }
}
