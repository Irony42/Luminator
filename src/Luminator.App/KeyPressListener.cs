using System.Runtime.InteropServices;
using System.Windows.Interop;
using Luminator.Core.Keyboard;

namespace Luminator.App;

/// <summary>
/// Tells which keys go down, in any program, for the effects that react to typing. Only the place of the
/// key is used, to light it: nothing is kept, written or sent. It listens only while an effect needs it.
/// </summary>
/// <remarks>Raw Input rather than a keyboard hook: Windows does not wait for us, so typing never slows down.</remarks>
internal sealed class KeyPressListener : IDisposable
{
    private const int InputMessage = 0x00FF, RawInputCommand = 0x10000003, KeyboardType = 1;
    private const uint InputSink = 0x100, Remove = 0x1;
    private static readonly nint MessageOnly = -3;

    private readonly HwndSource window;
    private readonly HashSet<Key> down = [];
    private readonly Action<Key> pressed;
    private bool listening;

    public KeyPressListener(Action<Key> pressed)
    {
        this.pressed = pressed;
        window = new HwndSource(new HwndSourceParameters("Luminator keys") { ParentWindow = MessageOnly, WindowStyle = 0 });
        window.AddHook(OnMessage);
    }

    public bool Listening
    {
        get => listening;
        set
        {
            if (value == listening) return;
            var device = new RawInputDevice { UsagePage = 1, Usage = 6, Flags = value ? InputSink : Remove, Target = value ? window.Handle : 0 };
            if (!RegisterRawInputDevices([device], 1, Marshal.SizeOf<RawInputDevice>())) return;
            listening = value;
            down.Clear();
        }
    }

    public void Dispose()
    {
        Listening = false;
        window.Dispose();
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != InputMessage) return 0;
        int size = Marshal.SizeOf<RawKeyboardInput>();
        if (GetRawInputData(lParam, RawInputCommand, out var input, ref size, Marshal.SizeOf<RawInputHeader>()) <= 0) return 0;
        if (input.Header.Type != KeyboardType) return 0;

        bool released = (input.Flags & 1) != 0;
        int scanCode = input.MakeCode | ((input.Flags & 2) != 0 ? 0xE000 : 0);
        if ((input.Flags & 4) != 0 || KeyLayout.FromScanCode(scanCode) is not { } key) return 0;
        if (released) down.Remove(key);
        else if (down.Add(key)) pressed(key); // a held key repeats: count it once
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice { public ushort UsagePage, Usage; public uint Flags; public nint Target; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader { public int Type, Size; public nint Device, WParam; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboardInput
    {
        public RawInputHeader Header;
        public ushort MakeCode, Flags, Reserved, VirtualKey;
        public uint Message, ExtraInformation;
        private readonly ulong padding; // RAWINPUT is as large as its mouse variant
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, int count, int size);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetRawInputData(nint input, int command, out RawKeyboardInput data, ref int size, int headerSize);
}
