namespace Lucky;

internal static class Log
{
    private static readonly object Gate = new();
    private const long MaxBytes = 1024 * 1024;

    private static string LogPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lucky", "app.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Error(Exception ex, string message) =>
        Write("ERROR", message + Environment.NewLine + ex);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                var dir = Path.GetDirectoryName(LogPath)!;
                Directory.CreateDirectory(dir);

                var file = new FileInfo(LogPath);
                if (file.Exists && file.Length > MaxBytes)
                {
                    var bak = LogPath + ".bak";
                    File.Move(LogPath, bak, true);
                }

                File.AppendAllText(LogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // 日志失败不能影响主流程
        }
    }
}
