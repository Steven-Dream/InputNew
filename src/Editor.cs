using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace InputNew
{
    partial class Desktop
    {
        TextBlock recText;
        Window recWindow;

        void Recorder()
        {
            Caption("录制鼠标点击、直线拖动、滚轮、快捷键和间隔，保存为可编辑的步骤。");
            var p = Section(
                body,
                "开始之前",
                "点击开始后有 3 秒切换窗口。录制期间会显示置顶提示，按 F8 结束。最长录制 2 分钟。"
            );
            Put(
                p,
                Text(
                    "只保留拖动起止点和时长，不记录普通文字或窗口内容。请避开密码输入与敏感操作。录制的坐标基于当前屏幕，回放前请确认窗口位置。",
                    14,
                    Muted
                )
            ).Margin = new Thickness(0, 8, 0, 18);
            var row = Put(p, Row());
            AddBtn(row, "●   开始录制", StartRecording, true);
            AddBtn(row, "手动编写步骤", () =>
                Edit(
                    null,
                    new Rule
                    {
                        Profile = cfg.Profile,
                        Kind = "片段",
                        Action = "步骤",
                        Value = "key Ctrl+A\r\nwait 200\r\nkey Ctrl+C",
                    }
                )
            );
            var q = Section(body, "已保存的宏", "打开编辑器可以修改步骤或绑定手势与快捷键。");
            foreach (var x in cfg.Rules.Where(x => x.Profile == cfg.Profile && x.Action == "步骤"))
            {
                var b = Put(
                    q,
                    Btn(x.Name + "   ·   " + Steps.Parse(x.Value).Count + " 步", () =>
                        Edit(x, x.Clone())
                    )
                );
                b.Margin = new Thickness(0, 6, 0, 0);
            }
        }

        async void StartRecording()
        {
            if (engine.Busy || engine.Recording || recWindow != null || test)
                return;
            if (engine.Paused)
            {
                Report("引擎暂停中，请先恢复再开始录制");
                return;
            }
            engine.Stop();
            engine.Editing = true;
            recText = Text("3 秒后开始录制", 14, Red, true);
            var row = Row();
            Put(row, recText);
            var stop = AddBtn(row, "停止  F8", () =>
            {
                if (engine.Recording)
                    engine.Stop();
                else
                    EndRecording();
            });
            stop.Padding = new Thickness(9, 5, 9, 5);
            var bar = new Window
            {
                Title = "InputNew 录制",
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = Box(row, White, 12, 0),
                ShowActivated = false,
                Left = SystemParameters.WorkArea.Right - 310,
                Top = SystemParameters.WorkArea.Top + 18,
            };
            recWindow = bar;
            bar.Closing += (a, b) =>
            {
                if (recWindow != null && !exiting)
                {
                    b.Cancel = true;
                    bar.Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            if (engine.Recording)
                                engine.Stop();
                            else
                                EndRecording();
                        })
                    );
                }
            };
            engine.Macro.Clear();
            win.Hide();
            bar.Show();
            engine.RecordBar = new WindowInteropHelper(bar).Handle;
            for (int i = 3; i > 0; i--)
            {
                if (recWindow != bar)
                    return;
                recText.Text = i + " 秒后开始录制";
                await Task.Delay(1000);
            }
            if (recWindow != bar)
                return;
            recText.Text = "录制中  ·  0 条步骤";
            engine.Record();
        }

        void EndRecording()
        {
            if (recWindow == null)
                return;
            var bar = recWindow;
            recWindow = null;
            engine.RecordBar = IntPtr.Zero;
            bar.Close();
            recText = null;
            engine.Editing = false;
            Open();
            if (engine.Macro.Count > 0)
                Edit(
                    null,
                    new Rule
                    {
                        Kind = "片段",
                        Action = "步骤",
                        Profile = cfg.Profile,
                        Name = "录制 " + DateTime.Now.ToString("HH:mm:ss"),
                        Value = String.Join("\r\n", engine.Macro),
                    }
                );
            else
                Report("没有录到可保存的步骤");
        }

        void Edit(Rule original, Rule r)
        {
            engine.Stop();
            engine.Editing = true;
            var dialog = new Window
            {
                Owner = win,
                Title = original == null ? "新建操作" : "编辑操作",
                Width = 620,
                Height = Math.Min(800, SystemParameters.WorkArea.Height - 20),
                MinWidth = 510,
                MinHeight = 480,
                Background = Color("#F5F7FB"),
                FontFamily = win.FontFamily,
                FontSize = 14,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
            };
            dialog.Resources = win.Resources;
            var main = new DockPanel { Margin = new Thickness(24, 16, 24, 18) };
            dialog.Content = main;
            var buttons = Put(main, new DockPanel { Margin = new Thickness(0, 14, 0, 0) });
            DockPanel.SetDock(buttons, Dock.Bottom);
            var left = Put(buttons, Row());
            var right = Put(buttons, Row());
            right.HorizontalAlignment = HorizontalAlignment.Right;
            var panel = new StackPanel();
            Put(
                main,
                new ScrollViewer
                {
                    Content = panel,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Padding = new Thickness(0, 0, 10, 0),
                }
            );
            Put(panel, Text(dialog.Title, 23, Ink, true));
            var grid = Put(panel, Cols(-1, 14, 140));
            var a1 = Cell(grid, 0, new StackPanel());
            var a2 = Cell(grid, 2, new StackPanel());
            Label(a1, "名称");
            var name = Put(a1, Field(r.Name));
            Label(a2, "触发方式");
            var kind = Put(a2, Select(new[] { "手势", "快捷键", "文本扩展", "片段" }, r.Kind));
            var hot = Put(panel, new StackPanel());
            var triggerLabel = Label(hot, "触发键");
            var trigger = Put(hot, Field(r.Trigger));
            var desc = Put(hot, Text("", 12, Muted));
            desc.Margin = new Thickness(0, 6, 0, 6);
            var draw = Put(hot, new StackPanel());
            string initial = r.Kind == "手势" ? r.Trigger : "";
            string captured = initial;
            var sketch = Put(draw, Cols(110, 12, -1));
            var holder = Cell(sketch, 0, new StackPanel());
            var pane = Cell(sketch, 2, new StackPanel());
            var preview = Text("", 12, Muted);
            Action updateShape = () =>
            {
                holder.Children.Clear();
                if (captured != "")
                    Put(holder, Shape.Draw(captured, 76));
                else
                    Put(holder, Text("等待绘制", 13, Muted)).Margin = new Thickness(0, 28, 0, 0);
                preview.Text =
                    captured == "" ? "请先画一笔"
                    : captured == initial ? "当前手势"
                    : "已重新绘制";
                preview.HorizontalAlignment = HorizontalAlignment.Center;
                Put(holder, preview);
                trigger.Text = captured;
            };
            var drawPad = Pad(
                pane,
                d => { },
                114,
                pts =>
                {
                    if (!Matcher.Travelled(pts, cfg.Distance))
                        return;
                    captured = Shape.Encode(pts);
                    updateShape();
                }
            );
            var brushTools = Put(draw, Row());
            brushTools.HorizontalAlignment = HorizontalAlignment.Right;
            var reuse = Put(brushTools, Btn("复用已有轨迹", () => { }));
            reuse.FontSize = 12;
            reuse.Margin = new Thickness(0, 6, 8, 0);
            reuse.Padding = new Thickness(9, 4, 9, 4);
            reuse.Click += (sender, args) =>
            {
                var list = new ContextMenu
                {
                    PlacementTarget = reuse,
                    Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                    MaxHeight = 300,
                };
                foreach (
                    var preset in cfg.Rules.Where(x =>
                        x.Kind == "手势" && x.Profile == cfg.Profile && x != original
                    )
                )
                {
                    var item = new MenuItem
                    {
                        Header =
                            preset.Name + "   ·   " + (preset.Apps == "" ? "全局" : preset.Apps),
                        Icon = Shape.Draw(preset.Trigger, 23),
                    };
                    item.Click += (a, b) =>
                    {
                        captured = preset.Trigger;
                        drawPad.Children.Clear();
                        updateShape();
                        preview.Text = "已复用轨迹";
                    };
                    list.Items.Add(item);
                }
                if (list.Items.Count == 0)
                    list.Items.Add(
                        new MenuItem { Header = "当前方案没有其他手势", IsEnabled = false }
                    );
                list.IsOpen = true;
            };
            var reset = Put(brushTools, Btn("恢复原手势", () =>
                {
                    drawPad.Children.Clear();
                    captured = initial;
                    updateShape();
                }));
            reset.HorizontalAlignment = HorizontalAlignment.Right;
            reset.Padding = new Thickness(9, 4, 9, 4);
            reset.FontSize = 12;
            reset.Margin = new Thickness(0, 6, 0, 0);
            reset.Visibility = initial == "" ? Visibility.Collapsed : Visibility.Visible;
            if (r.Kind == "手势")
                updateShape();
            Action<TextBox> capture = box =>
            {
                box.PreviewKeyDown += (o, e) =>
                {
                    if (
                        (box == trigger && (string)kind.SelectedItem != "快捷键")
                        || e.Key == Key.Tab
                        || e.Key == Key.Escape
                    )
                        return;
                    e.Handled = true;
                    int v = KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key);
                    if (v > 0 && Chord.Modifier(v) == 0)
                        box.Text = Chord.Format(v, Native.Mods());
                };
            };
            capture(trigger);
            Label(panel, "执行动作");
            var action = Put(
                panel,
                Select(new[] { "按键", "窗口", "输入文字", "启动程序", "步骤" }, r.Action)
            );
            var dynamicArea = Put(panel, new StackPanel { Margin = new Thickness(0, 8, 0, 0) });
            Func<string> read = () => r.Value;
            Action change = () =>
            {
                dynamicArea.Children.Clear();
                string type = (string)action.SelectedItem;
                string val = type == r.Action ? r.Value : "";
                if (type == "窗口")
                {
                    var list = Put(
                        dynamicArea,
                        Select(Steps.Windows, val == "" ? Steps.Windows[0] : val)
                    );
                    read = () => list.SelectedItem.ToString();
                }
                else
                {
                    var value = Put(dynamicArea, Field(val));
                    read = () => value.Text;
                    if (type == "步骤" || type == "输入文字")
                    {
                        value.Height = type == "步骤" ? 125 : 80;
                        value.AcceptsReturn = true;
                        value.VerticalContentAlignment = VerticalAlignment.Top;
                        value.TextWrapping = TextWrapping.Wrap;
                        value.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    }
                    if (type == "启动程序")
                    {
                        var browse = Put(dynamicArea, Btn("选择 .exe 文件", () =>
                            {
                                string f = PickExe();
                                if (f != null)
                                    value.Text = f;
                            }));
                        browse.HorizontalAlignment = HorizontalAlignment.Left;
                        browse.Margin = new Thickness(0, 6, 0, 0);
                    }
                    if (type == "按键")
                        capture(value);
                    if (type == "步骤")
                    {
                        var line = Put(dynamicArea, Cols(112, 8, -1, 8, 86));
                        line.Margin = new Thickness(0, 7, 0, 0);
                        var op = Cell(
                            line,
                            0,
                            Select(
                                new[]
                                {
                                    "key",
                                    "wait",
                                    "text",
                                    "window",
                                    "left",
                                    "right",
                                    "middle",
                                    "move",
                                    "wheel",
                                    "drag",
                                },
                                "key"
                            )
                        );
                        var arg = Cell(line, 2, Field("Ctrl+C"));
                        arg.ToolTip = "按键名、毫秒数、文字、窗口操作、坐标或滚轮格数";
                        op.SelectionChanged += (a, b) =>
                        {
                            var samples = new[]
                            {
                                "Ctrl+C",
                                "200",
                                "{date}",
                                "居中",
                                "500 360",
                                "500 360",
                                "500 360",
                                "500 360",
                                "-1",
                                "300 300 500 300 500",
                            };
                            if (op.SelectedIndex >= 0)
                                arg.Text = samples[op.SelectedIndex];
                        };
                        Cell(line, 4, Btn("＋ 添加", () =>
                            {
                                string item = op.SelectedItem + " " + arg.Text;
                                Steps.Parse(item);
                                value.AppendText(
                                    (
                                        value.Text.Length == 0 || value.Text.EndsWith("\n")
                                            ? ""
                                            : "\r\n"
                                    ) + item
                                );
                                value.ScrollToEnd();
                            }));
                    }
                    string help =
                        type == "步骤"
                            ? "每行一条：key Ctrl+C、wait 200、text 你好、window 左半屏、left 500 360、wheel -1"
                        : type == "输入文字" ? "占位符：{date} 日期、{time} 时间、{newline} 换行"
                        : type == "按键" ? "点击输入框后直接按下目标组合键。"
                        : "只支持本地程序，不附加命令行参数。";
                    Put(dynamicArea, Text(help, 12, Muted)).Margin = new Thickness(0, 6, 0, 0);
                }
            };
            action.SelectionChanged += (a, b) => change();
            change();
            Action mode = () =>
            {
                string k = (string)kind.SelectedItem;
                bool gesture = k == "手势",
                    expansion = k == "文本扩展";
                hot.Visibility = k == "片段" ? Visibility.Collapsed : Visibility.Visible;
                draw.Visibility = gesture ? Visibility.Visible : Visibility.Collapsed;
                trigger.Visibility = gesture ? Visibility.Collapsed : Visibility.Visible;
                triggerLabel.Text =
                    gesture ? "绘制手势"
                    : expansion ? "英文缩写"
                    : "全局快捷键";
                desc.Text =
                    gesture ? "在右侧按住鼠标左键或右键画一笔，红点是终点。"
                    : expansion ? "示例：;date   英文输入法下按空格触发，需在设置中开启。"
                    : "点击输入框，按下组合键，例如 Ctrl + Alt + N。";
                if (expansion)
                    action.SelectedItem = "输入文字";
                action.IsEnabled = !expansion;
            };
            kind.SelectionChanged += (a, b) =>
            {
                trigger.Text = "";
                trigger.Visibility = Visibility.Visible;
                if ((string)kind.SelectedItem == "手势")
                    updateShape();
                mode();
            };
            mode();
            Label(panel, "应用范围  ·  留空为全局，用逗号分隔进程名");
            var appGrid = Put(panel, Cols(-1, 8, 98, 8, 98));
            var apps = Cell(appGrid, 0, Field(r.Apps));
            Cell(appGrid, 2, Btn("选择程序", () =>
                {
                    string f = PickExe();
                    if (f != null)
                        apps.Text = Settings.AppendApp(
                            apps.Text,
                            System.IO.Path.GetFileNameWithoutExtension(f)
                        );
                }));
            Cell(appGrid, 4, PickTarget(apps, true));
            Label(panel, "备注");
            var note = Put(panel, Field(r.Note));
            var enabled = Check(panel, "启用这条操作", r.Enabled);
            if (original != null)
            {
                AddBtn(left, "删除", () =>
                {
                    if (
                        MessageBox.Show(
                            dialog,
                            "确认删除「" + original.Name + "」？",
                            "删除操作",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning
                        ) == MessageBoxResult.Yes
                    )
                    {
                        cfg.Rules.Remove(original);
                        Save();
                        dialog.Close();
                        Go(page);
                    }
                }).Foreground = Color(Red);
                AddBtn(left, original.Kind == "片段" ? "绑定" : "复制", () =>
                {
                    original = null;
                    name.Text += " 副本";
                    if (r.Kind == "片段")
                        kind.SelectedItem = "手势";
                    trigger.Text = "";
                    if ((string)kind.SelectedItem == "手势")
                    {
                        initial = captured = "";
                        drawPad.Children.Clear();
                        updateShape();
                    }
                    dialog.Title = "新建操作";
                    left.Visibility = Visibility.Collapsed;
                });
            }
            AddBtn(right, "预览", () =>
            {
                var sample = new Rule
                {
                    Kind = "片段",
                    Action = (string)action.SelectedItem,
                    Value = read(),
                    Name = "预览",
                };
                var lines = Preview.For(sample);
                MessageBox.Show(
                    dialog,
                    String.Join(
                        "\n",
                        lines
                            .Take(14)
                            .Select(
                                (s, i) =>
                                    (i + 1) + "   " + (s.Length > 90 ? s.Substring(0, 90) + "…" : s)
                            )
                    ) + (lines.Count > 14 ? "\n… 共 " + lines.Count + " 步" : ""),
                    "预览 · 不会执行"
                );
            });
            AddBtn(right, "取消", () => dialog.Close()).IsCancel = true;
            AddBtn(
                right,
                "保存操作",
                () =>
                {
                    r.Name = name.Text.Trim();
                    r.Kind = (string)kind.SelectedItem;
                    r.Action = (string)action.SelectedItem;
                    r.Trigger = trigger.Text.Trim();
                    if (r.Kind == "手势")
                        r.Trigger = r.Trigger.ToUpperInvariant();
                    if (r.Kind != "手势" || original == null || original.Trigger != r.Trigger)
                        r.Examples.Clear();
                    r.Value = read();
                    r.Enabled = enabled.IsChecked == true;
                    r.Note = note.Text;
                    r.Apps = apps.Text.Trim();
                    Settings.Validate(r);
                    var collision = Ruleset.Conflict(cfg.Rules, r, original);
                    if (collision != null)
                        throw new Exception(
                            "与「"
                                + collision.Name
                                + "」在同一范围使用相同触发方式，请修改或停用其中一条。"
                        );
                    if (original == null)
                        cfg.Rules.Add(r);
                    else
                        cfg.Rules[cfg.Rules.IndexOf(original)] = r;
                    Save();
                    dialog.Close();
                    search = "";
                    scope = "全部范围";
                    Go(
                        r.Kind == "片段" ? "动作片段"
                        : r.Kind == "手势" ? "鼠标手势"
                        : r.Kind
                    );
                },
                true
            );
            try
            {
                if (test)
                {
                    dialog.Show();
                    dialog.UpdateLayout();
                    if (r.Trigger == "U")
                        CaptureWindow(dialog, "editor");
                    dialog.Close();
                }
                else
                    dialog.ShowDialog();
            }
            finally
            {
                engine.Editing = false;
            }
        }
    }
}
