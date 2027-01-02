$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$private=[Reflection.BindingFlags]'NonPublic,Instance'
$w=$t.GetConstructor($private,$null,[type[]]@([string]),$null).Invoke([object[]]@([string](Join-Path $PWD ("dist/clarity-2272-"+[Guid]::NewGuid().ToString("N")+"/options.txt"))))
function Set-Field($name,$value){$t.GetField($name,$private).SetValue($w,$value)}
function Field($name){$t.GetField($name,$private).GetValue($w)}
function Call([string]$name,[object[]]$values=@()){$m=$t.GetMethod($name,$private);if(!$m){$m=$t.GetMethod($name,[Reflection.BindingFlags]'NonPublic,Static')};if(!$m){throw "Missing method: $name"};$m.Invoke($w,$values)}
function Click($button){if(!$button){throw 'Missing UI action'};$button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))}
function Layout($root,[double]$width,[double]$height){$size=[Windows.Size]::new($width,$height);$root.Measure($size);$root.Arrange([Windows.Rect]::new($size));$root.UpdateLayout()}
function Eq($left,$right,$message){if(![Object]::ReferenceEquals($left,$right)){throw $message}}
function Sample([DateTime]$time,[double]$ping,[bool]$probe=$true,[string]$id='synthetic'){
 $s=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
 $s.At=$time;$s.Ip='10.254.77.10';$s.Gateway='10.254.77.1';$s.Mask='255.255.255.0';$s.Id=$id;$s.Adapter='Fixture';$s.Probe=$probe;$s.Ping=$ping;$s.Wifi=$true;$s.Down=6;$s.Up=2;$s.Signal=84
 return $s
}

Set-Field 'previewOnly' $true
Set-Field 'firstRun' $false
Set-Field 'page' 8
$history=$t.GetField('history',$private).GetValue($w)
$start=[DateTime]::new(2026,1,1)
foreach($lang in 'ru','en'){
 $a.GetType('Pulse.Locale').GetField('Choice',[Reflection.BindingFlags]'NonPublic,Static').SetValue($null,$lang)
 $history.Clear()
 foreach($i in 0..5){$item=Sample $start.AddSeconds($i) 12;$history.Add($item)}
 Set-Field 'now' $item
 Set-Field 'sampleInvalidated' $false
 Call 'Draw';Click (Field 'healthDetailsToggle');Layout $w.Content 600 355
 $copy=Field 'healthCopy';$checks=Field 'healthMoreChecks';$checks.IsExpanded=$true
 $peak=Sample $start.AddSeconds(6) 247;$history.Add($peak);Set-Field 'now' $peak
 Call 'DrawView' @($true);Layout $w.Content 600 355
 Eq $copy (Field 'healthCopy') 'Lost report button on sample'
 Eq $checks (Field 'healthMoreChecks') 'Replaced expander during sample'
 if(!$checks.IsExpanded -or (Field 'healthFacts').Text -notmatch '247'){throw 'Lost checks or stale peak'}
 Set-Field 'sampleInvalidated' $true;Call 'DrawView' @($true)
 if($copy.IsEnabled -or (Field 'healthExport').IsEnabled -or (Field 'healthFacts').Text -match '247'){throw 'Stale details still live'}
 Set-Field 'sampleInvalidated' $false
 Click (Field 'healthHelperToggle');Layout $w.Content 600 355
 $ask=Field 'assistantAction';$stats=Field 'assistantStats';$previous=$stats.Text
 foreach($i in 7..15){$item=Sample $start.AddSeconds($i) 21;$history.Add($item)}
 Set-Field 'now' $item;Call 'DrawView' @($true)
 Eq $ask (Field 'assistantAction') 'Lost helper button'
 Eq $stats (Field 'assistantStats') 'Lost helper labels'
 if($stats.Text -eq $previous -or $stats.Text -notmatch '21'){throw 'Stale helper statistics'}
 Click (Field 'healthHelperToggle')
}
Write-Output 'Diagnostics details and helper updated in place. Stale metrics hidden and copy disabled (RU/EN).'
