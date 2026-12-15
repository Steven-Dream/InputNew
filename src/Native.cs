using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Forms;

namespace InputNew
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct XY
        {
            public int x,
                y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Mouse
        {
            public XY pt;
            public int data,
                flags,
                time;
            public IntPtr extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Keyboard
        {
            public int vk,
                scan,
                flags,
                time;
            public IntPtr extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int l,
                t,
                r,
                b;
        }

        [StructLayout(LayoutKind.Explicit, Size = 40)]
        struct Input
        {
            [FieldOffset(0)]
            public int type;

            [FieldOffset(8)]
            public ushort vk;

            [FieldOffset(10)]
            public ushort scan;

            [FieldOffset(12)]
            public int flags;

            [FieldOffset(16)]
            public int data;

            [FieldOffset(20)]
            public int mouse;
        }

        public delegate IntPtr Callback(int code, IntPtr msg, IntPtr data);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(
            int id,
            Callback cb,
            IntPtr module,
            uint thread
        );

        [DllImport("user32.dll")]
        public static extern bool UnhookWindowsHookEx(IntPtr h);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr msg, IntPtr data);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetModuleHandle(string name);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int v);

        [DllImport("user32.dll")]
        public static extern short GetKeyState(int v);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(XY pt);

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hwnd, int flags);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr h);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd, StringBuilder b, int max);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hwnd, int op);

        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out Rect r);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(
            IntPtr hwnd,
            IntPtr after,
            int x,
            int y,
            int w,
            int h,
            int flags
        );

        [DllImport("user32.dll")]
        static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint count, Input[] input, int size);

        public static bool Down(int v)
        {
            return GetAsyncKeyState(v) < 0;
        }

        public static int Mods()
        {
            return (Down(17) ? 2 : 0)
                | (Down(18) ? 1 : 0)
                | (Down(16) ? 4 : 0)
                | (Down(91) || Down(92) ? 8 : 0);
        }

        public static string App(IntPtr h)
        {
            int pid;
            GetWindowThreadProcessId(h, out pid);
            try
            {
                using (var p = Process.GetProcessById(pid))
                    return p.ProcessName.ToLowerInvariant();
            }
            catch
            {
                return "";
            }
        }

        public static bool Safe(IntPtr h)
        {
            if (h == IntPtr.Zero)
                return false;
            var b = new StringBuilder(128);
            GetClassName(h, b, 128);
            return !new[]
            {
                "Progman",
                "WorkerW",
                "Shell_TrayWnd",
                "Shell_SecondaryTrayWnd",
                "#32768",
            }.Contains(b.ToString());
        }

        static void Send(params Input[] items)
        {
            if (items.Length > 0 && SendInput((uint)items.Length, items, 40) != items.Length)
                throw new Exception("系统拒绝模拟输入，请确认目标窗口权限。");
        }

        static Input Key(int vk, bool up)
        {
            return new Input
            {
                type = 1,
                vk = (ushort)vk,
                flags =
                    (up ? 2 : 0)
                    | ((vk >= 33 && vk <= 46) || vk == 91 || vk == 92 || vk >= 166 ? 1 : 0),
            };
        }

        public static void Press(Chord chord)
        {
            var v = new List<int>();
            if ((chord.Mods & 2) != 0)
                v.Add(17);
            if ((chord.Mods & 1) != 0)
                v.Add(18);
            if ((chord.Mods & 4) != 0)
                v.Add(16);
            if ((chord.Mods & 8) != 0)
                v.Add(91);
            v.Add(chord.Vk);
            Send(
                v.Select(x => Key(x, false))
                    .Concat(v.AsEnumerable().Reverse().Select(x => Key(x, true)))
                    .ToArray()
            );
        }

        public static void Type(string s)
        {
            var items = new List<Input>();
            foreach (char c in s.Replace("\r\n", "\n"))
            {
                if (c == '\n' || c == '\t')
                {
                    int k = c == '\n' ? 13 : 9;
                    items.Add(Key(k, false));
                    items.Add(Key(k, true));
                }
                else
                {
                    items.Add(
                        new Input
                        {
                            type = 1,
                            scan = c,
                            flags = 4,
                        }
                    );
                    items.Add(
                        new Input
                        {
                            type = 1,
                            scan = c,
                            flags = 6,
                        }
                    );
                }
            }
            Send(items.ToArray());
        }

        public static void Button(int flag)
        {
            Send(new Input { mouse = flag });
        }

        public static void Click(int flag)
        {
            Send(new Input { mouse = flag }, new Input { mouse = flag * 2 });
        }

        public static bool OnScreen(int x, int y)
        {
            return Screen.AllScreens.Any(s => s.Bounds.Contains(x, y));
        }

        public static void Move(int x, int y)
        {
            if (!OnScreen(x, y) || !SetCursorPos(x, y))
                throw new Exception("记录的坐标不在当前屏幕内。");
        }

        public static void MouseStep(Step x)
        {
            if (x.Op == "wheel")
            {
                Send(new Input { mouse = 2048, data = x.A * 120 });
                return;
            }
            Move(x.A, x.B);
            if (x.Op != "move")
                Click(
                    x.Op == "right" ? 8
                    : x.Op == "middle" ? 32
                    : 2
                );
        }

        public static void WindowAction(IntPtr h, string action)
        {
            if (!Safe(h))
                throw new Exception("目标窗口不可用");
            if (action == "关闭")
                PostMessage(h, 16, IntPtr.Zero, IntPtr.Zero);
            else if (action == "置顶切换")
                SetWindowPos(
                    h,
                    new IntPtr((GetWindowLong(h, -20) & 8) == 0 ? -1 : -2),
                    0,
                    0,
                    0,
                    0,
                    3
                );
            else if (
                action == "最小化"
                || action == "最大化"
                || action == "还原"
                || action == "最大化或还原"
            )
                ShowWindowAsync(
                    h,
                    action == "最小化" ? 6
                        : action == "最大化" ? 3
                        : action == "还原" || IsZoomed(h) ? 9
                        : 3
                );
            else
            {
                if (IsZoomed(h))
                    ShowWindowAsync(h, 9);
                var a = Screen.FromHandle(h).WorkingArea;
                Rect r;
                GetWindowRect(h, out r);
                bool center = action == "居中";
                int width = center ? Math.Min(a.Width, r.r - r.l) : a.Width / 2,
                    height = center ? Math.Min(a.Height, r.b - r.t) : a.Height;
                SetWindowPos(
                    h,
                    IntPtr.Zero,
                    a.Left
                        + (
                            center ? (a.Width - width) / 2
                            : action == "右半屏" ? a.Width - width
                            : 0
                        ),
                    a.Top + (a.Height - height) / 2,
                    width,
                    height,
                    4
                );
            }
        }
    }
}
