using System.Drawing.Imaging;

namespace Lucky;

internal sealed class ImageStore
{
    private readonly Func<AppSettings> _settings;

    public ImageStore(Func<AppSettings> settings)
    {
        _settings = settings;
    }

    public string Save(Image image)
    {
        var dir = _settings().TempDir;
        Directory.CreateDirectory(dir);

        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        var shortId = Guid.NewGuid().ToString("N")[..4];
        var name = $"shot_{stamp}_{shortId}.png";
        var path = Path.Combine(dir, name);
        image.Save(path, ImageFormat.Png);
        Cleanup();
        Log.Info("已保存截图: " + path);
        return path;
    }

    public void Cleanup()
    {
        try
        {
            var settings = _settings();
            var dir = settings.TempDir;
            if (!Directory.Exists(dir)) return;

            var files = new DirectoryInfo(dir)
                .GetFiles("shot_*.png")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ToList();

            foreach (var file in files.Skip(settings.MaxKeep))
            {
                try { file.Delete(); } catch { /* ignore */ }
            }

            // 兜底：超过 7 天的也清掉
            var cutoff = DateTime.UtcNow.AddDays(-7);
            foreach (var file in files.Where(f => f.LastWriteTimeUtc < cutoff))
            {
                try { file.Delete(); } catch { /* ignore */ }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "清理临时文件失败");
        }
    }
}
