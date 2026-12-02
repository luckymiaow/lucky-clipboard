# window-picker.ps1
# 鼠标拾取目标窗口 PoC：全屏十字准星，悬停高亮，单击输出 进程/类名/标题/矩形。
#
# 用法：
#   pwsh -File .\window-picker.ps1            # 交互拾取
#   pwsh -File .\window-picker.ps1 -SelfTest  # 不显示 UI，只取当前光标下的窗口（自测）
#
# 输出：JSON（可直接作为“识别目标”规则的字段）

[CmdletBinding()]
param(
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$code = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

public class TargetInfo
{
    public long Handle;
    public string Exe = "";
    public string Process = "";
    public string Class = "";
    public string Title = "";
    public int X, Y, Width, Height;
}

public class PickForm : Form
{
    private TargetInfo _hover;
    private TargetInfo _result;
    private readonly int _ownPid = Process.GetCurrentProcess().Id;

    public TargetInfo Result { get { return _result; } }

    public PickForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        TopMost = true;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        Opacity = 0.35;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        DoubleBuffered = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hover = Native.HitTest(Cursor.Position, _ownPid);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _result = _hover;
            if (_result == null)
            {
                _result = Native.HitTest(Cursor.Position, _ownPid);
            }
            Close();
        }
        else if (e.Button == MouseButtons.Right)
        {
            Close();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        Point p = PointToClient(Cursor.Position);

        using (Pen cross = new Pen(Color.DeepSkyBlue, 1))
        {
            cross.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
            g.DrawLine(cross, 0, p.Y, ClientSize.Width, p.Y);
            g.DrawLine(cross, p.X, 0, p.X, ClientSize.Height);
        }

        string text;
        if (_hover == null)
        {
            text = "未识别到窗口（桌面/任务栏）。左键取消，Esc 退出。";
        }
        else
        {
            Rectangle r = new Rectangle(
                _hover.X - Bounds.X,
                _hover.Y - Bounds.Y,
                _hover.Width,
                _hover.Height);
            using (Pen border = new Pen(Color.Lime, 3))
            {
                g.DrawRectangle(border, r);
            }

            string title = _hover.Title;
            if (title.Length > 90) title = title.Substring(0, 90) + "...";
            text = "Exe     : " + _hover.Exe + Environment.NewLine +
                   "Process : " + _hover.Process + Environment.NewLine +
                   "Class   : " + _hover.Class + Environment.NewLine +
                   "Title   : " + title + Environment.NewLine +
                   "Rect    : " + _hover.X + "," + _hover.Y + " " + _hover.Width + "x" + _hover.Height;
        }

        Font font = new Font("Consolas", 10f);
        SizeF size = g.MeasureString(text, font);
        float bx = p.X + 18f;
        float by = p.Y + 18f;
        if (bx + size.Width + 16 > ClientSize.Width) bx = p.X - size.Width - 26;
        if (by + size.Height + 16 > ClientSize.Height) by = p.Y - size.Height - 26;
        if (bx < 8) bx = 8;
        if (by < 8) by = 8;

        using (SolidBrush bg = new SolidBrush(Color.FromArgb(220, 0, 0, 0)))
        {
            g.FillRectangle(bg, bx, by, size.Width + 16, size.Height + 16);
        }
        using (SolidBrush fg = new SolidBrush(Color.White))
        {
            g.DrawString(text, font, fg, bx + 8, by + 8);
        }
        font.Dispose();
    }
}

public static class WindowPicker
{
    public static TargetInfo Pick()
    {
        Native.EnableDpiAwareness();
        using (PickForm f = new PickForm())
        {
            f.ShowDialog();
            return f.Result;
        }
    }

    public static TargetInfo HitTestAtCursor()
    {
        Native.EnableDpiAwareness();
        return Native.HitTest(Cursor.Position, Process.GetCurrentProcess().Id);
    }
}

public static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder sb, ref uint size);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
    [DllImport("user32.dll")]
    private static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int DWMWA_CLOAKED = 14;

    public static void EnableDpiAwareness()
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
        catch { try { SetProcessDPIAware(); } catch { } }
    }

    public static TargetInfo HitTest(Point p, int ownPid)
    {
        TargetInfo found = null;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            int cloaked = 0;
            try
            {
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;
            }
            catch { }

            RECT r;
            if (!GetWindowRect(h, out r)) return true;
            if (r.Right - r.Left <= 0 || r.Bottom - r.Top <= 0) return true;
            if (p.X < r.Left || p.X >= r.Right || p.Y < r.Top || p.Y >= r.Bottom) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if ((int)pid == ownPid) return true;

            string cls = GetClass(h);
            if (cls == "Progman" || cls == "WorkerW") return true;

            TargetInfo ti = new TargetInfo();
            ti.Handle = h.ToInt64();
            ti.Class = cls;
            ti.Title = GetTitle(h);
            ti.Process = GetProcessName(pid);
            ti.Exe = GetExePath(pid, ti.Process);
            ti.X = r.Left; ti.Y = r.Top;
            ti.Width = r.Right - r.Left; ti.Height = r.Bottom - r.Top;
            found = ti;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    private static string GetClass(IntPtr h)
    {
        StringBuilder sb = new StringBuilder(512);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string GetTitle(IntPtr h)
    {
        int len = GetWindowTextLength(h);
        if (len <= 0) return "";
        StringBuilder sb = new StringBuilder(len + 2);
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string GetProcessName(uint pid)
    {
        try { return Process.GetProcessById((int)pid).ProcessName; }
        catch { return ""; }
    }

    private static string GetExePath(uint pid, string fallback)
    {
        IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return fallback;
        try
        {
            StringBuilder sb = new StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            if (QueryFullProcessImageName(h, 0, sb, ref size)) return sb.ToString();
            return fallback;
        }
        finally { CloseHandle(h); }
    }
}
'@

$winFormsDir = Split-Path ([System.Windows.Forms.Form].Assembly.Location)
$refs = @()
Get-ChildItem $winFormsDir -Filter '*.dll' | ForEach-Object {
    try { [void][System.Reflection.AssemblyName]::GetAssemblyName($_.FullName); $refs += $_.FullName } catch { }
}
Add-Type -TypeDefinition $code -ReferencedAssemblies $refs

if ($SelfTest) {
    $t = [WindowPicker]::HitTestAtCursor()
    if ($null -eq $t) {
        '{"result":"none"}'
    } else {
        [pscustomobject]@{
            exe     = $t.Exe
            process = $t.Process
            class   = $t.Class
            title   = $t.Title
            rect    = @{ x = $t.X; y = $t.Y; w = $t.Width; h = $t.Height }
        } | ConvertTo-Json -Depth 4
    }
    exit 0
}

$target = [WindowPicker]::Pick()
if ($null -eq $target) {
    Write-Output '{"result":"cancelled"}'
    exit 1
}

[pscustomobject]@{
    exe     = $target.Exe
    process = $target.Process
    class   = $target.Class
    title   = $target.Title
    rect    = @{ x = $target.X; y = $target.Y; w = $target.Width; h = $target.Height }
} | ConvertTo-Json -Depth 4
