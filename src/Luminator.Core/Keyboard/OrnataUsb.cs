using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Luminator.Core.Engine;
using Microsoft.Win32.SafeHandles;

namespace Luminator.Core.Keyboard;

public interface IKeyboard : IDisposable
{
    /// <summary>Shows one frame: 6 x 22 cells, three bytes each (red, green, blue).</summary>
    void Show(byte[] rgb);
}

/// <summary>
/// Talks to the Razer Ornata Chroma over USB HID, without the Razer Chroma SDK: SDK 4.0.1 accepts every
/// frame and leaves the keys black.
/// </summary>
/// <remarks>
/// A command is a 90-byte feature report: status, transaction id, remaining packets (2), protocol, data
/// size, command class, command id, 80 bytes of arguments, XOR of bytes 2 to 87, reserved. Protocol facts
/// come from the OpenRazer project. Only volatile colour frames are written: nothing is stored in the keyboard.
/// </remarks>
public sealed class OrnataUsb : IKeyboard
{
    public const int FrameLength = KeyLayout.Rows * KeyLayout.Columns * 3;

    private const string DeviceId = "vid_1532&pid_021e";
    private const int ReportLength = 91; // Windows puts the report number (0) in front of the 90 bytes
    private const byte Transaction = 0x3F;
    private const double FirstLookMs = 0.5, NextLookMs = 0.3, GiveUpMs = 30;

    private readonly SafeFileHandle device;
    private readonly byte[] report = new byte[ReportLength], answer = new byte[ReportLength];
    private readonly PreciseTimer timer = new();

    private OrnataUsb(SafeFileHandle handle) => device = handle;

    /// <summary>Opens the keyboard, or returns null when it is not plugged in.</summary>
    public static OrnataUsb? TryOpen()
    {
        var hid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
        if (CM_Get_Device_Interface_List_SizeW(out int length, ref hid, null, 0) != 0) return null;
        var buffer = new char[length];
        if (CM_Get_Device_Interface_ListW(ref hid, null, buffer, length, 0) != 0) return null;

        foreach (string path in new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!path.Contains(DeviceId, StringComparison.OrdinalIgnoreCase)) continue;
            // No read or write access: Windows keeps keyboards for itself, but feature reports still go through.
            var handle = CreateFileW(path, 0, 3, 0, 3, 0, 0);
            if (!handle.IsInvalid && FeatureLength(handle) == ReportLength) return new OrnataUsb(handle);
            handle.Dispose();
        }
        return null;
    }

    public void Show(byte[] rgb)
    {
        if (rgb.Length != FrameLength) throw new ArgumentException("Wrong frame size.", nameof(rgb));
        const int rowLength = KeyLayout.Columns * 3;
        for (int row = 0; row < KeyLayout.Rows; row++)
        {
            var arguments = Begin(0x0F, 0x03, 0x47);
            arguments[2] = (byte)row;
            arguments[4] = KeyLayout.Columns - 1; // from column 0 to the last one
            rgb.AsSpan(row * rowLength, rowLength).CopyTo(arguments[5..]);
            Send();
        }
        Begin(0x0F, 0x02, 0x0C)[2] = 0x08; // display the frame just sent
        Send();
    }

    public void Dispose()
    {
        device.Dispose();
        timer.Dispose();
    }

    private Span<byte> Begin(byte commandClass, byte id, byte size)
    {
        Array.Clear(report);
        (report[2], report[6], report[7], report[8]) = (Transaction, size, commandClass, id);
        return report.AsSpan(9, 80);
    }

    /// <summary>
    /// Sends the report, then waits until the keyboard says it is done, about 1 ms later. Without the wait,
    /// the next report comes while the keyboard still works on this one, and the picture jerks.
    /// </summary>
    private void Send()
    {
        byte crc = 0;
        for (int i = 3; i < 89; i++) crc ^= report[i];
        report[89] = crc;
        if (!HidD_SetFeature(device, report, report.Length)) throw new Win32Exception();

        long start = Stopwatch.GetTimestamp();
        timer.Wait(FirstLookMs);
        while (true)
        {
            answer[0] = 0;
            if (!HidD_GetFeature(device, answer, answer.Length)) throw new Win32Exception();
            // Status 2 is done, 3 to 5 are refusals: either way the keyboard is ready for the next report.
            bool sameCommand = answer[7] == report[7] && answer[8] == report[8] && answer[11] == report[11];
            if (sameCommand && answer[1] is >= 2 and <= 5) return;
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > GiveUpMs) return; // the next frame will repair it
            timer.Wait(NextLookMs);
        }
    }

    private static int FeatureLength(SafeFileHandle handle)
    {
        if (!HidD_GetPreparsedData(handle, out nint data)) return 0;
        try
        {
            var caps = new ushort[32]; // HIDP_CAPS: usage, usage page, input, output and feature lengths, then counts
            return HidP_GetCaps(data, caps) == 0x00110000 ? caps[4] : 0;
        }
        finally { HidD_FreePreparsedData(data); }
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(out int length, ref Guid classGuid, string? deviceId, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(ref Guid classGuid, string? deviceId, [Out] char[] buffer, int length, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security, uint creation, uint flags, nint template);
    // These four return a one-byte BOOLEAN.
    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_SetFeature(SafeFileHandle device, byte[] report, int length);
    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetFeature(SafeFileHandle device, byte[] report, int length);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle device, out nint data);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(nint data, [Out] ushort[] caps);
}
