using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace PriceChecker;

internal sealed class GameCapture : IDisposable
{
    private const int HotkeyId = 1;
    private static readonly TimeSpan KeyReleaseLimit = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ClipboardLimit = TimeSpan.FromSeconds(1.5);
    private static readonly HashSet<string> GameProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "PathOfExile", "PathOfExile_x64", "PathOfExileSteam", "PathOfExile_x64Steam",
        "PathOfExileEGS", "PathOfExile_x64EGS", "PathOfExile2", "PathOfExile2Steam"
    };

    private readonly HwndSource messageWindow = new(new HwndSourceParameters("PoE2 Price Checker Hotkey")
    {
        ParentWindow = Windows.MessageOnlyWindow,
        WindowStyle = 0
    });
    private readonly Windows.WinEventCallback foregroundChanged;
    private readonly nint foregroundHook;
    private bool hotkeyRegistered;
    private nint gameWindow;
    private bool isCapturing;
    private bool disposed;

    public GameCapture()
    {
        messageWindow.AddHook(ReceiveMessage);
        foregroundChanged = OnForegroundChanged;
        foregroundHook = Windows.SetWinEventHook(Windows.ForegroundEvent, Windows.ForegroundEvent,
            0, foregroundChanged, 0, 0, 0);
    }

    public event Action<string?>? HotkeyStatusChanged;
    public event Action<nint, UniqueItem?, string?>? Captured;

    public void Start()
    {
        if (foregroundHook == 0)
        {
            HotkeyStatusChanged?.Invoke("Windows could not monitor the active window. Restart the price checker to try again.");
            return;
        }

        UpdateHotkey();
    }

    private void OnForegroundChanged(nint hook, uint type, nint window, int objectId,
        int childId, uint threadId, uint eventTime)
    {
        // Defer work out of the native callback and recheck the actual foreground window.
        messageWindow.Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)UpdateHotkey);
    }

    private void UpdateHotkey()
    {
        if (disposed)
            return;

        var foreground = Windows.GetForegroundWindow();
        if (foreground == gameWindow)
            return;

        UnregisterHotkey();
        gameWindow = 0;
        if (!IsGameWindow(foreground))
            return;

        gameWindow = foreground;
        hotkeyRegistered = Windows.RegisterHotKey(messageWindow.Handle, HotkeyId, Windows.ShiftNoRepeat, Windows.EKey);
        if (hotkeyRegistered)
        {
            HotkeyStatusChanged?.Invoke(null);
            return;
        }

        var error = Marshal.GetLastWin32Error();
        var reason = error == Windows.HotkeyAlreadyRegistered
            ? "Shift+E is in use by another app. Free that shortcut and switch back to PoE2."
            : $"Windows could not register Shift+E (error {error}). Switch back to PoE2 to try again.";
        HotkeyStatusChanged?.Invoke(reason);
    }

    private static bool IsGameWindow(nint window)
    {
        var title = new StringBuilder(128);
        if (window == 0 || Windows.GetWindowText(window, title, title.Capacity) == 0 ||
            !string.Equals(title.ToString(), "Path of Exile 2", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        Windows.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
            return false;

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return GameProcesses.Contains(process.ProcessName);
        }
        catch (ArgumentException)
        {
            return false; // The window's process has already exited.
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private nint ReceiveMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == Windows.HotkeyMessage && wParam == HotkeyId && hotkeyRegistered)
        {
            handled = true;
            if (!isCapturing && GameHasFocus(gameWindow))
                _ = CaptureAsync(gameWindow);
        }

        return 0;
    }

    private async Task CaptureAsync(nint target)
    {
        isCapturing = true;
        try
        {
            var elapsed = Stopwatch.StartNew();
            // Shift must be released before sending Ctrl+C.
            while (GameHasFocus(target) && !Windows.CopyKeysAreClear() && elapsed.Elapsed < KeyReleaseLimit)
                await Task.Delay(15);

            if (!GameHasFocus(target))
                return;

            if (!Windows.CopyKeysAreClear())
            {
                Report(target, note: "Release Shift+E before trying again.");
                return;
            }

            var previousSequence = Windows.GetClipboardSequenceNumber();
            if (!await Windows.SendCopyAsync(target))
            {
                Report(target, note: "Couldn’t send Ctrl+C. Run PoE2 and the price checker with the same Windows permissions.");
                return;
            }

            elapsed.Restart();
            while (GameHasFocus(target) && elapsed.Elapsed < ClipboardLimit)
            {
                var sequence = Windows.GetClipboardSequenceNumber();
                // Windows can expose fresh clipboard data without a game-owned clipboard window.
                if (sequence != 0 && sequence != previousSequence)
                {
                    var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (sequence == Windows.GetClipboardSequenceNumber())
                        ShowItem(target, UniqueItemParser.Parse(text));
                    else
                        Report(target, note: "The clipboard changed during capture. Try Shift+E again.");
                    return;
                }

                await Task.Delay(20);
            }

            Report(target);
        }
        catch (ExternalException)
        {
            Report(target, note: "The clipboard was unavailable. Try Shift+E again.");
        }
        finally
        {
            isCapturing = false;
        }
    }

    private void ShowItem(nint target, ItemParseResult result)
    {
        if (result.Item is { } item)
        {
            Report(target, item);
            return;
        }

        var detail = result.Status switch
        {
            ItemParseStatus.OtherRarity => "Hover over an identified unique. Other rarities aren’t supported yet.",
            ItemParseStatus.Unidentified => "Identify the item in PoE2, then try again.",
            _ => "The copied text didn’t match the English PoE2 item format."
        };
        Report(target, note: detail);
    }

    private bool GameHasFocus(nint target) =>
        !disposed && target != 0 && target == gameWindow && Windows.GetForegroundWindow() == target;

    private void Report(nint target, UniqueItem? item = null, string? note = null)
    {
        if (GameHasFocus(target))
            Captured?.Invoke(target, item, note);
    }

    private void UnregisterHotkey()
    {
        if (!hotkeyRegistered)
            return;

        Windows.UnregisterHotKey(messageWindow.Handle, HotkeyId);
        hotkeyRegistered = false;
    }

    public void Dispose()
    {
        disposed = true;
        if (foregroundHook != 0)
            Windows.UnhookWinEvent(foregroundHook);
        UnregisterHotkey();
        messageWindow.Dispose();
    }
}
