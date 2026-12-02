namespace Lucky;

/// <summary>
/// 用隐藏窗口接收 WM_CLIPBOARDUPDATE（事件驱动，不轮询）。
/// </summary>
internal sealed class ClipboardListener : IDisposable
{
    private readonly HiddenWindow _window;

    public event EventHandler? ClipboardChanged;

    public ClipboardListener()
    {
        _window = new HiddenWindow(this);
        _ = _window.Handle; // 强制创建 HWND

        if (!NativeMethods.AddClipboardFormatListener(_window.Handle))
        {
            throw new InvalidOperationException("AddClipboardFormatListener 失败");
        }
    }

    internal void OnClipboardUpdate() => ClipboardChanged?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        try { NativeMethods.RemoveClipboardFormatListener(_window.Handle); } catch { /* ignore */ }
        _window.DestroyHandle();
    }

    private sealed class HiddenWindow : NativeWindow
    {
        private readonly ClipboardListener _owner;

        public HiddenWindow(ClipboardListener owner)
        {
            _owner = owner;

            var cp = new CreateParams
            {
                Caption = "LuckyClipboardListener",
                Parent = (IntPtr)(-3), // HWND_MESSAGE
                Style = 0
            };

            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_CLIPBOARDUPDATE)
            {
                _owner.OnClipboardUpdate();
            }

            base.WndProc(ref m);
        }
    }
}
