using System.Diagnostics;

namespace Lucky;

internal sealed class TrayContext : ApplicationContext
{
    private AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly ImageStore _store;
    private readonly ClipboardListener? _listener;
    private readonly System.Windows.Forms.Timer _debounce;
    private readonly System.Windows.Forms.Timer _pendingTimer;
    private readonly System.Windows.Forms.Timer? _pollTimer;

    private readonly ToolStripMenuItem _modeAlways;
    private readonly ToolStripMenuItem _modeRules;
    private readonly ToolStripMenuItem _modeOff;
    private readonly ToolStripMenuItem _startupItem;

    private PendingImage? _pending;
    private SettingsForm? _settingsForm;
    private bool _warnedNoRules;
    private bool _disposed;

    public TrayContext(bool openSettingsOnStart = false)
    {
        _settings = AppSettings.Load();
        _store = new ImageStore(() => _settings);

        _debounce = new System.Windows.Forms.Timer { Interval = 140 };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            ProcessClipboard();
        };

        _pendingTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _pendingTimer.Tick += (_, _) => CheckPending();

        _modeAlways = new ToolStripMenuItem("始终转换（推荐）", null, (_, _) => SetMode(ConvertMode.Always));
        _modeRules = new ToolStripMenuItem("仅匹配目标窗口", null, (_, _) => SetMode(ConvertMode.Rules));
        _modeOff = new ToolStripMenuItem("暂停", null, (_, _) => SetMode(ConvertMode.Off));
        _startupItem = new ToolStripMenuItem("开机自启", null, (_, _) => ToggleStartup());

        _tray = new NotifyIcon
        {
            Icon = AppIcon.Small,
            Text = "Lucky - 截图路径桥",
            Visible = true,
            ContextMenuStrip = BuildMenu()
        };
        _tray.DoubleClick += (_, _) => ShowSettings();

        try
        {
            _listener = new ClipboardListener();
            _listener.ClipboardChanged += OnClipboardChanged;
            Log.Info("剪贴板监听已启动（事件模式）");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "事件监听启动失败，改用轮询");

            _pollTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _pollTimer.Tick += (_, _) => ProcessClipboard();
            _pollTimer.Start();
        }

        UpdateMenuChecks();
        ApplyStartup();

        if (_settings.ShowNotifications)
        {
            Notify("Lucky 已启动", "截图后到终端按 Ctrl+V，会粘贴临时文件路径。", ToolTipIcon.Info);
        }

        if (openSettingsOnStart)
        {
            ShowSettings();
        }
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        var settings = new ToolStripMenuItem("设置(&S)...", null, (_, _) => ShowSettings());
        settings.Font = new Font(settings.Font, FontStyle.Bold);

        var mode = new ToolStripMenuItem("工作模式");
        mode.DropDownItems.Add(_modeAlways);
        mode.DropDownItems.Add(_modeRules);
        mode.DropDownItems.Add(_modeOff);

        var convertNow = new ToolStripMenuItem("立即转换剪贴板(&C)", null, (_, _) => ConvertCurrentClipboard());
        var addTarget = new ToolStripMenuItem("添加识别目标(&T)...", null, (_, _) => AddTargetFromTray());
        var openDir = new ToolStripMenuItem("打开临时目录", null, (_, _) => OpenTempDir());

        var exit = new ToolStripMenuItem("退出(&X)", null, (_, _) => ExitApp());

        menu.Items.Add(settings);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(mode);
        menu.Items.Add(convertNow);
        menu.Items.Add(addTarget);
        menu.Items.Add(openDir);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);

        return menu;
    }

    private void OnClipboardChanged(object? sender, EventArgs e)
    {
        _debounce.Stop();
        _debounce.Start();
    }

    private void ProcessClipboard()
    {
        if (_settings.Mode == ConvertMode.Off)
        {
            ClearPending();
            return;
        }

        if (!ClipboardService.ContainsImage())
        {
            ClearPending();
            return;
        }

        if (ClipboardService.HasMarker())
        {
            return;
        }

        if (ClipboardService.IsExistingImagePath(ClipboardService.GetText()))
        {
            return;
        }

        var image = ClipboardService.GetImage();
        if (image == null) return;

        try
        {
            if (_settings.Mode == ConvertMode.Always)
            {
                Convert(image);
                return;
            }

            // Rules 模式：先看当前前台窗口，不匹配则进入 pending（等待用户切到目标窗口）
            var foreground = NativeMethods.GetForegroundWindowInfo();
            if (foreground != null && MatchesAny(foreground))
            {
                Convert(image);
                return;
            }

            StartPending(image);
        }
        finally
        {
            image.Dispose();
        }
    }

    private bool MatchesAny(WindowInfo window)
    {
        return _settings.Rules.Any(rule => rule.Enabled && window.Matches(rule));
    }

    private void StartPending(Image image)
    {
        if (_settings.PendingSeconds <= 0) return;

        // 同一个剪贴板内容重复触发（或轮询兜底）时不要反复克隆图片
        var sequence = NativeMethods.GetClipboardSequenceNumber();
        if (_pending != null && _pending.Sequence == sequence) return;

        if (!_settings.Rules.Any(r => r.Enabled) && !_warnedNoRules)
        {
            _warnedNoRules = true;
            Notify("还没有识别目标", "右键托盘图标 → 添加识别目标，然后用鼠标点一下终端窗口。",
                ToolTipIcon.Warning);
        }

        ClearPending();
        _pending = new PendingImage
        {
            Image = new Bitmap(image),
            StartedUtc = DateTime.UtcNow,
            Sequence = NativeMethods.GetClipboardSequenceNumber()
        };
        _pendingTimer.Start();
        Log.Info("图片已暂存，等待切换到匹配窗口");
    }

    private void CheckPending()
    {
        if (_pending == null)
        {
            _pendingTimer.Stop();
            return;
        }

        if (_settings.Mode != ConvertMode.Rules)
        {
            ClearPending();
            return;
        }

        if ((DateTime.UtcNow - _pending.StartedUtc).TotalSeconds > _settings.PendingSeconds)
        {
            ClearPending();
            return;
        }

        // 剪贴板内容已经变了（例如用户又截了一张图），让 debounce 重新处理
        if (NativeMethods.GetClipboardSequenceNumber() != _pending.Sequence)
        {
            ClearPending();
            return;
        }

        if (!ClipboardService.ContainsImage() || ClipboardService.HasMarker())
        {
            ClearPending();
            return;
        }

        var foreground = NativeMethods.GetForegroundWindowInfo();
        if (foreground == null || !MatchesAny(foreground)) return;

        var image = _pending.Image;
        _pending = null;
        _pendingTimer.Stop();

        try { Convert(image); }
        finally { image.Dispose(); }
    }

    private void Convert(Image image)
    {
        try
        {
            var path = _store.Save(image);
            var ok = ClipboardService.WriteComposite(image, path, _settings.AddText, _settings.AddFile);

            if (ok)
            {
                Log.Info("已写入复合剪贴板: " + path);
                if (_settings.ShowNotifications)
                {
                    Notify("已复制截图路径", path, ToolTipIcon.Info);
                }
            }
            else
            {
                Log.Info("写入复合剪贴板失败: " + path);
                Notify("写入剪贴板失败", "可能有其他程序正在占用剪贴板，请重试。", ToolTipIcon.Error);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "转换失败");
            Notify("转换失败", ex.Message, ToolTipIcon.Error);
        }
    }

    private void ConvertCurrentClipboard()
    {
        if (!ClipboardService.ContainsImage())
        {
            Notify("剪贴板里没有图片", "先截图，或复制一张图片。", ToolTipIcon.Warning);
            return;
        }

        var image = ClipboardService.GetImage();
        if (image == null)
        {
            Notify("读取剪贴板失败", "请稍后重试。", ToolTipIcon.Warning);
            return;
        }

        try { Convert(image); }
        finally { image.Dispose(); }
    }

    private void SetMode(ConvertMode mode)
    {
        _settings.Mode = mode;
        _settings.Save();
        ClearPending();
        UpdateMenuChecks();
        Log.Info("工作模式: " + mode);
    }

    private void UpdateMenuChecks()
    {
        _modeAlways.Checked = _settings.Mode == ConvertMode.Always;
        _modeRules.Checked = _settings.Mode == ConvertMode.Rules;
        _modeOff.Checked = _settings.Mode == ConvertMode.Off;
        _startupItem.Checked = _settings.StartWithWindows;
    }

    private void AddTargetFromTray()
    {
        var rule = PickerForm.PickTarget();
        if (rule == null) return;

        _settings.Rules.Add(rule);
        _settings.Save();
        Log.Info("添加识别目标: " + rule.Name);

        var msg = _settings.Mode == ConvertMode.Always
            ? "已添加。当前是“始终转换”模式，所有截图都会带路径；可在托盘菜单切换到“仅匹配目标窗口”。"
            : "已添加。";
        Notify("识别目标已添加", msg, ToolTipIcon.Info);
    }

    private void ShowSettings()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.Activate();
            return;
        }

        _settingsForm = new SettingsForm(_settings.Copy(), SaveSettings, ConvertCurrentClipboard);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    private void SaveSettings(AppSettings updated)
    {
        updated.Normalize();
        _settings = updated;
        _settings.Save();
        ClearPending();
        UpdateMenuChecks();
        ApplyStartup();
        Log.Info("设置已保存");
    }

    private void ToggleStartup()
    {
        _settings.StartWithWindows = !_settings.StartWithWindows;
        _settings.Save();
        UpdateMenuChecks();
        ApplyStartup();

        if (_settings.StartWithWindows && !StartupManager.IsSupported)
        {
            _settings.StartWithWindows = false;
            _settings.Save();
            UpdateMenuChecks();
            Notify("开机自启未设置", "当前是通过 dotnet 运行，发布为 exe 后再开启。", ToolTipIcon.Warning);
        }
    }

    private void ApplyStartup()
    {
        try
        {
            StartupManager.Set(_settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "设置开机自启失败");
        }
    }

    private void OpenTempDir()
    {
        try
        {
            Directory.CreateDirectory(_settings.TempDir);
            Process.Start(new ProcessStartInfo
            {
                FileName = _settings.TempDir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "打开临时目录失败");
        }
    }

    private void Notify(string title, string text, ToolTipIcon icon)
    {
        try
        {
            _tray.BalloonTipTitle = title;
            _tray.BalloonTipText = text;
            _tray.BalloonTipIcon = icon;
            _tray.ShowBalloonTip(2500);
        }
        catch { /* ignore */ }
    }

    private void ClearPending()
    {
        _pendingTimer.Stop();
        _pending?.Image.Dispose();
        _pending = null;
    }

    private void ExitApp()
    {
        if (_disposed) return;
        _disposed = true;

        ClearPending();
        _debounce.Stop();
        _pollTimer?.Stop();

        if (_listener != null)
        {
            _listener.ClipboardChanged -= OnClipboardChanged;
            _listener.Dispose();
        }

        _settingsForm?.Close();
        _tray.Visible = false;
        _tray.Dispose();

        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            ClearPending();
            _debounce.Dispose();
            _pendingTimer.Dispose();
            _pollTimer?.Dispose();
            _listener?.Dispose();
            _tray.Dispose();
        }

        base.Dispose(disposing);
    }

    private sealed class PendingImage
    {
        public required Bitmap Image { get; init; }
        public DateTime StartedUtc { get; init; }
        public uint Sequence { get; init; }
    }
}
