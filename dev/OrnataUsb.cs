// Talks to the Razer Ornata Chroma over USB HID, without the Razer Chroma SDK.
// C# 5 on purpose: Windows PowerShell compiles this file with Add-Type.
//
// A command is a 90-byte feature report:
//   0 status | 1 transaction id | 2-3 remaining packets | 4 protocol | 5 data size
//   6 command class | 7 command id | 8-87 arguments | 88 XOR of bytes 2 to 87 | 89 reserved
// Protocol facts come from the OpenRazer project (https://github.com/openrazer/openrazer).
//
// Only volatile colour frames are written: nothing is stored in the keyboard.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

public sealed class OrnataUsb : IDisposable {
  public const int Rows = 6, Columns = 22;
  const int ReportLength = 91; // Windows puts the report number (0) in front of the 90 bytes
  const byte Transaction = 0x3F;

  [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
  static extern int CM_Get_Device_Interface_List_SizeW(out int length, ref Guid classGuid, string deviceId, int flags);
  [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
  static extern int CM_Get_Device_Interface_ListW(ref Guid classGuid, string deviceId, char[] buffer, int length, int flags);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
  [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle device, byte[] report, int length);
  [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetFeature(SafeFileHandle device, byte[] report, int length);
  [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);
  [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
  [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, ushort[] caps);

  readonly SafeFileHandle device;
  public string Path { get; private set; }

  OrnataUsb(SafeFileHandle handle, string path) { device = handle; Path = path; }

  public static OrnataUsb Open() {
    var hid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
    int length;
    if (CM_Get_Device_Interface_List_SizeW(out length, ref hid, null, 0) != 0) throw new InvalidOperationException("Cannot list the HID devices.");
    var buffer = new char[length];
    if (CM_Get_Device_Interface_ListW(ref hid, null, buffer, length, 0) != 0) throw new InvalidOperationException("Cannot list the HID devices.");
    foreach (var path in new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)) {
      if (path.IndexOf("vid_1532&pid_021e", StringComparison.OrdinalIgnoreCase) < 0) continue;
      // No read or write access: Windows keeps keyboards and mice for itself, but feature reports still go through.
      var handle = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
      if (!handle.IsInvalid && FeatureLength(handle) == ReportLength) return new OrnataUsb(handle, path);
      handle.Dispose();
    }
    throw new InvalidOperationException("No Razer Ornata Chroma control interface found.");
  }

  static int FeatureLength(SafeFileHandle handle) {
    IntPtr data;
    if (!HidD_GetPreparsedData(handle, out data)) return 0;
    try {
      var caps = new ushort[32]; // HIDP_CAPS: usage, usage page, input, output, feature lengths, then counts
      return HidP_GetCaps(data, caps) == 0x00110000 ? caps[4] : 0;
    } finally { HidD_FreePreparsedData(data); }
  }

  static byte[] Command(byte commandClass, byte id, byte size, byte[] arguments) {
    var report = new byte[ReportLength];
    report[2] = Transaction; report[6] = size; report[7] = commandClass; report[8] = id;
    Array.Copy(arguments, 0, report, 9, arguments.Length);
    byte crc = 0;
    for (int i = 3; i < 89; i++) crc ^= report[i];
    report[89] = crc;
    return report;
  }

  void Send(byte[] report) {
    if (!HidD_SetFeature(device, report, report.Length)) throw new Win32Exception();
  }

  /// <summary>Sends a command and returns its answer: status first (2 is success), then the arguments.</summary>
  public byte[] Ask(byte commandClass, byte id, byte size, params byte[] arguments) {
    for (int attempt = 0; attempt < 5; attempt++) {
      Send(Command(commandClass, id, size, arguments));
      for (int wait = 0; wait < 10; wait++) {
        Thread.Sleep(2);
        var answer = new byte[ReportLength];
        if (!HidD_GetFeature(device, answer, answer.Length)) throw new Win32Exception();
        if (answer[7] != commandClass || answer[8] != id) break; // Synapse spoke in between: ask again
        if (answer[1] == 1) continue; // busy
        var result = new byte[81];
        result[0] = answer[1];
        Array.Copy(answer, 9, result, 1, 80);
        return result;
      }
    }
    return new byte[] { 0xFF };
  }

  /// <summary>Shows one frame: Rows x Columns colours, three bytes each (red, green, blue).</summary>
  public void Show(byte[] rgb) {
    if (rgb.Length != Rows * Columns * 3) throw new ArgumentException("Wrong frame size.");
    for (int row = 0; row < Rows; row++) {
      var arguments = new byte[5 + Columns * 3];
      arguments[2] = (byte)row; arguments[4] = Columns - 1; // first column 0, last column 21
      Array.Copy(rgb, row * Columns * 3, arguments, 5, Columns * 3);
      Send(Command(0x0F, 0x03, 0x47, arguments));
    }
    Send(Command(0x0F, 0x02, 0x0C, new byte[] { 0, 0, 8 })); // display the frame just sent
  }

  public void Fill(byte red, byte green, byte blue) {
    var rgb = new byte[Rows * Columns * 3];
    for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = red; rgb[i + 1] = green; rgb[i + 2] = blue; }
    Show(rgb);
  }

  public void Dispose() { device.Dispose(); }
}
