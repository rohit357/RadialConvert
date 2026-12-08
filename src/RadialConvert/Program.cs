using System.IO;
using RadialConvert.Core;

namespace RadialConvert;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--install-shell"] or ["--uninstall-shell"])
        {
            Environment.ExitCode = Services.ShellRegistration.Run(args[0] == "--install-shell");
            return;
        }

        // Read the routes while WPF initializes its dispatcher and application resources.
        var matrix = Task.Run(() => ConversionMatrix.Load(Path.Combine(AppContext.BaseDirectory, "conversions.json")));
        var app = new App { Routes = matrix };
        Environment.ExitCode = app.Run();
    }
}
