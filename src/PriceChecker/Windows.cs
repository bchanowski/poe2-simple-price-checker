using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace PriceChecker;

internal static class Windows
{
    public const int HotkeyMessage = 0x0312;
    public const int HotkeyAlreadyRegistered = 1409;
    public static readonly nint MessageOnlyWindow = new(-3);
    public const uint ShiftNoRepeat = 0x4004;
    public const uint EKey = 'E';
    public const uint ForegroundEvent = 0x0003;

    private const int ShiftKey = 0x10;
    private const ushort ControlKey = 0x11;
    private const int AltKey = 0x12;
    private const int LeftWindowsKey = 0x5B;
    private const int RightWindowsKey = 0x5C;
    private const uint KeyUp = 0x0002;
    private const uint ScanCode = 0x0008;
    private const uint VirtualKeyToScanCode = 0;

    public delegate void WinEventCallback(nint hook, uint type, nint window, int objectId,
        int childId, uint threadId, uint eventTime);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(nint window, StringBuilder buffer, int capacity);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint module,
        WinEventCallback callback, uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(nint hook);

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    private static extern nint GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyExW")]
    private static extern uint MapVirtualKeyEx(uint key, uint mapType, nint keyboardLayout);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);

    public static bool CopyKeysAreClear() =>
        !IsDown(ShiftKey) && !IsDown(ControlKey) && !IsDown(AltKey) &&
        !IsDown(LeftWindowsKey) && !IsDown(RightWindowsKey) && !IsDown('C') && !IsDown((int)EKey);

    private static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    public static async Task<bool> SendCopyAsync(nint target)
    {
        var thread = GetWindowThreadProcessId(target, out _);
        if (thread == 0)
            return false;

        var layout = GetKeyboardLayout(thread);
        var control = (ushort)MapVirtualKeyEx(ControlKey, VirtualKeyToScanCode, layout);
        var c = (ushort)MapVirtualKeyEx('C', VirtualKeyToScanCode, layout);
        if (control == 0 || c == 0 || GetForegroundWindow() != target || !CopyKeysAreClear())
            return false;

        var pressed = SendKeys([Key(control, 0), Key(c, 0)]);
        if (pressed == 0)
            return false;

        try
        {
            // Leave time for a game polling the keyboard to observe the chord.
            if (pressed == 2)
                await Task.Delay(50);
        }
        finally
        {
            // Release every key we pressed, even if the foreground window changes.
            SendKeys(pressed == 2 ? [Key(c, KeyUp), Key(control, KeyUp)] : [Key(control, KeyUp)]);
        }

        return pressed == 2;
    }

    private static uint SendKeys(Input[] inputs) =>
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());

    private static Input Key(ushort scanCode, uint flags) => new()
    {
        Type = 1,
        Data = new() { Keyboard = new() { ScanCode = scanCode, Flags = ScanCode | flags } }
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        // The native INPUT union is sized by its largest member, MOUSEINPUT.
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }
}
