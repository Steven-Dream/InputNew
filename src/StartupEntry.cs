using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace InputNew
{
    internal sealed class StartupEntry
    {
        internal enum State
        {
            Absent,
            Current,
            Legacy,
            Duplicate,
            Foreign,
        }

        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "InputNew";
        static readonly string Exe = Assembly.GetExecutingAssembly().Location;
        static readonly string Folder = Environment.GetFolderPath(
            Environment.SpecialFolder.Startup
        );
        static readonly string Link = Path.Combine(Folder, Name + ".lnk");

        internal static string Command(string exe)
        {
            return "\"" + exe + "\" --tray";
        }

        internal static State Classify(string value, bool hasLink, bool ownLink, string exe)
        {
            if (
                (hasLink && !ownLink)
                || (
                    value != null
                    && !String.Equals(value, Command(exe), StringComparison.OrdinalIgnoreCase)
                )
            )
                return State.Foreign;
            if (value == null)
                return hasLink ? State.Legacy : State.Absent;
            return hasLink ? State.Duplicate : State.Current;
        }

        internal static State Inspect(out string details)
        {
            string value = null;
            using (var run = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (run != null)
                {
                    object raw = run.GetValue(
                        Name,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames
                    );
                    if (raw != null)
                        value =
                            run.GetValueKind(Name) == RegistryValueKind.String
                                ? (raw as string ?? "")
                                : "";
                }
            }
            bool hasLink = Folder != "" && File.Exists(Link),
                ownLink = false;
            string target = "";
            if (hasLink)
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut = shell.CreateShortcut(Link);
                target = (string)shortcut.TargetPath;
                ownLink =
                    String.Equals(target, Exe, StringComparison.OrdinalIgnoreCase)
                    && (string)shortcut.Arguments == "--tray";
            }
            var state = Classify(value, hasLink, ownLink, Exe);
            details = state == State.Foreign ? "存在其他路径或不同参数的同名启动项，已保留。" : Exe;
            return state;
        }

        internal static void Apply(State expected)
        {
            string details;
            var state = Inspect(out details);
            if (state != expected || state == State.Foreign)
                throw new InvalidOperationException("启动项已变化，请刷新后重试。");
            if (state == State.Absent)
            {
                var command = Command(Exe);
                if (command.Length > 260)
                    throw new InvalidOperationException("启动命令过长，请移至更短的路径。");
                using (var run = Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (run.GetValue(Name) != null)
                        throw new InvalidOperationException("已有同名项。");
                    run.SetValue(Name, command, RegistryValueKind.String);
                }
            }
            else
            {
                if (state == State.Current || state == State.Duplicate)
                {
                    using (var run = Registry.CurrentUser.OpenSubKey(Key, true))
                    {
                        if (
                            run == null
                            || !String.Equals(
                                run.GetValue(Name) as string,
                                Command(Exe),
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                            throw new InvalidOperationException("启动项已变化。");
                        run.DeleteValue(Name);
                    }
                }
                if (state == State.Legacy || state == State.Duplicate)
                    File.Delete(Link);
            }
            State actual = Inspect(out details);
            if (actual != (expected == State.Absent ? State.Current : State.Absent))
                throw new IOException("未能验证登录启动项，请检查系统设置。");
        }
    }

    partial class Desktop
    {
        void StartupPanel()
        {
            var card = Section(
                body,
                "Windows 启动应用",
                "注册或移除立即生效，无需点击保存设置。登录后在托盘运行，启用状态以任务管理器为准。"
            );
            var status = Put(card, Text("", 14, Blue, true));
            status.Margin = new Thickness(0, 6, 0, 4);
            status.Name = "StartupState";
            var detail = Put(card, Text("", 12, Muted));
            var row = Put(card, Row());
            row.Margin = new Thickness(0, 12, 0, 0);
            StartupEntry.State state = StartupEntry.State.Absent;
            Action refresh = null;
            var change = AddBtn(
                row,
                "注册启动项",
                () =>
                {
                    if (test)
                        return;
                    try
                    {
                        StartupEntry.Apply(state);
                    }
                    finally
                    {
                        refresh();
                    }
                },
                true
            );
            AddBtn(row, "打开系统设置", () =>
            {
                if (!test)
                    Process.Start(
                        new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true }
                    );
            });
            AddBtn(row, "刷新", () => refresh());
            refresh = () =>
            {
                try
                {
                    string info = Assembly.GetExecutingAssembly().Location;
                    state = test ? StartupEntry.State.Absent : StartupEntry.Inspect(out info);
                    bool absent = state == StartupEntry.State.Absent;
                    bool foreign = state == StartupEntry.State.Foreign;
                    change.IsEnabled = !foreign;
                    change.Content = absent ? "注册启动项" : "移除启动项";
                    status.Text =
                        absent ? "未注册"
                        : foreign ? "同名项冲突"
                        : state == StartupEntry.State.Legacy ? "已注册 · 旧版快捷方式"
                        : state == StartupEntry.State.Duplicate ? "已重复注册 · 请移除后重新注册"
                        : "已注册 · 当前用户";
                    detail.Text = info;
                }
                catch (Exception e)
                {
                    change.IsEnabled = false;
                    status.Text = "无法读取启动项";
                    detail.Text = e.Message;
                }
            };
            refresh();
        }
    }
}
