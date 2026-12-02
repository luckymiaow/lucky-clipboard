using System.Reflection;

namespace Lucky;

internal static class AppIcon
{
    private const string ResourceName = "Lucky.Assets.lucky.ico";

    private static Icon? _large;
    private static Icon? _small;

    public static Icon Large => _large ??= Load(0);
    public static Icon Small => _small ??= Load(SystemInformation.SmallIconSize.Width);

    private static Icon Load(int size)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
            if (stream == null) return SystemIcons.Application;
            return size > 0 ? new Icon(stream, size, size) : new Icon(stream);
        }
        catch
        {
            return SystemIcons.Application;
        }
    }
}
