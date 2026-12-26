# Plays one plain colour per Chroma SDK method, to find out which ones reach the keys.
# powershell -NoProfile -ExecutionPolicy Bypass -File dev/test-colors.ps1 -Rounds 1
param([int]$Rounds = 1)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
public struct AppInfo {
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Title;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1024)] public string Description;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AuthorName;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AuthorContact;
  public uint SupportedDevice; public uint Category;
}
public static class M {
  const string D = "RzChromaSDK64.dll";
  [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int Init();
  [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int InitSDK(ref AppInfo a);
  [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int UnInit();
  [DllImport(D, CallingConvention = CallingConvention.Cdecl)] public static extern int CreateKeyboardEffect(int e, int[] p, IntPtr id);
  public static int InitWithInfo() {
    var a = new AppInfo { Title = "Luminator", Description = "Keyboard lighting effects", AuthorName = "local", AuthorContact = "localhost", SupportedDevice = 1, Category = 1 };
    return InitSDK(ref a);
  }
}
'@
function Get-Grid([int]$Count, [int]$Color) { $g = New-Object 'int[]' $Count; for ($i = 0; $i -lt $Count; $i++) { $g[$i] = $Color }; , $g }
function Test-Native($Name, $Init, $Effect, $Data) {
  $a = & $Init; Start-Sleep -Milliseconds 1500
  $codes = @(); try { for ($i = 0; $i -lt 12; $i++) { $codes += [M]::CreateKeyboardEffect($Effect, $Data, [IntPtr]::Zero); Start-Sleep -Milliseconds 400 } } finally { $u = [M]::UnInit() }
  "$(Get-Date -Format HH:mm:ss) $Name init=$a results=$(($codes | Select-Object -Unique) -join ',') uninit=$u"
  Start-Sleep -Milliseconds 1500
}
for ($r = 1; $r -le $Rounds; $r++) {
  Test-Native 'BLEU   Init + STATIC'     { [M]::Init() } 4 (Get-Grid 1 0xFF0000)
  Test-Native 'VERT   Init + CUSTOM'     { [M]::Init() } 2 (Get-Grid 132 0x00FF00)
  Test-Native 'VIOLET InitSDK + CUSTOM'  { [M]::InitWithInfo() } 2 (Get-Grid 132 0xFF00A0)
  $key = Get-Grid 264 0x0000FF; for ($i = 132; $i -lt 264; $i++) { $key[$i] = 0 }
  Test-Native 'ROUGE  InitSDK + CUSTOM_KEY' { [M]::InitWithInfo() } 8 $key
}
