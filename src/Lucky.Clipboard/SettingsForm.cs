using System.ComponentModel;

namespace Lucky;

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _draft;
    private readonly Action<AppSettings> _onSave;
    private readonly Action _convertNow;

    private readonly ComboBox _mode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly TextBox _tempDir = new() { Width = 360 };
    private readonly NumericUpDown _maxKeep = new() { Minimum = 1, Maximum = 10000, Width = 100 };
    private readonly NumericUpDown _pendingSeconds = new() { Minimum = 0, Maximum = 600, Width = 100 };
    private readonly CheckBox _addText = new() { Text = "写入文本路径（VS Code 终端必需）", AutoSize = true };
    private readonly CheckBox _addFile = new() { Text = "写入文件（FileDrop，让 Word 优先粘贴图片）", AutoSize = true };
    private readonly CheckBox _startup = new() { Text = "开机自启", AutoSize = true };
    private readonly CheckBox _notify = new() { Text = "显示通知", AutoSize = true };
    private readonly DataGridView _grid = new();
    private readonly BindingList<TargetRule> _rules;

    public SettingsForm(AppSettings draft, Action<AppSettings> onSave, Action convertNow)
    {
        _draft = draft;
        _onSave = onSave;
        _convertNow = convertNow;
        _rules = new BindingList<TargetRule>(_draft.Rules);

        Text = "Lucky 设置 - 截图路径桥";
        Icon = AppIcon.Large;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(760, 540);
        Size = new Size(900, 660);
        Font = new Font("Microsoft YaHei UI", 9f);
        KeyPreview = true;

        BuildUi();
        BindValues();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(BuildTopPanel(), 0, 0);
        root.Controls.Add(BuildRulesHeader(), 0, 1);
        root.Controls.Add(BuildGrid(), 0, 2);
        root.Controls.Add(BuildBottomBar(), 0, 3);

        Controls.Add(root);
    }

    private Control BuildTopPanel()
    {
        var group = new GroupBox
        {
            Text = "基本设置",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(10)
        };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 5
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        // 行 0：模式 + 自启/通知
        table.Controls.Add(Label("工作模式"), 0, 0);
        table.Controls.Add(_mode, 1, 0);

        var flags = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        flags.Controls.Add(_startup);
        flags.Controls.Add(_notify);
        table.Controls.Add(flags, 2, 0);
        table.SetColumnSpan(flags, 2);

        // 行 1：临时目录
        table.Controls.Add(Label("临时目录"), 0, 1);
        var dirPanel = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        dirPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dirPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        _tempDir.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        dirPanel.Controls.Add(_tempDir, 0, 0);
        var browse = new Button { Text = "浏览...", Dock = DockStyle.Fill };
        browse.Click += (_, _) => BrowseTempDir();
        dirPanel.Controls.Add(browse, 1, 0);
        table.Controls.Add(dirPanel, 1, 1);
        table.SetColumnSpan(dirPanel, 3);

        // 行 2：保留数量 + 等待切换
        table.Controls.Add(Label("保留张数"), 0, 2);
        var keepPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        keepPanel.Controls.Add(_maxKeep);
        keepPanel.Controls.Add(new Label { Text = "张（超出后删最旧）", AutoSize = true, Margin = new Padding(6, 8, 0, 0) });
        table.Controls.Add(keepPanel, 1, 2);

        table.Controls.Add(Label("等待切换"), 2, 2);
        var pendingPanel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        pendingPanel.Controls.Add(_pendingSeconds);
        pendingPanel.Controls.Add(new Label
        {
            Text = "秒（仅“仅匹配目标窗口”模式）",
            AutoSize = true,
            Margin = new Padding(6, 8, 0, 0)
        });
        table.Controls.Add(pendingPanel, 3, 2);

        // 行 3：剪贴板格式
        table.Controls.Add(Label("剪贴板格式"), 0, 3);
        var formats = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        formats.Controls.Add(_addText);
        formats.Controls.Add(_addFile);
        table.Controls.Add(formats, 1, 3);
        table.SetColumnSpan(formats, 3);

        // 行 4：提示
        var hint = new Label
        {
            Text = "文本路径是 VS Code 内置终端所必需的；FileDrop 会让 Word 仍按图片粘贴。两项建议都勾选。",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 8, 0, 0)
        };
        table.Controls.Add(hint, 0, 4);
        table.SetColumnSpan(hint, 4);

        group.Controls.Add(table);
        return group;
    }

    private Control BuildRulesHeader()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 10, 0, 6)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = "识别目标（仅“仅匹配目标窗口”模式生效）",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Anchor = AnchorStyles.Left
        };
        panel.Controls.Add(title, 0, 0);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var add = new Button { Text = "添加目标（鼠标拾取）", AutoSize = true };
        add.Click += (_, _) => AddTarget();
        var remove = new Button { Text = "删除选中", AutoSize = true };
        remove.Click += (_, _) => RemoveSelected();
        var test = new Button { Text = "测试拾取", AutoSize = true };
        test.Click += (_, _) => TestPick();
        buttons.Controls.Add(add);
        buttons.Controls.Add(remove);
        buttons.Controls.Add(test);
        panel.Controls.Add(buttons, 1, 0);

        return panel;
    }

    private Control BuildGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.AutoGenerateColumns = false;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.BackgroundColor = SystemColors.Window;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        _grid.Columns.Add(new DataGridViewCheckBoxColumn
        {
            HeaderText = "启用",
            DataPropertyName = nameof(TargetRule.Enabled),
            FillWeight = 10,
            MinimumWidth = 50
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "名称",
            DataPropertyName = nameof(TargetRule.Name),
            FillWeight = 28,
            MinimumWidth = 120
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "进程（Exe）",
            DataPropertyName = nameof(TargetRule.Exe),
            FillWeight = 20,
            MinimumWidth = 110
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "窗口类（可选）",
            DataPropertyName = nameof(TargetRule.Class),
            FillWeight = 22,
            MinimumWidth = 120
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "标题包含（可选）",
            DataPropertyName = nameof(TargetRule.TitleContains),
            FillWeight = 20,
            MinimumWidth = 110
        });

        _grid.DataSource = _rules;
        return _grid;
    }

    private Control BuildBottomBar()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        var save = new Button { Text = "保存", AutoSize = true, DialogResult = DialogResult.None };
        save.Click += (_, _) => SaveAndClose();
        var cancel = new Button { Text = "取消", AutoSize = true };
        cancel.Click += (_, _) => Close();
        var convert = new Button { Text = "立即转换剪贴板", AutoSize = true };
        convert.Click += (_, _) => _convertNow();

        panel.Controls.Add(save);
        panel.Controls.Add(cancel);
        panel.Controls.Add(convert);
        AcceptButton = save;
        CancelButton = cancel;
        return panel;
    }

    private void BindValues()
    {
        _mode.Items.Clear();
        _mode.Items.Add(new ModeItem(ConvertMode.Always, "始终转换（推荐）"));
        _mode.Items.Add(new ModeItem(ConvertMode.Rules, "仅匹配目标窗口"));
        _mode.Items.Add(new ModeItem(ConvertMode.Off, "暂停"));
        _mode.SelectedIndex = _draft.Mode switch
        {
            ConvertMode.Rules => 1,
            ConvertMode.Off => 2,
            _ => 0
        };

        _tempDir.Text = _draft.TempDir;
        _maxKeep.Value = Math.Clamp(_draft.MaxKeep, 1, 10000);
        _pendingSeconds.Value = Math.Clamp(_draft.PendingSeconds, 0, 600);
        _addText.Checked = _draft.AddText;
        _addFile.Checked = _draft.AddFile;
        _startup.Checked = _draft.StartWithWindows;
        _notify.Checked = _draft.ShowNotifications;
    }

    private void BrowseTempDir()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择截图临时目录",
            SelectedPath = Directory.Exists(_tempDir.Text) ? _tempDir.Text : Path.GetTempPath(),
            ShowNewFolderButton = true
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _tempDir.Text = dialog.SelectedPath;
        }
    }

    private void AddTarget()
    {
        Hide();
        try
        {
            Log.Info("PICKER begin (settings)");
            var window = PickerForm.PickWindow();
            Log.Info("PICKER end (settings): " + (window?.ExePath ?? "<取消>"));
            if (window != null)
            {
                _rules.Add(PickerForm.BuildRule(window));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "拾取目标失败");
            MessageBox.Show(this, "拾取失败：" + ex.Message, "Lucky",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Show();
            Activate();
        }
    }

    private void RemoveSelected()
    {
        if (_grid.CurrentRow?.DataBoundItem is TargetRule rule)
        {
            _rules.Remove(rule);
        }
    }

    private void TestPick()
    {
        Hide();
        try
        {
            var window = PickerForm.PickWindow();
            if (window == null) return;

            var matched = _rules.FirstOrDefault(r => r.Enabled && window.Matches(r));
            var text = $"进程：{window.ExeName}{Environment.NewLine}" +
                       $"类名：{window.ClassName}{Environment.NewLine}" +
                       $"标题：{window.Title}{Environment.NewLine}{Environment.NewLine}" +
                       (matched != null ? $"匹配规则：{matched.Name}" : "未匹配任何规则");

            MessageBox.Show(this, text, "拾取结果", MessageBoxButtons.OK,
                matched != null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            Show();
            Activate();
        }
    }

    private void SaveAndClose()
    {
        _grid.EndEdit();

        var mode = ((ModeItem)_mode.SelectedItem!).Mode;
        var tempDir = _tempDir.Text.Trim();

        if (string.IsNullOrWhiteSpace(tempDir))
        {
            MessageBox.Show(this, "请填写临时目录。", "Lucky", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            Directory.CreateDirectory(Environment.ExpandEnvironmentVariables(tempDir));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "临时目录不可用：" + ex.Message, "Lucky",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!_addText.Checked && !_addFile.Checked)
        {
            MessageBox.Show(this, "“文本路径”和“文件”至少要勾选一项，否则终端无法拿到路径。", "Lucky",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (mode == ConvertMode.Rules && !_rules.Any(r => r.Enabled))
        {
            MessageBox.Show(this, "“仅匹配目标窗口”模式下至少需要一个启用的识别目标。\n请点“添加目标（鼠标拾取）”。",
                "Lucky", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var updated = _draft;
        updated.Mode = mode;
        updated.TempDir = Environment.ExpandEnvironmentVariables(tempDir);
        updated.MaxKeep = (int)_maxKeep.Value;
        updated.PendingSeconds = (int)_pendingSeconds.Value;
        updated.AddText = _addText.Checked;
        updated.AddFile = _addFile.Checked;
        updated.StartWithWindows = _startup.Checked;
        updated.ShowNotifications = _notify.Checked;
        updated.Rules = _rules.ToList();

        _onSave(updated);
        Close();
    }

    private static Label Label(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 8, 8, 0)
    };

    private sealed record ModeItem(ConvertMode Mode, string Text)
    {
        public override string ToString() => Text;
    }
}
