# Layout regression check with synthetic data. No changes to the desktop profile.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$private=[Reflection.BindingFlags]'NonPublic,Instance'
$w=$t.GetConstructor($private,$null,[type[]]@([string]),$null).Invoke([object[]]@([string](Join-Path $PWD ("dist/layout-"+[Guid]::NewGuid().ToString("N")+"/options.txt"))))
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
 foreach($material in 'glass','graphite'){
 $graphite=$material -eq 'graphite'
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
 # Current normal readings with a recent spike and current warning, in both languages and themes.
 Set-ViewValue 'page' 8
 foreach($warning in $false,$true){
  $history.Clear()
  $tracker=Get-ViewValue 'connectionStatus'
  $tracker.GetType().GetMethod('Reset',$private).Invoke($tracker,$null)
  for($sampleNo=0;$sampleNo -lt 12;$sampleNo++){
   $reading=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
   $reading.At=$sample.At.AddSeconds(-4*(11-$sampleNo));$reading.Id=$sample.Id;$reading.Wifi=$true;$reading.Probe=$true
   $reading.Adapter='Local';$reading.Ip=$sample.Ip;$reading.Gateway=$sample.Gateway
   $reading.Ping=if(($warning -and $sampleNo -ge 9) -or $sampleNo -eq 6){245}else{12}
   $reading.Signal=if($warning -and $sampleNo -ge 9){32}else{76}
   $history.Add($reading)
   $tracker.GetType().GetMethod('Observe',$private).Invoke($tracker,[object[]]@($reading,$false,100))
  }
  Set-ViewValue 'now' $reading
  Set-ViewValue 'healthExpanded' $false;Set-ViewValue 'assistantExpanded' $false
  Invoke-ViewAction 'Draw'
  foreach($width in 600,614){
   $height=if($width -eq 600){355}else{392};Measure-View $w.Content $width $height
   if((Get-ViewValue 'view').ScrollableHeight -gt 0.5){throw "Default diagnostics scrolls at $width x $height, warning=$warning"}
   if((Get-ViewValue 'healthDetailsToggle').ActualWidth -lt 40 -or (Get-ViewValue 'healthHelperToggle').ActualWidth -lt 40){throw 'Diagnostics actions clipped'}
  }
 }
 Invoke-ViewButton (Get-ViewValue 'healthDetailsToggle');Measure-View $w.Content 600 355
 if(!(Get-ViewValue 'healthExpanded') -or $null -eq (Get-ViewValue 'healthCopy')){throw 'Details report action missing'}
 $checks=Get-ViewValue 'healthMoreChecks';$toggle=[Windows.Media.VisualTreeHelper]::GetChild($checks,0).Children[0]
 $toggle.IsChecked=$true;Measure-View $w.Content 600 355
 if(!$checks.IsExpanded -or $checks.Content.ActualHeight -le 0){throw 'Other checks did not open'}
 $toggle.IsChecked=$false;if($checks.IsExpanded){throw 'Other checks did not close'}
 Invoke-ViewButton (Get-ViewValue 'healthHelperToggle');Measure-View $w.Content 600 355
 if(!(Get-ViewValue 'assistantExpanded') -or (Get-ViewValue 'healthExpanded') -or $null -eq (Get-ViewValue 'assistantAction')){throw 'Optional helper did not open exclusively'}
 Invoke-ViewButton (Get-ViewValue 'healthHelperToggle');Measure-View $w.Content 600 355
 if((Get-ViewValue 'assistantExpanded') -or (Get-ViewValue 'view').ScrollableHeight -gt 0.5){throw 'Helper did not collapse to compact view'}
 $history.Clear();foreach($i in 1..16){$history.Add($sample)};Set-ViewValue 'now' $sample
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
   if((Get-ViewValue 'miniPinButton').ActualWidth -ne 28){throw 'Pin size changed'}
   if($k -eq 4){
    $panel=Get-ViewValue 'lanPanel'
    $needed=($panel.Children | ForEach-Object { $_.DesiredSize.Height } | Measure-Object -Sum).Sum
    if($needed -gt $panel.ActualHeight){throw 'Network panel clipped'}
   }
   if($height -eq 0){$height=$mini.ActualHeight}
   if($height -ne $mini.ActualHeight -or $height -gt 230){throw 'Inconsistent mini height'}
   if((Get-ViewValue 'miniPlot').ActualWidth -lt 55){throw 'Mini chart clipped'}
  }
 }
 Write-Output "Passed $locale, theme $material, light $light, 3 widths, 4 metrics, normal/warning diagnostics, details/helper, 5 tabs, pin + metric toggle, mini height $height"
 }
 }
}
