# Exercise WPF animations on isolated surfaces, without starting the network monitor.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$w=[Activator]::CreateInstance($t,$true)
$private=[Reflection.BindingFlags]'NonPublic,Instance'
function Set-ViewValue($name,$value){$t.GetField($name,$private).SetValue($w,$value)}
function Get-ViewValue($name){$t.GetField($name,$private).GetValue($w)}
function Invoke-ViewAction([string]$name,[object[]]$values=@()){$t.GetMethod($name,$private).Invoke($w,$values)}
function Wait-Frame([int]$ms){
 $loop=[Windows.Threading.DispatcherFrame]::new()
 $timer=[Windows.Threading.DispatcherTimer]::new()
 $timer.Interval=[TimeSpan]::FromMilliseconds($ms)
 $timer.add_Tick({$timer.Stop();$loop.Continue=$false})
 $timer.Start()
 [Windows.Threading.Dispatcher]::PushFrame($loop)
}
function New-TestSurface([int]$width){
 $s=[Windows.Window]::new()
 $s.WindowStyle='None';$s.ResizeMode='NoResize';$s.ShowActivated=$false;$s.ShowInTaskbar=$false
 $s.Left=-16000;$s.Top=-16000;$s.Width=$width;$s.SizeToContent='Height'
 return $s
}
function Get-ChartPixels($chart){
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$chart.ActualWidth,126,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $visual=[Windows.Media.DrawingVisual]::new()
 $ctx=$visual.RenderOpen()
 $ctx.DrawRectangle([Windows.Media.VisualBrush]::new($chart),$null,[Windows.Rect]::new($chart.RenderSize))
 $ctx.Close()
 $bmp.Render($visual)
 $pixels=[byte[]]::new(4*100*96)
 $bmp.CopyPixels([Windows.Int32Rect]::new($bmp.PixelWidth-110,4,100,96),$pixels,400,0)
 # Compare coverage, allowing subpixel rounding at antialiased edges.
 $coverage=0
 for($i=3;$i -lt $pixels.Length;$i+=4){$coverage+=$pixels[$i]}
 return $coverage
}
Set-ViewValue 'previewOnly' $true
Set-ViewValue 'reduceMotion' $false
Set-ViewValue 'firstRun' $false
$history=$t.GetField('history',$private).GetValue($w)
foreach($i in 1..60){
 $sample=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
 $sample.Id='example';$sample.Probe=$true;$sample.Wifi=$true;$sample.Signal=82
 $sample.At=([datetime]'2026-03-01').AddSeconds($i)
 $sample.Ping=5+($i%11);$sample.Down=25+($i%8)
 $history.Add($sample)
}
Set-ViewValue 'now' $sample
Invoke-ViewAction 'Draw'
$frame=$w.Content.Children[0]
Invoke-ViewAction 'DrawView' @($true)
if($frame -ne $w.Content.Children[0]){throw 'Sample replaced window controls'}
$main=New-TestSurface 614
$mini=New-TestSurface 304
try{
 $tree=$w.Content;$w.Content=$null;$main.Content=$tree;$main.Show()
 $mini.Content=Invoke-ViewAction 'MiniBody'
 Set-ViewValue 'mini' $mini
 Invoke-ViewAction 'RefreshMini'
 $mini.Show()
 Wait-Frame 120
 $close=$t.GetMethod('FindTaggedButton',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,[object[]]@($frame,'close'))
 if(!$close){throw 'Missing close button'}
 if($close.Width -ne 28 -or $close.Cursor -ne [Windows.Input.Cursors]::Arrow){throw 'Caption geometry'}
 Invoke-ViewAction 'HoverWash' @($close,$true)
 Wait-Frame 245
 if($close.Content.Children[1].Opacity -lt .99){throw 'Close hover failed'}
 Invoke-ViewAction 'HoverWash' @($close,$false)
 Wait-Frame 245
 if($close.Content.Children[1].Opacity -gt .01){throw 'Close hover stuck'}
 $plot=Get-ViewValue 'currentPlot'
 $still=Get-ChartPixels $plot
 if($t.GetProperty('MotionEnabled',$private).GetValue($w)){
  Invoke-ViewAction 'TracePlot' @($plot)
  Wait-Frame 55
  if((Get-ChartPixels $plot) -ge $still*.5){throw 'Chart reveal did not start'}
  Wait-Frame 740
  if([Math]::Abs((Get-ChartPixels $plot)-$still) -gt $still*.005){throw 'Chart differs after reveal'}
  $key=@(Get-ViewValue 'tiles')[1]
  Invoke-ViewAction 'MoveButton' @($key,[double].965)
  Wait-Frame 115
  if($key.RenderTransform.Value.M11 -ge 1){throw 'Missing press'}
  Invoke-ViewAction 'MoveButton' @($key,[double]1)
  Wait-Frame 205
  if(!$key.RenderTransform.Value.IsIdentity){throw 'Button did not settle'}
  Invoke-ViewAction 'AnimateDock' @($true)
  Wait-Frame 85
  if($mini.Content.RenderTransform.Value.IsIdentity){throw 'Missing mini transition'}
  Invoke-ViewAction 'Collapse' @($false)
  Wait-Frame 65
  Set-ViewValue 'closingFold' $false
  Invoke-ViewAction 'AnimateDock' @($true)
  Wait-Frame 310
  if(!$mini.IsVisible -or !$mini.Content.RenderTransform.Value.IsIdentity){throw 'Interrupted transition failed'}
  Invoke-ViewAction 'Collapse' @($false)
  Wait-Frame 230
  if($mini.IsVisible){throw 'Mini remained visible'}
  Write-Output 'Chart, press, mini reversal and hide passed'
 }else{Write-Output 'Windows disabled animation. Testing reduced motion only.'}
 Set-ViewValue 'reduceMotion' $true
 Invoke-ViewAction 'TracePlot' @($plot)
 Wait-Frame 45
 if([Math]::Abs((Get-ChartPixels $plot)-$still) -gt $still*.005){throw 'Unexpected motion'}
 Write-Output 'Reduced motion passed'
}finally{$mini.Close();$main.Close()}
