using System.Drawing.Drawing2D;

namespace Lucky;

/// <summary>
/// 全屏十字准星：鼠标悬停高亮窗口，单击生成一条识别规则。
/// </summary>
internal sealed class PickerForm : Form
{
    private readonly int _ownPid = Environment.ProcessId;
    private WindowInfo? _hover;
    private WindowInfo? _picked;

    private PickerForm(Bitmap? background)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        TopMost = true;
        ShowInTaskbar = false;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        DoubleBuffered = true;

        if (background != null)
        {
            BackColor = Color.Black;
            BackgroundImage = background;
            BackgroundImageLayout = ImageLayout.None;
        }
        else
        {
            BackColor = Color.Black;
            Opacity = 0.35;
        }
    }

    internal static WindowInfo? PickWindow()
    {
        // 让触发按钮/托盘菜单的鼠标抬起事件先结束，避免它穿透到全屏拾取层造成“误选”。
        Thread.Sleep(120);

        // 先截一张桌面图做背景并压暗：文字/高亮不受窗体透明度影响，清晰很多。
        Bitmap? background = null;
        try { background = CaptureScreen(); } catch { /* 抓屏失败则退化为半透明遮罩 */ }

        // 显式给一个本进程的隐藏 owner，避免 ShowDialog 把前台其他程序的窗口当成 owner
        // （跨进程 owner 会导致全屏拾取层被压到那个窗口后面，甚至无法置顶）。
        using var owner = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            Bounds = new Rectangle(-32000, -32000, 1, 1),
            Opacity = 0
        };
        owner.Show();

        WindowInfo? picked;
        using (var form = new PickerForm(background))
        {
            form.ShowDialog(owner);
            picked = form._picked;
        }

        background?.Dispose();
        return picked;
    }

    private static Bitmap? CaptureScreen()
    {
        var bounds = SystemInformation.VirtualScreen;
        var bmp = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bmp.Size);
            using var dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
            g.FillRectangle(dim, 0, 0, bmp.Width, bmp.Height);
            return bmp;
        }
        catch
        {
            bmp.Dispose();
            return null;
        }
    }

    internal static TargetRule? PickTarget()
    {
        var window = PickWindow();
        return window == null ? null : BuildRule(window);
    }

    internal static TargetRule BuildRule(WindowInfo window) => new()
    {
        Enabled = true,
        Name = BuildName(window),
        Exe = window.ExeName,
        Class = window.ClassName,
        TitleContains = string.Empty
    };

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        TopMost = true;
        NativeMethods.ForceTopMost(Handle);
        Activate();
        Focus();
        _hover = NativeMethods.HitTest(Cursor.Position, _ownPid);
        Invalidate();
        Log.Info($"PICKER shown hwnd=0x{Handle.ToInt64():X} topmost={TopMost} ex=0x{NativeMethods.GetExStyle(Handle):X} bounds={Bounds}");
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Log.Info("PICKER closed");
        base.OnFormClosed(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hover = NativeMethods.HitTest(Cursor.Position, _ownPid);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Left)
        {
            _hover ??= NativeMethods.HitTest(Cursor.Position, _ownPid);
            if (_hover == null)
            {
                Close();
                return;
            }

            _picked = _hover;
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
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var cursor = PointToClient(Cursor.Position);

        using (var cross = new Pen(Color.DeepSkyBlue, 1) { DashStyle = DashStyle.Dash })
        {
            g.DrawLine(cross, 0, cursor.Y, ClientSize.Width, cursor.Y);
            g.DrawLine(cross, cursor.X, 0, cursor.X, ClientSize.Height);
        }

        // 顶部提示
        const string hint = "移动到目标窗口（如 VS Code / Windows Terminal），单击拾取；Esc 或右键取消";
        using (var hintFont = new Font("Microsoft YaHei UI", 10f))
        using (var hintBrush = new SolidBrush(Color.White))
        using (var hintBg = new SolidBrush(Color.FromArgb(210, 0, 0, 0)))
        {
            var size = g.MeasureString(hint, hintFont);
            var x = (ClientSize.Width - size.Width) / 2f;
            g.FillRectangle(hintBg, x - 12, 18, size.Width + 24, size.Height + 12);
            g.DrawString(hint, hintFont, hintBrush, x, 24);
        }

        string text;
        if (_hover == null)
        {
            text = "未识别到窗口（桌面/任务栏）。单击取消，Esc 退出。";
        }
        else
        {
            var r = new Rectangle(
                _hover.Bounds.X - Bounds.X,
                _hover.Bounds.Y - Bounds.Y,
                _hover.Bounds.Width,
                _hover.Bounds.Height);

            using (var border = new Pen(Color.Lime, 3))
            {
                g.DrawRectangle(border, r);
            }

            var title = _hover.Title.Length > 90 ? _hover.Title[..90] + "..." : _hover.Title;
            text = "Exe     : " + _hover.ExePath + Environment.NewLine +
                   "Process : " + _hover.ProcessName + Environment.NewLine +
                   "Class   : " + _hover.ClassName + Environment.NewLine +
                   "Title   : " + title + Environment.NewLine +
                   "Rect    : " + _hover.Bounds.X + "," + _hover.Bounds.Y + " " +
                   _hover.Bounds.Width + "x" + _hover.Bounds.Height;
        }

        using var font = new Font("Consolas", 10f);
        using var bg = new SolidBrush(Color.FromArgb(225, 0, 0, 0));
        using var fg = new SolidBrush(Color.White);

        var textSize = g.MeasureString(text, font);
        var bx = cursor.X + 18f;
        var by = cursor.Y + 18f;
        if (bx + textSize.Width + 16 > ClientSize.Width) bx = cursor.X - textSize.Width - 26;
        if (by + textSize.Height + 16 > ClientSize.Height) by = cursor.Y - textSize.Height - 26;
        bx = Math.Max(8, bx);
        by = Math.Max(8, by);

        g.FillRectangle(bg, bx, by, textSize.Width + 16, textSize.Height + 16);
        g.DrawString(text, font, fg, bx + 8, by + 8);
    }

    private static string BuildName(WindowInfo info)
    {
        var title = info.Title.Replace(Environment.NewLine, " ").Trim();
        if (title.Length > 36) title = title[..36] + "...";
        var name = string.IsNullOrWhiteSpace(title) ? info.ProcessName : $"{info.ProcessName} · {title}";
        return string.IsNullOrWhiteSpace(name) ? info.ExeName : name;
    }
}
