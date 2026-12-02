using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lucky;

public enum ConvertMode
{
    /// <summary>所有剪贴板图片都转换（推荐，零配置）。</summary>
    Always,
    /// <summary>只有当前/随后聚焦的目标窗口匹配规则时才转换。</summary>
    Rules,
    /// <summary>暂停。</summary>
    Off
}

public sealed class TargetRule
{
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = string.Empty;
    public string Exe { get; set; } = string.Empty;
    public string Class { get; set; } = string.Empty;
    public string TitleContains { get; set; } = string.Empty;

    public TargetRule Copy() => new()
    {
        Enabled = Enabled,
        Name = Name,
        Exe = Exe,
        Class = Class,
        TitleContains = TitleContains
    };

    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Exe : Name;
}

public sealed class AppSettings
{
    public ConvertMode Mode { get; set; } = ConvertMode.Always;
    public string TempDir { get; set; } = Path.Combine(Path.GetTempPath(), "lucky");
    public int MaxKeep { get; set; } = 100;
    public int PendingSeconds { get; set; } = 60;
    public bool AddText { get; set; } = true;
    public bool AddFile { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool ShowNotifications { get; set; } = false;
    public List<TargetRule> Rules { get; set; } = DefaultRules();

    [JsonIgnore]
    public static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lucky");

    [JsonIgnore]
    public static string ConfigPath => Path.Combine(ConfigDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "读取配置失败，使用默认配置");
            TryBackupBrokenConfig();
        }

        var settings = new AppSettings();
        settings.Normalize();
        return settings;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            var json = JsonSerializer.Serialize(this, JsonOptions);
            var tmp = ConfigPath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, ConfigPath, true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "保存配置失败");
        }
    }

    public AppSettings Copy() => new()
    {
        Mode = Mode,
        TempDir = TempDir,
        MaxKeep = MaxKeep,
        PendingSeconds = PendingSeconds,
        AddText = AddText,
        AddFile = AddFile,
        StartWithWindows = StartWithWindows,
        ShowNotifications = ShowNotifications,
        Rules = Rules.Select(r => r.Copy()).ToList()
    };

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(TempDir))
            TempDir = Path.Combine(Path.GetTempPath(), "lucky");

        TempDir = Environment.ExpandEnvironmentVariables(TempDir.Trim());

        if (MaxKeep < 1) MaxKeep = 1;
        if (MaxKeep > 10000) MaxKeep = 10000;
        if (PendingSeconds < 0) PendingSeconds = 0;
        if (PendingSeconds > 600) PendingSeconds = 600;

        Rules ??= new List<TargetRule>();
        Rules.RemoveAll(r => r == null);
        foreach (var r in Rules)
        {
            r.Name ??= string.Empty;
            r.Exe ??= string.Empty;
            r.Class ??= string.Empty;
            r.TitleContains ??= string.Empty;
        }
    }

    private static void TryBackupBrokenConfig()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var backup = ConfigPath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(ConfigPath, backup, true);
            }
        }
        catch { /* ignore */ }
    }

    public static List<TargetRule> DefaultRules() => new()
    {
        new TargetRule { Name = "Windows Terminal", Exe = "WindowsTerminal.exe", Class = "CASCADIA_HOSTING_WINDOW_CLASS" },
        new TargetRule { Name = "控制台宿主 (conhost)", Exe = "conhost.exe" },
        new TargetRule { Name = "命令提示符 (cmd)", Exe = "cmd.exe" },
        new TargetRule { Name = "Windows PowerShell", Exe = "powershell.exe" },
        new TargetRule { Name = "PowerShell 7", Exe = "pwsh.exe" },
        new TargetRule { Name = "VS Code 内置终端", Exe = "Code.exe" },
        new TargetRule { Name = "Cursor 内置终端", Exe = "Cursor.exe" },
        new TargetRule { Name = "WezTerm", Exe = "wezterm-gui.exe" },
        new TargetRule { Name = "Alacritty", Exe = "alacritty.exe" },
        new TargetRule { Name = "Git Bash (mintty)", Exe = "mintty.exe" },
        new TargetRule { Name = "Tabby", Exe = "Tabby.exe" }
    };
}
