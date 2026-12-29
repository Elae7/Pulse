$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path "$fw\csc.exe")){$fw=Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'}
New-Item -ItemType Directory -Force dist|Out-Null
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(128,128)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(128,128),[Drawing.Color]::FromArgb(93,193,255),[Drawing.Color]::FromArgb(99,47,215))
$shape=[Drawing.Drawing2D.GraphicsPath]::new()
$shape.AddArc(2,2,56,56,180,90)
$shape.AddArc(70,2,56,56,270,90)
$shape.AddArc(70,70,56,56,0,90)
$shape.AddArc(2,70,56,56,90,90)
$shape.CloseFigure()
$g.FillPath($brush,$shape)
$pen=[Drawing.Pen]::new([Drawing.Color]::White,10)
$pen.LineJoin='Round'
$pen.StartCap='Round'
$pen.EndCap='Round'
$g.DrawLines($pen,[Drawing.Point[]]@('19,68','39,68','52,31','73,96','85,52','93,68','110,68'))
$png=[IO.MemoryStream]::new()
$b.Save($png,[Drawing.Imaging.ImageFormat]::Png)
$icon=[IO.BinaryWriter]::new([IO.File]::Create("$PWD\dist\Pulse.ico"))
$icon.Write([byte[]](0,0,1,0,1,0,128,128,0,0,1,0,32,0))
$icon.Write([int]$png.Length)
$icon.Write([int]22)
$icon.Write($png.ToArray())
$icon.Dispose()
$g.Dispose()
$b.Dispose()
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fw\WPF\$_.dll"}
& "$fw\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /win32icon:dist\Pulse.ico /win32manifest:src\app.manifest /out:dist\Pulse.exe /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll @refs src\*.cs
if($LASTEXITCODE){throw 'Compilation failed'}
Get-FileHash dist\Pulse.exe|Format-List Hash,Path