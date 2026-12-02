using System.Runtime.InteropServices;

namespace Lucky;

internal static class ClipboardService
{
    public const string MarkerFormat = "LuckyClipboardPath";

    public static bool ContainsImage()
    {
        try { return Clipboard.ContainsImage(); }
        catch { return false; }
    }

    public static bool HasMarker()
    {
        try
        {
            var data = Clipboard.GetDataObject();
            return data != null && data.GetDataPresent(MarkerFormat);
        }
        catch { return false; }
    }

    public static string GetText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty; }
        catch { return string.Empty; }
    }

    public static Image? GetImage()
    {
        try { return Clipboard.GetImage(); }
        catch { return null; }
    }

    /// <summary>
    /// 写入：图片 + FileDrop + 文本路径 + 私有标记。
    /// 终端读文本/文件，聊天/Office 读图片。
    /// </summary>
    public static bool WriteComposite(Image image, string path, bool addText, bool addFile)
    {
        var data = new DataObject();
        data.SetImage(image);

        if (addText)
        {
            data.SetText(path);
        }

        if (addFile)
        {
            data.SetData(DataFormats.FileDrop, new[] { path });
        }

        data.SetData(MarkerFormat, true);

        for (var i = 0; i < 8; i++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return true;
            }
            catch (ExternalException)
            {
                Thread.Sleep(120);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "写入剪贴板失败");
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// 是否已经是“图片路径文本”（例如另一个同类工具写过），避免重复转存。
    /// </summary>
    public static bool IsExistingImagePath(string text)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            var candidate = text.Trim().Trim('"');
            if (candidate.Length < 4) return false;

            var ext = Path.GetExtension(candidate);
            if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".gif", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return File.Exists(candidate);
        }
        catch
        {
            return false;
        }
    }
}
