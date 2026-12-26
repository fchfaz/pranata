using System;
using System.Threading;
using System.Windows;

namespace Pranata;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "Pranata.SingleInstance", out var first);
        if (!first) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Manager? manager = null;
        app.DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "Pranata", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
            if (manager is null) app.Shutdown(); // failed during startup
        };
        app.Startup += (_, _) => manager = new Manager();
        app.Exit += (_, _) => manager?.Dispose();
        app.Run();
    }
}
