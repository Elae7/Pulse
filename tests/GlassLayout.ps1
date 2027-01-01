# Layout regression check with synthetic data. No changes to the desktop profile.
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
function Measure-View($root,[double]$width,[double]$height) {
 $size=[Windows.Size]::new($width,$height)
 $root.Measure($size)
 $root.Arrange([Windows.Rect]::new($size))
 $root.UpdateLayout()
}
function Invoke-ViewButton($button) {
 $button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))
}
Set-ViewValue 'previewOnly' $true
Set-ViewValue 'winter' $false
$sample=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
$sample.Ip='192.0.2.2'
$sample.Gateway='192.0.2.1'
$sample.Id='example'
$sample.Adapter='Local'
$sample.Wifi=$true
$sample.Probe=$true
$sample.Ping=120
$sample.Down=1250.46
$sample.Up=135.2
$sample.Signal=76
Set-ViewValue 'now' $sample
# PowerShell enumerates empty lists, so retrieve the collection directly.
$history=$t.GetField('history',$private).GetValue($w)
foreach($i in 1..16){$history.Add($sample)}
foreach($locale in "ru","en"){
 $a.GetType("Pulse.Locale").GetField("Choice",[Reflection.BindingFlags]"NonPublic,Static").SetValue($null,$locale)
 foreach($material in 'glass','graphite','studio'){
 $graphite=$material -eq 'graphite'
 Set-ViewValue 'studio' ($material -eq 'studio')
 Set-ViewValue 'graphite' $graphite
 Set-ViewValue 'reduceMotion' $graphite
 foreach($light in $false,$true){
 Set-ViewValue 'light' $light
 foreach($width in 600,614,960){
  Set-ViewValue 'page' 0
  Invoke-ViewAction 'Draw'
  foreach($index in 0..3){
   Measure-View $w.Content $width 392
   $cards=@(Get-ViewValue 'tiles')
   if($cards.Count -ne 4 -or $cards[$index].ActualWidth -lt 120){throw 'Metric card clipped'}
   Invoke-ViewButton $cards[$index]
   Measure-View $w.Content $width 392
   if((Get-ViewValue 'mode') -ne $index+1){throw 'Unexpected active metric'}
   $chart=Get-ViewValue 'currentPlot'
   if($chart.ActualWidth -lt 340 -or $chart.ActualHeight -lt 120){throw 'Chart clipped'}
  }
 }
 $mini=Invoke-ViewAction 'MiniBody'
 $height=0
 foreach($k in 0..4){
  $keys=@(Get-ViewValue 'modeKeys')
  Invoke-ViewButton $keys[$k]
  foreach($pin in 1..2){
   Invoke-ViewButton (Get-ViewValue 'miniPinButton')
   Invoke-ViewButton (Get-ViewValue 'pulseKey')
   $mini.Measure([Windows.Size]::new(304,[double]::PositiveInfinity))
   Measure-View  $mini 304 $mini.DesiredSize.Height
   if($height -eq 0){$height=$mini.ActualHeight}
   if($height -ne $mini.ActualHeight -or $height -gt 230){throw 'Inconsistent mini height'}
   if((Get-ViewValue 'miniPlot').ActualWidth -lt 55){throw 'Mini chart clipped'}
  }
 }
 Write-Output "Passed $locale, theme $material, light $light, 3 widths, 4 metrics, 5 tabs, pin + metric toggle, mini height $height"
 }
 }
}
