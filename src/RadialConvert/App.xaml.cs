using System.IO;
using System.Windows;
using RadialConvert.Core;
using RadialConvert.Services;

namespace RadialConvert;

public partial class App : Application
{
    internal Task<ConversionMatrix> Routes { get; init; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            if (e.Args.Length != 1 || !File.Exists(e.Args[0]))
                throw new ArgumentException("Pass one existing file to RadialConvert.exe.");
            string input = Path.GetFullPath(e.Args[0]);
            var matrix = await Routes;
            var entries = matrix.Lookup(Path.GetExtension(input));
            if (entries.Count == 0) throw new ArgumentException("No conversions configured for this file type.");
            MainWindow = new RadialWindow(input, entries);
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

}
