$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$private=[Reflection.BindingFlags]'NonPublic,Instance'
$w=$t.GetConstructor($private,$null,[type[]]@([string]),$null).Invoke([object[]]@([string](Join-Path $PWD ("dist/lan-test-"+[Guid]::NewGuid().ToString("N")+"/options.txt"))))
function Set-Field($name,$value){$t.GetField($name,$private).SetValue($w,$value)}
function Call([string]$name,[object[]]$values=@()){$m=$t.GetMethod($name,$private);if(!$m){$m=$t.GetMethod($name,[Reflection.BindingFlags]"NonPublic,Static")};if(!$m){throw "Missing method: $name"};$m.Invoke($w,$values)}
function FindButton($root,$tag){Call 'FindTaggedButton' @($root,$tag)}
function Click($button){$button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))}
function Layout($root,[double]$width,[double]$height){$size=[Windows.Size]::new($width,$height);$root.Measure($size);$root.Arrange([Windows.Rect]::new($size));$root.UpdateLayout()}
Set-Field 'previewOnly' $true
Set-Field 'winter' $false
Set-Field 'firstRun' $false
$sample=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
$sample.At=[DateTime]::Now
$sample.Ip='10.254.77.10';$sample.Gateway='10.254.77.1';$sample.Mask='255.255.255.0';$sample.Id='synthetic';$sample.Adapter='Fixture';$sample.Probe=$true;$sample.Ping=18
$dType=$a.GetType('Pulse.Device')
$d=$dType.GetConstructor([type[]]@([string],[string],[string],[string],[bool])).Invoke([object[]]@('10.254.77.20','02:00:00:00:01:20','Synthetic phone','Cached',$true))
$d.Recent=$true
$sample.Devices.Add($d)
Set-Field 'now' $sample
foreach($lang in 'ru','en'){
 $a.GetType('Pulse.Locale').GetField('Choice',[Reflection.BindingFlags]'NonPublic,Static').SetValue($null,$lang)
 foreach($light in $false,$true){
  Set-Field 'light' $light
  foreach($graphite in $false,$true){
   Set-Field 'graphite' $graphite
   Call 'ClearWatch'
   Set-Field 'page' 0
   Call 'Draw'
   Layout $w.Content 600 355
   Click (FindButton $w.Content 'nav-network')
   Layout $w.Content 600 355
   $row=FindButton $w.Content ('network-device-'+$d.Ip+'/'+$d.Mac)
   if($null -eq $row){throw 'Synthetic cached row missing'}
   Click $row
   Layout $w.Content 600 355
   foreach($tag in 'network-check','network-pin','network-details'){
    $btn=FindButton $w.Content $tag
    if($null -eq $btn -or $btn.ActualWidth -le 50){throw "Missing/clipped device control: $tag"}
   }
   if($lang -eq 'en' -and (Call 'DeviceState' @($d)) -ne 'Not checked'){throw 'Cached record misrepresented'}
   Set-Field 'watchAt' ([DateTime]::Now)
   Set-Field 'watchDelay' $null;Set-Field 'watchMeasured' $true
   if($lang -eq 'en' -and (Call 'DeviceState' @($d)) -notmatch '^No reply'){throw 'No reply state misrepresented'}
   Set-Field 'watchAt' ([DateTime]::MinValue)
   $p=[Windows.Controls.StackPanel]::new()
   $popup=[Windows.Window]::new()
   Call 'FillDeviceInfo' @($d,$popup,$p,$false)
   Layout $p 460 340
   $advanced=$p.Children|Where-Object Tag -eq 'device-technical'
   if(!$advanced -or $advanced.IsExpanded){throw 'Technical details should be collapsed'}
   $field=($p.Children|Where-Object {$_ -is [Windows.Controls.Grid]}).Children|Where-Object Tag -eq 'device-name'
   if(!$field -or ![Windows.Automation.AutomationProperties]::GetName($field)){throw 'Device naming field missing accessible label'}
   $advanced.IsExpanded=$true;Layout $p 460 580
   if(!$advanced.IsExpanded -or $advanced.Content.ActualHeight -le 0){throw 'Technical details failed to expand'}
   Set-Field 'discoveryPhase' 'profile-failed'
   Call 'Draw'
   Layout $w.Content 600 355
   $settings=FindButton $w.Content 'network-settings'
   if(!$settings -or $settings.ActualWidth -le 50){throw 'Settings guidance missing'}
   Set-Field 'discoveryPhase' ''
  }
 }
}
Write-Output 'LAN clarity: 8 locales/themes + navigation, cached, no reply, main actions, accessible name, technical expansion, blocked guidance passed.'


