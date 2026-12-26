# Draws src/Luminator.App/Assets/luminator.ico: a dark key lit from below.
Add-Type -AssemblyName System.Drawing
function New-RoundRect([single]$X, [single]$Y, [single]$W, [single]$H, [single]$R) {
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = 2 * $R
  $p.AddArc($X, $Y, $d, $d, 180, 90); $p.AddArc($X + $W - $d, $Y, $d, $d, 270, 90)
  $p.AddArc($X + $W - $d, $Y + $H - $d, $d, $d, 0, 90); $p.AddArc($X, $Y + $H - $d, $d, $d, 90, 90); $p.CloseFigure(); $p
}
$images = foreach ($s in 16, 20, 24, 32, 48, 64, 128, 256) {
  $bitmap = New-Object Drawing.Bitmap $s, $s; $g = [Drawing.Graphics]::FromImage($bitmap); $g.SmoothingMode = 'AntiAlias'
  $rect = New-Object Drawing.RectangleF 0, 0, $s, $s
  $light = New-Object Drawing.Drawing2D.LinearGradientBrush $rect, ([Drawing.Color]::FromArgb(0, 225, 190)), ([Drawing.Color]::FromArgb(40, 90, 255)), 60
  $g.FillPath($light, (New-RoundRect ($s * .03) ($s * .03) ($s * .94) ($s * .94) ($s * .2)))
  $cap = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(20, 20, 24))
  $g.FillPath($cap, (New-RoundRect ($s * .15) ($s * .13) ($s * .7) ($s * .68) ($s * .12)))
  $pen = New-Object Drawing.Pen $light, ([Math]::Max(1.6, $s * .1)); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
  $g.DrawLines($pen, [Drawing.PointF[]]@((New-Object Drawing.PointF ($s * .39), ($s * .28)), (New-Object Drawing.PointF ($s * .39), ($s * .64)), (New-Object Drawing.PointF ($s * .64), ($s * .64))))
  $g.Dispose(); $m = New-Object IO.MemoryStream; $bitmap.Save($m, [Drawing.Imaging.ImageFormat]::Png); [pscustomobject]@{ Size = $s; Bytes = $m.ToArray() }
}
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count); $offset = 6 + 16 * $images.Count
foreach ($i in $images) { $b = [byte]($i.Size % 256); $w.Write($b); $w.Write($b); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i.Bytes.Length); $w.Write([uint32]$offset); $offset += $i.Bytes.Length }
foreach ($i in $images) { $w.Write($i.Bytes) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\Luminator.App\Assets\luminator.ico'), $out.ToArray())
