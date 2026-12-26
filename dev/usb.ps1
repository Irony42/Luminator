# Bridge between dev/play.mjs and the keyboard, over USB.
# Reads one frame per line on stdin: 132 colours (6 rows x 22 columns), 6 hex digits each, RRGGBB.
#
# While it runs, an empty Chroma SDK session makes Synapse stop drawing its own effect: otherwise both
# would write to the keys. Synapse takes the keyboard back as soon as stdin closes.
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $PSScriptRoot 'OrnataUsb.cs')
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SynapseHold {
  [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)] static extern int Init();
  [DllImport("RzChromaSDK64.dll", CallingConvention = CallingConvention.Cdecl)] static extern int UnInit();
  public static bool Take() { try { return Init() == 0; } catch (DllNotFoundException) { return false; } }
  public static void Release() { UnInit(); }
}
'@
$keyboard = [OrnataUsb]::Open()
$held = [SynapseHold]::Take()
$frames = 0
try {
  Start-Sleep -Milliseconds 1500 # Synapse steps back about one second after the session opens
  "synapse on hold: $held"
  'ready'
  $rgb = New-Object 'byte[]' 396
  while ($null -ne ($line = [Console]::In.ReadLine())) {
    if ($line.Length -ne 792) { continue }
    for ($i = 0; $i -lt 396; $i++) { $rgb[$i] = [Convert]::ToByte($line.Substring($i * 2, 2), 16) }
    $keyboard.Show($rgb)
    $frames++
  }
} finally {
  "frames shown: $frames"
  if ($held) { [SynapseHold]::Release() }
  $keyboard.Dispose()
}
