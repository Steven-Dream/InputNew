using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace InputNew
{
    static class Preview
    {
        public static List<string> For(Rule rule)
        {
            Settings.Validate(rule);
            var lines = new List<string>();
            if (rule.Action != "步骤")
            {
                string value = rule.Action == "输入文字" ? Steps.Expand(rule.Value) : rule.Value;
                lines.Add(rule.Action + "    " + value);
                return lines;
            }
            foreach (var x in Steps.Parse(rule.Value))
            {
                switch (x.Op)
                {
                    case "wait":
                        lines.Add("等待    " + x.A + " 毫秒");
                        break;
                    case "text":
                        lines.Add("输入文字    " + Steps.Expand(x.Arg));
                        break;
                    case "key":
                        lines.Add("发送按键    " + Chord.Parse(x.Arg, false).Text);
                        break;
                    case "window":
                        lines.Add("窗口操作    " + x.Arg);
                        break;
                    case "drag":
                    case "rdrag":
                    case "mdrag":
                        lines.Add(
                            (
                                x.Op == "drag" ? "左键"
                                : x.Op == "rdrag" ? "右键"
                                : "中键"
                            )
                                + "拖动    ("
                                + x.A
                                + ", "
                                + x.B
                                + ") 至 ("
                                + x.X
                                + ", "
                                + x.Y
                                + ")    "
                                + x.Duration
                                + " 毫秒"
                        );
                        break;
                    case "wheel":
                        lines.Add(
                            "滚轮    " + (x.A > 0 ? "向上 " : "向下 ") + Math.Abs(x.A) + " 格"
                        );
                        break;
                    default:
                        lines.Add(
                            (
                                x.Op == "move" ? "移动鼠标"
                                : x.Op == "left" ? "单击左键"
                                : x.Op == "right" ? "单击右键"
                                : "单击中键"
                            )
                                + "    X = "
                                + x.A
                                + "    Y = "
                                + x.B
                        );
                        break;
                }
            }
            return lines;
        }
    }

    partial class Desktop
    {
        void Sandbox()
        {
            Caption("按顺序查看动作的具体内容。预览期间不会发送输入、操作窗口或启动程序。");
            var panel = Section(
                body,
                "选择操作",
                "这里可以检查当前方案中的操作，包括已停用的规则。"
            );
            var rules = cfg.Rules.Where(r => r.Profile == cfg.Profile).ToArray();
            if (rules.Length == 0)
                return;
            var names = rules
                .Select(
                    (r, i) =>
                        (i + 1).ToString("00")
                        + "     "
                        + r.Name
                        + "     /     "
                        + r.Kind
                        + (r.Enabled ? "" : "（停用）")
                )
                .ToArray();
            var select = Put(panel, Select(names, names[0]));
            var list = Put(body, new StackPanel());
            Action draw = () =>
            {
                list.Children.Clear();
                if (select.SelectedIndex < 0)
                    return;
                var r = rules[select.SelectedIndex];
                var steps = Preview.For(r);
                string scopeText = r.Apps.Length == 0 ? "全局" : r.Apps;
                var c = Section(
                    list,
                    r.Name,
                    scopeText
                        + "    ·    "
                        + steps.Count
                        + " 步"
                        + (
                            r.Kind == "片段"
                                ? "    ·    请编辑并绑定触发方式"
                                : "    ·    " + r.Display
                        )
                );
                for (int i = 0; i < steps.Count; i++)
                {
                    var grid = Cols(50, -1);
                    Cell(grid, 0, Text((i + 1).ToString("00"), 13, Blue, true));
                    Cell(grid, 1, Text(steps[i]));
                    Put(c, Box(grid, "#F5F8FF", 12, 6));
                }
            };
            select.SelectionChanged += (a, b) => draw();
            draw();
            AddBtn(
                tools,
                "编辑操作",
                () =>
                {
                    var r = rules[select.SelectedIndex];
                    Edit(r, r.Clone());
                },
                true
            );
        }
    }
}
