using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace InputNew
{
    static class Ruleset
    {
        // A specific application can deliberately override a global binding.
        static bool Overlaps(string first, string second)
        {
            if (first.Trim() == "" || second.Trim() == "")
                return first.Trim() == second.Trim();
            return first.Split(',', '，', ';', '\n').Any(name => Settings.Contains(second, name));
        }

        public static Rule Conflict(IEnumerable<Rule> rules, Rule draft, Rule original)
        {
            if (!draft.Enabled || draft.Kind == "片段")
                return null;
            foreach (var other in rules)
            {
                if (
                    other == original
                    || !other.Enabled
                    || other.Kind != draft.Kind
                    || other.Profile != draft.Profile
                )
                    continue;
                if (!Overlaps(other.Apps, draft.Apps))
                    continue;
                if (draft.Trigger == other.Trigger)
                    return other;
                if (draft.Kind != "手势")
                    continue;
                foreach (string path in new[] { draft.Trigger }.Concat(draft.Examples))
                {
                    if (
                        Matcher
                            .Compare(Matcher.Path(path), new[] { other })
                            .Any(hit => hit.Score >= 99)
                    )
                        return other;
                }
            }
            return null;
        }
    }

    partial class Desktop
    {
        bool SetEnabled(Rule rule, CheckBox toggle)
        {
            var next = rule.Clone();
            next.Enabled = toggle.IsChecked == true;
            var collision = Ruleset.Conflict(cfg.Rules, next, rule);
            if (collision != null)
            {
                toggle.IsChecked = rule.Enabled;
                MessageBox.Show(
                    win,
                    "「"
                        + collision.Name
                        + "」已经使用此触发方式。请先调整应用范围或停用冲突的规则。",
                    "无法启用"
                );
                return false;
            }
            rule.Enabled = next.Enabled;
            Save();
            return true;
        }

        void ShowGallery(List<Rule> rules, Action refresh)
        {
            var grid = Put(
                body,
                new UniformGrid { Columns = 3, Margin = new Thickness(-5, 0, -5, 0) }
            );
            Action layout = () =>
                grid.Columns = Math.Max(2, Math.Min(6, (int)(grid.ActualWidth / 202)));
            grid.SizeChanged += (s, e) => layout();
            foreach (var rule in rules)
            {
                var stack = new StackPanel();
                var card = Put(grid, Box(stack, White, 12, 0));
                card.Margin = new Thickness(5, 4, 5, 6);
                card.CornerRadius = new CornerRadius(14);
                var top = Put(stack, Cols(-1, 40));
                var title = Cell(top, 0, Text(rule.Name, 14, Ink, true));
                title.TextWrapping = TextWrapping.NoWrap;
                title.TextTrimming = TextTrimming.CharacterEllipsis;
                title.ToolTip = rule.Name;
                var toggle = Cell(
                    top,
                    1,
                    new CheckBox
                    {
                        Style = (Style)win.FindResource("Switch"),
                        IsChecked = rule.Enabled,
                        ToolTip = "启用或停用 " + rule.Name,
                    }
                );
                var sketch = Shape.Draw(rule.Trigger, 54);
                var tile = Put(
                    stack,
                    new Border
                    {
                        Height = 68,
                        Background = DotGrid(),
                        CornerRadius = new CornerRadius(8),
                        Child = sketch,
                        Margin = new Thickness(0, 8, 0, 8),
                    }
                );
                var footer = Put(stack, Cols(-1, -1));
                string binding = rule.Action == "按键" ? rule.Value : rule.Action;
                var action = Cell(footer, 0, Text(binding, 12, Blue, true));
                var apps = Cell(footer, 1, Text(rule.Apps == "" ? "全局" : rule.Apps, 12, Muted));
                apps.HorizontalAlignment = HorizontalAlignment.Right;
                foreach (var label in new[] { action, apps })
                {
                    label.TextWrapping = TextWrapping.NoWrap;
                    label.TextTrimming = TextTrimming.CharacterEllipsis;
                    label.ToolTip = label.Text;
                }
                tile.Opacity = rule.Enabled ? 1 : .38;
                toggle.Click += (s, e) =>
                {
                    if (!SetEnabled(rule, toggle))
                        return;
                    if (scope == "已停用")
                        refresh();
                    else
                        tile.Opacity = rule.Enabled ? 1 : .38;
                };
                card.Cursor = Cursors.Hand;
                card.Focusable = true;
                card.ToolTip =
                    "编辑 " + rule.Name + "  ·  " + (rule.Examples.Count + 1) + " 个手势样本";
                card.MouseEnter += (s, e) => card.BorderBrush = Color("#9589F1");
                card.MouseLeave += (s, e) => card.BorderBrush = Color(Line);
                card.MouseLeftButtonUp += (s, e) =>
                {
                    if (!toggle.IsMouseOver)
                        Edit(rule, rule.Clone());
                };
                card.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter && card.IsFocused)
                    {
                        e.Handled = true;
                        Edit(rule, rule.Clone());
                    }
                };
            }
        }
    }
}
