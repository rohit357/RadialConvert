using System.IO;
using System.Windows;
using RadialConvert.Core;
using RadialConvert.Core.Backends;
using RadialConvert.Services;

namespace RadialConvert;

public partial class App : Application
{
    private System.Threading.Mutex? instance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            instance = new System.Threading.Mutex(false, @"Local\RadialConvert.Wheel", out bool first);
            if (!first)
            {
                Shutdown();
                return;
            }
            if (e.Args.Length != 1 || !File.Exists(e.Args[0]))
                throw new ArgumentException("Pass one existing file to RadialConvert.exe.");
            string input = Path.GetFullPath(e.Args[0]);
            var matrix = ConversionMatrix.Load(Path.Combine(AppContext.BaseDirectory, "conversions.json"));
            var entries = matrix.Lookup(Path.GetExtension(input));
            if (entries.Count == 0) throw new ArgumentException("No conversions configured for this file type.");
            var backends = new Dictionary<string, IConverter>(StringComparer.OrdinalIgnoreCase)
            {
                ["ImageMagick"] = new ImageMagickConverter(), ["FFmpeg"] = new FFmpegConverter()
            };
            MainWindow = new RadialWindow(input, entries, backends);
            if (!await ExplorerMenu.DismissAsync())
            {
                Shutdown();
                return;
            }
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "RadialConvert", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
