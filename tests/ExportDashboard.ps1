# Render the desktop demo states from the production WPF views and synthetic readings.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$type=$assembly.GetType('Pulse.MainWindow')
$w=[Activator]::CreateInstance($type,$true)
$internal=[Reflection.BindingFlags]'Instance,NonPublic'
function Set-DashboardState($field,$value){$type.GetField($field,$internal).SetValue($w,$value)}
Set-DashboardState 'previewOnly' $true
$assembly.GetType("Pulse.Locale").GetField("Choice",[Reflection.BindingFlags]"NonPublic,Static").SetValue($null,"ru")
$preview=Join-Path $PWD 'dist/screens'
$result=$type.GetMethod('Preview',$internal).Invoke($w,@([string]$preview))
if($result -ne 0){throw 'Preview failed'}
Set-DashboardState 'page' 0
Set-DashboardState 'light' $false
Set-DashboardState 'winter' $false
Set-DashboardState 'minutes' 5
Set-DashboardState 'graphite' $false
# Restore the same readings as the overview before the incident examples.
$history=$type.GetField('history',$internal).GetValue($w)
foreach($j in 27,43,44){
 $history[$j].Ping=14+[Math]::Round(5*[Math]::Sin($j*.9))+$j%3
 $history[$j].Signal=81+$j%6
}
$size=[Windows.Size]::new(960,594)
foreach($i in 2,3){
 Set-DashboardState 'mode' $i
 $type.GetMethod('Draw',$internal).Invoke($w,$null)
 $el=$w.Content
 $el.Measure($size)
 $el.Arrange([Windows.Rect]::new($size))
 $el.UpdateLayout()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(960,594,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $layer=[Windows.Media.DrawingVisual]::new()
 $dc=$layer.RenderOpen()
 $dc.DrawRectangle($w.Background,$null,[Windows.Rect]::new($size))
 $dc.Close()
 $bmp.Render($layer)
 $bmp.Render($el)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
 $name=if($i -eq 2){'receive'}else{'send'}
 $file=[IO.File]::Create((Join-Path $PWD "docs/$name.png"))
 try{$encoder.Save($file)}finally{$file.Dispose()}
}
