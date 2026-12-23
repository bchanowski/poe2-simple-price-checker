using System;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace PriceChecker;

public partial class App : Application
{
    private const string AppName = "PoE2 Price Checker";
    private Mutex? instance;
    private Forms.NotifyIcon? trayIcon;
    private Forms.ContextMenuStrip? trayMenu;
    private GameCapture? capture;
    private CaptureWindow? result;
    private HttpClient? http;
    private ScoutClient scout = null!;
    private LeagueSettings settings = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(initiallyOwned: false, @"Local\PoE2SimplePriceChecker", out bool firstInstance);
        if (!firstInstance)
        {
            Shutdown();
            return;
        }

        http = new HttpClient(new HttpClientHandler { UseCookies = false, AutomaticDecompression = DecompressionMethods.All })
        {
            BaseAddress = new Uri("https://api.poe2scout.com/"),
            Timeout = TimeSpan.FromSeconds(8),
            MaxResponseContentBufferSize = 4 * 1024 * 1024
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2SimplePriceChecker/0.1");
        scout = new ScoutClient(http);
        settings = new LeagueSettings();

        trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Items.Add("Open Price Checker", null, (_, _) => OpenMenu());
        var hotkeyStatus = trayMenu.Items.Add("Focus Path of Exile 2 to use Shift+E");
        hotkeyStatus.Enabled = false;
        trayMenu.Items.Add("Exit", null, (_, _) => Shutdown());
        trayIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = trayMenu,
            Icon = SystemIcons.Application,
            Text = AppName,
            Visible = true
        };
        trayIcon.DoubleClick += (_, _) => OpenMenu();
        trayIcon.ShowBalloonTip(3000, AppName, "Running in the tray. Press Shift+E in PoE2 to check an item.", Forms.ToolTipIcon.Info);

        capture = new GameCapture();
        capture.HotkeyStatusChanged += warning =>
        {
            hotkeyStatus.Text = warning ?? "Shift+E available in PoE2";
            if (warning is not null)
                trayIcon.ShowBalloonTip(5000, AppName, warning, Forms.ToolTipIcon.Warning);
        };
        capture.Captured += ShowResult;
        capture.Start();
    }

    private void OpenMenu() => ShowResult(0, null, null);

    private void ShowResult(nint gameWindow, UniqueItem? item, string? note)
    {
        result?.Close();
        result = new CaptureWindow(gameWindow, item, note, scout, settings);
        result.Closed += (_, _) => result = null;
        result.Show();
        result.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        capture?.Dispose();
        http?.Dispose();
        trayIcon?.Dispose();
        trayMenu?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
