# Builds BinCompare.exe from src\BinCompare.cs using the C# compiler that ships with Windows.
$root = Split-Path $PSScriptRoot -Parent
$ico  = Join-Path $PSScriptRoot 'BinCompare.ico'

if (-not (Test-Path $ico)) {
  Add-Type -AssemblyName System.Drawing
  $bmp = New-Object Drawing.Bitmap 256,256
  $g = [Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode = 'AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
  function New-Round($x,$y,$w,$h,$r){ $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x,$y,$r,$r,180,90); $p.AddArc($x+$w-$r,$y,$r,$r,270,90); $p.AddArc($x+$w-$r,$y+$h-$r,$r,$r,0,90); $p.AddArc($x,$y+$h-$r,$r,$r,90,90); $p.CloseFigure(); $p }
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#12161d'))), (New-Round 8 8 240 240 56))
  $grey = '#39424f'; $red = '#ff6b6b'; $green = '#5fdc8c'; $blue = '#35a7ff'
  for ($r = 0; $r -lt 4; $r++) { for ($c = 0; $c -lt 4; $c++) {
    $left = $c -lt 2
    $col = $grey
    if (($r -eq 1 -and ($c -eq 1 -or $c -eq 3)) -or ($r -eq 2 -and ($c -eq 0 -or $c -eq 2))) { $col = $(if ($left) { $red } else { $green }) }
    $x = 40 + $c*42 + $(if ($left) { 0 } else { 14 }); $y = 50 + $r*42
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($col))), (New-Round $x $y 32 32 10))
  } }
  $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($blue))), 127, 44, 3, 168)
  $g.Dispose()
  $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $png = $ms.ToArray()
  $fs = [IO.File]::Create($ico); $bw = New-Object IO.BinaryWriter $fs
  $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
  $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
  $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$png.Length); $bw.Write([uint32]22)
  $bw.Write($png); $bw.Close()
}

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/out:$(Join-Path $root 'BinCompare.exe')" "/win32icon:$ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll (Join-Path $PSScriptRoot 'BinCompare.cs')
if ($LASTEXITCODE -eq 0) { "Built $(Join-Path $root 'BinCompare.exe')" } else { "BUILD FAILED" }