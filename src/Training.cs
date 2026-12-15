using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace InputNew
{
    partial class Desktop
    {
        void Practice()
        {
            Caption("按住左键或右键试画，只显示评分，不执行操作。");
            var rules = cfg
                .Rules.Where(x => x.Kind == "手势" && x.Enabled && x.Profile == cfg.Profile)
                .ToArray();
            AddBtn(
                tools,
                "新建手势",
                () => Edit(null, new Rule { Profile = cfg.Profile, Kind = "手势" }),
                true
            );
            if (rules.Length == 0)
            {
                Section(body, "没有可训练的手势", "新建或启用一个手势，即可开始练习。");
                return;
            }
            var grid = Put(body, Cols(-1.35, 16, -1));
            var left = Cell(grid, 0, new StackPanel());
            var right = Cell(grid, 2, new StackPanel());
            var panel = Section(left, "试画区域", "");
            var target = Put(panel, Cols(70, -1, 6, 94));
            target.Margin = new Thickness(0, 9, 0, 4);
            Cell(target, 0, Text("模拟应用", 13, Muted));
            var field = Cell(target, 1, Field("notepad"));
            Cell(target, 3, PickTarget(field, false));
            field.ToolTip = "模拟目标程序，填写进程名，如 chrome 或 explorer";
            var info = Put(panel, Text("在下方画一笔", 14, Blue, true));
            info.Margin = new Thickness(0, 4, 0, 10);
            var ranking = Section(right, "匹配结果", "");
            var matches = Put(ranking, new StackPanel());
            var train = Section(
                right,
                "添加个人画法",
                "选择你原本想触发的操作，再保存刚才的笔划。"
            );
            var names = rules
                .Select((r, i) => r.Name + "  ·  " + (r.Apps == "" ? "全局" : r.Apps))
                .ToArray();
            var select = Put(train, Select(names, names[0]));
            select.SelectedIndex = 0;
            var samples = Put(train, new WrapPanel { Margin = new Thickness(0, 10, 0, 6) });
            var add = Put(train, Btn("保存为示例", () => { }, true));
            var hint = Put(train, Text("", 12, Muted));
            hint.Margin = new Thickness(0, 8, 0, 0);
            var stroke = new List<Point>();
            bool manual = false,
                auto = false;
            var tolerance = Section(left, "匹配阈值", "");
            var row = Put(tolerance, Cols(42, -1, 48));
            row.Margin = new Thickness(0, 5, 0, 0);
            Cell(row, 0, Text("宽松", 12, Muted));
            var slider = Cell(
                row,
                1,
                new Slider
                {
                    Minimum = 50,
                    Maximum = 100,
                    IsSnapToTickEnabled = true,
                    TickFrequency = 1,
                    Value = cfg.Threshold,
                    VerticalAlignment = VerticalAlignment.Center,
                }
            );
            var score = Cell(row, 2, Text(cfg.Threshold.ToString(), 18, Blue, true));
            score.HorizontalAlignment = HorizontalAlignment.Right;
            var buttons = Put(tolerance, Row());
            buttons.Margin = new Thickness(0, 10, 0, 0);
            Action refresh = null;
            Action showSamples = () =>
            {
                if (select.SelectedIndex < 0)
                    return;
                Rule selected = rules[select.SelectedIndex];
                samples.Children.Clear();
                var original = Put(samples, Box(Shape.Draw(selected.Trigger, 35), "#F3F1FF", 3, 0));
                original.ToolTip = "原始手势";
                foreach (string saved in selected.Examples.ToArray())
                {
                    var chip = AddBtn(samples, "", () =>
                    {
                        if (
                            MessageBox.Show(
                                "从「" + selected.Name + "」移除这个示例？",
                                "移除示例",
                                MessageBoxButton.YesNo
                            ) == MessageBoxResult.Yes
                        )
                        {
                            selected.Examples.Remove(saved);
                            Save();
                            refresh();
                        }
                    });
                    chip.Content = Shape.Draw(saved, 35);
                    chip.Padding = new Thickness(3);
                    chip.ToolTip = "单击移除这个示例";
                }
                string encoded = Shape.Encode(stroke);
                add.IsEnabled =
                    encoded != ""
                    && Matcher.Travelled(stroke, cfg.Distance)
                    && selected.Examples.Count < 8
                    && !selected.Examples.Contains(encoded)
                    && selected.Trigger != encoded;
                hint.Text = selected.Examples.Count + " / 8 个额外示例    ·    单击示例可移除";
            };
            refresh = () =>
            {
                int min = (int)slider.Value;
                score.Text = min.ToString();
                matches.Children.Clear();
                var results = cfg.Rank(stroke, field.Text).Take(3).ToList();
                if (results.Count == 0)
                {
                    info.Text =
                        stroke.Count == 0 ? "等待绘制"
                        : Settings.Contains(cfg.Ignore, field.Text) ? "该应用已忽略"
                        : !cfg.Eligible("手势", field.Text).Any() ? "该应用没有可用手势"
                        : "笔划过短";
                    info.Foreground = Color(Muted);
                    Put(matches, Text("绘制后，这里会列出最接近的三个动作。", 13, Muted)).Margin =
                        new Thickness(0, 12, 0, 4);
                }
                else
                {
                    var best = results[0];
                    info.Text =
                        best.Score >= min ? "匹配到「" + best.Rule.Name + "」" : "未达到阈值";
                    info.Foreground = Color(best.Score >= min ? Green : "#B67417");
                    if (!manual)
                    {
                        auto = true;
                        select.SelectedIndex = Array.IndexOf(rules, best.Rule);
                        auto = false;
                    }
                    foreach (var hit in results)
                    {
                        var g = Put(matches, Cols(43, -1, 49));
                        g.Margin = new Thickness(0, 8, 0, 0);
                        Cell(g, 0, Shape.Draw(hit.Rule.Trigger, 32));
                        Cell(g, 1, Text(hit.Rule.Name, 13, Ink, hit == best));
                        var num = Cell(
                            g,
                            2,
                            Text(hit.Score + " 分", 13, hit.Score >= min ? Green : Muted, true)
                        );
                        num.HorizontalAlignment = HorizontalAlignment.Right;
                    }
                }
                showSamples();
            };
            var pad = Pad(panel, d => refresh(), 160, p => stroke = p);
            select.SelectionChanged += (o, e) =>
            {
                if (!auto)
                    manual = true;
                showSamples();
            };
            add.Click += (o, e) =>
            {
                Rule r = rules[select.SelectedIndex];
                string code = Shape.Encode(stroke);
                var nearest = cfg.Rank(stroke, field.Text).FirstOrDefault();
                if (
                    nearest != null
                    && nearest.Rule != r
                    && nearest.Score >= cfg.Threshold
                    && MessageBox.Show(
                        "这笔也匹配「" + nearest.Rule.Name + "」。仍要教给「" + r.Name + "」吗？",
                        "可能冲突",
                        MessageBoxButton.YesNo
                    ) != MessageBoxResult.Yes
                )
                    return;
                var candidate = r.Clone();
                candidate.Examples.Add(code);
                var conflict = Ruleset.Conflict(cfg.Rules, candidate, r);
                if (conflict != null)
                {
                    Report("示例与「" + conflict.Name + "」相同，未保存。");
                    return;
                }
                r.Examples.Add(code);
                Save();
                refresh();
                Report("已保存到「" + r.Name + "」，下次绘制立即生效");
            };
            slider.ValueChanged += (o, e) => refresh();
            field.TextChanged += (o, e) => refresh();
            AddBtn(
                buttons,
                "应用阈值",
                () =>
                {
                    cfg.Threshold = (int)slider.Value;
                    Save();
                    refresh();
                },
                true
            );
            AddBtn(buttons, "恢复默认", () =>
            {
                slider.Value = cfg.Threshold = 75;
                Save();
                refresh();
            });
            slider.ToolTip = "识别不到可调低，容易误触可调高";
            var padActions = Put(panel, Row());
            padActions.Margin = new Thickness(0, 8, 0, 0);
            var create = AddBtn(
                padActions,
                "用这笔新建",
                () =>
                {
                    if (!Matcher.Travelled(stroke, cfg.Distance) || Shape.Encode(stroke) == "")
                    {
                        Report("请先在画布上画一笔");
                        return;
                    }
                    Edit(
                        null,
                        new Rule
                        {
                            Profile = cfg.Profile,
                            Trigger = Shape.Encode(stroke),
                            Apps = Settings.Normalize(field.Text),
                        }
                    );
                },
                true
            );
            create.ToolTip = "将画法和模拟应用带入编辑器，保存前可以修改";
            var clear = AddBtn(padActions, "清空画布", () =>
            {
                stroke.Clear();
                pad.Children.Clear();
                manual = false;
                refresh();
            });
            clear.Margin = new Thickness(8, 0, 0, 0);
            clear.HorizontalAlignment = HorizontalAlignment.Right;
            clear.Padding = new Thickness(10, 5, 10, 5);
            refresh();
        }
    }
}
