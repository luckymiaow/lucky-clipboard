using System.Windows.Forms;

namespace Lucky;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, @"Local\LuckyClipboardBridge", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Lucky 已经在运行（系统托盘）。", "Lucky",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        NativeMethods.EnableDpiAwareness();

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Log.Info("==== Lucky 启动 ====");
        var openSettings = args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase));

        if (args.Any(a => a.Equals("--picker", StringComparison.OrdinalIgnoreCase)))
        {
            var window = PickerForm.PickWindow();
            Log.Info("拾取结果: " + (window?.ExePath ?? "<取消>"));
            return;
        }

        Application.Run(new TrayContext(openSettings));
        Log.Info("==== Lucky 退出 ====");
    }
}
