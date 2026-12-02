using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Lucky;

internal static class NativeMethods
{
    public const int WM_CLIPBOARDUPDATE = 0x031D;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly bool Contains(int x, int y) =>
            x >= Left && x < Right && y >= Top && y < Bottom;
    }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool AddClipboardFormatListener(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool RemoveClipboardFormatListener(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    public static void ForceTopMost(IntPtr hWnd)
    {
        SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
        BringWindowToTop(hWnd);
        SetForegroundWindow(hWnd);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    public static int GetExStyle(IntPtr hWnd) => GetWindowLong(hWnd, -20);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr handle, uint flags, StringBuilder sb, ref uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int DWMWA_CLOAKED = 14;

    public static void EnableDpiAwareness()
    {
        try
        {
            SetProcessDpiAwarenessContext(new IntPtr(-4)); // PER_MONITOR_AWARE_V2
        }
        catch
        {
            try { SetProcessDPIAware(); } catch { /* ignore */ }
        }
    }

    public static WindowInfo? GetForegroundWindowInfo()
    {
        var h = GetForegroundWindow();
        return h == IntPtr.Zero ? null : WindowInfo.FromHandle(h);
    }

    /// <summary>
    /// 按 Z 序枚举顶层窗口，返回光标下第一个可见、非自身、非桌面的窗口。
    /// </summary>
    public static WindowInfo? HitTest(Point point, int ownPid)
    {
        WindowInfo? found = null;

        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            if (IsCloaked(h)) return true;

            if (!GetWindowRect(h, out var rect)) return true;
            if (rect.Right - rect.Left <= 0 || rect.Bottom - rect.Top <= 0) return true;
            if (!rect.Contains(point.X, point.Y)) return true;

            GetWindowThreadProcessId(h, out var pid);
            if ((int)pid == ownPid) return true;

            var cls = GetClass(h);
            if (cls is "Progman" or "WorkerW") return true;

            found = WindowInfo.FromHandle(h);
            return false; // 第一个命中的就是最上层窗口
        }, IntPtr.Zero);

        return found;
    }

    private static bool IsCloaked(IntPtr h)
    {
        try
        {
            return DwmGetWindowAttribute(h, DWMWA_CLOAKED, out var value, sizeof(int)) == 0 && value != 0;
        }
        catch
        {
            return false;
        }
    }

    private static string GetClass(IntPtr h)
    {
        var sb = new StringBuilder(512);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    internal static string GetWindowTitle(IntPtr h)
    {
        var len = GetWindowTextLength(h);
        if (len <= 0) return string.Empty;
        var sb = new StringBuilder(len + 2);
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }

    internal static string GetProcessName(uint pid)
    {
        try { return Process.GetProcessById((int)pid).ProcessName; }
        catch { return string.Empty; }
    }

    internal static string GetExePath(uint pid)
    {
        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return string.Empty;
        try
        {
            var sb = new StringBuilder(1024);
            var size = (uint)sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : string.Empty;
        }
        finally
        {
            CloseHandle(handle);
        }
    }
}

internal sealed class WindowInfo
{
    public IntPtr Handle { get; init; }
    public string ExePath { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public string ClassName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public Rectangle Bounds { get; init; }

    public string ExeName
    {
        get
        {
            var name = Path.GetFileName(ExePath);
            return string.IsNullOrEmpty(name) ? (ProcessName + ".exe") : name;
        }
    }

    public static WindowInfo FromHandle(IntPtr h)
    {
        NativeMethods.GetWindowThreadProcessId(h, out var pid);
        NativeMethods.GetWindowRect(h, out var r);

        var exe = NativeMethods.GetExePath(pid);
        var proc = NativeMethods.GetProcessName(pid);

        return new WindowInfo
        {
            Handle = h,
            ExePath = exe,
            ProcessName = proc,
            ClassName = GetClass(h),
            Title = NativeMethods.GetWindowTitle(h),
            Bounds = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)
        };
    }

    public bool Matches(TargetRule rule)
    {
        if (!rule.Enabled) return false;

        if (!string.IsNullOrWhiteSpace(rule.Exe))
        {
            var want = Path.GetFileName(rule.Exe.Trim());
            if (!string.Equals(ExeName, want, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ExePath, rule.Exe.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ProcessName, Path.GetFileNameWithoutExtension(want), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(rule.Class) &&
            !string.Equals(ClassName, rule.Class.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(rule.TitleContains) &&
            Title.IndexOf(rule.TitleContains.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
        {
            return false;
        }

        return true;
    }

    private static string GetClass(IntPtr h)
    {
        var sb = new StringBuilder(512);
        NativeMethods.GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }
}
