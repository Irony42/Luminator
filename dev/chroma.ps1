# Bridge between dev/play.mjs and the native Razer Chroma SDK.
# Reads one frame per line on stdin: 132 colours (6 rows x 22 columns), 8 hex digits each, 0x00BBGGRR.
# The keyboard goes back to Synapse as soon as stdin closes.
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

public static class ChromaBridge {
  [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)] static extern int Init();
  [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)] static extern int UnInit();
  [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)]
  static extern int CreateKeyboardEffect(int effect, int[] param, IntPtr effectId);
  const int CustomEffect = 2, Cells = 132;

  public static void Run() {
    int init = Init();
    Console.WriteLine("init " + init);
    if (init != 0) return;
    var results = new SortedDictionary<int, int>();
    try {
      Thread.Sleep(1500); // the SDK grants access about one second after Init
      Console.WriteLine("ready");
      var grid = new int[Cells];
      string line;
      while ((line = Console.In.ReadLine()) != null) {
        if (line.Length != Cells * 8) continue;
        for (int i = 0; i < Cells; i++) grid[i] = int.Parse(line.Substring(i * 8, 8), NumberStyles.HexNumber);
        int r = CreateKeyboardEffect(CustomEffect, grid, IntPtr.Zero);
        int n; results.TryGetValue(r, out n); results[r] = n + 1;
      }
    } finally {
      foreach (var r in results) Console.WriteLine("result " + r.Key + ": " + r.Value + " frames");
      Console.WriteLine("uninit " + UnInit());
    }
  }
}
'@
[ChromaBridge]::Run()
