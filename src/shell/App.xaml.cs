using System;
using System.Text;
using Microsoft.UI.Xaml;
using MdViewer.Shell.Services;

namespace MdViewer.Shell;

public partial class App : Application
{
    public static DateTime ProcessStartUtc { get; private set; }
    private Window? _window;

    public App()
    {
        ProcessStartUtc = DateTime.UtcNow;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (!SingleInstance.IsPrimary())
        {
            System.Diagnostics.Process.GetCurrentProcess().Kill();
            return;
        }
        _window = new MainWindow();
        _window.Activate();
        SingleInstance.Listen(path =>
        {
            if (_window is MainWindow mw) mw.OpenExternal(path);
        });
    }
}
