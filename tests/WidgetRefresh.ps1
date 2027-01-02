# Synthetic, offline widget checks. Never open a tray icon, request elevation or write user preferences.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$type=$assembly.GetType('Pulse.MainWindow')
$private=[Reflection.BindingFlags]'NonPublic,Instance'
$profilePath=Join-Path $PWD ('dist/widget-'+[Guid]::NewGuid().ToString('N')+'/options.txt')
$window=$type.GetConstructor($private,$null,[type[]]@([string]),$null).Invoke([object[]]@([string]$profilePath))
function Set-WidgetField($key,$value){$type.GetField($key,$private).SetValue($window,$value)}
function Get-WidgetField($key){$type.GetField($key,$private).GetValue($window)}
function Invoke-WidgetMethod($key,[object[]]$values=@()){$type.GetMethod($key,$private).Invoke($window,$values)}
Set-WidgetField 'previewOnly' $true
Set-WidgetField 'firstRun' $false
Set-WidgetField 'reduceMotion' $true
$sample=[Activator]::CreateInstance($assembly.GetType('Pulse.Sample'),$true)
$sample.Ping=18;$sample.Probe=$true;$sample.Wifi=$true;$sample.Signal=80
$sample.Ip='192.0.2.9';$sample.Gateway='192.0.2.1';$sample.PrivacyDns='192.0.2.2';$sample.Tunnel='Test VPN';$sample.Id='fixture'
$device=$assembly.GetType('Pulse.Device').GetConstructor([type[]]@([string],[string],[string],[string],[bool])).Invoke([object[]]@('192.0.2.11','02:00:00:00:00:11','Fixture','Cache',$true))
$sample.Devices.Add($device)
Set-WidgetField 'now' $sample
$history=$type.GetField('history',$private).GetValue($window)
foreach($i in 0..29){$sample.At=$sample.At.AddSeconds(1+$i%2);$history.Add($sample.Measurement())}
$flows=$type.GetField('flows',$private).GetValue($window)
$flows.Add($assembly.GetType('Pulse.FlowRow').GetConstructor($private,$null,[type[]]@([string],[double],[double]),$null).Invoke([object[]]@('Example',1.0,2.0)))
Invoke-WidgetMethod 'Draw'
[void](Invoke-WidgetMethod 'MiniBody')
Invoke-WidgetMethod 'SelectMini' @(2)
$plot=Get-WidgetField 'miniPlot'
$times=$plot.Times
if($times.Length -ne 24 -or $times[0] -ne $history[6].At -or $times[-1] -ne $sample.At){throw 'Wrong timing in mini chart'}
$rows=Get-WidgetField 'miniRows'
$dns=$rows.Children[0]
if($dns.Children[1].Text -ne $sample.PrivacyDns){throw 'Missing DNS reading'}
$sample.PrivacyDns='192.0.2.7'
Invoke-WidgetMethod 'RefreshMini'
if($dns -ne $rows.Children[0] -or $dns.Children[1].Text -ne $sample.PrivacyDns -or ![object]::ReferenceEquals($times,$plot.Times)){throw 'Unnecessary rebuild, or DNS not refreshed in place'}
Set-WidgetField 'sampleInvalidated' $true
Invoke-WidgetMethod 'RefreshMini'
if($plot.Times.Length -ne 0 -or ($rows.Children | Where-Object { $_.Children[1].Text -match '192\.0|Test VPN' })){throw 'Stale chart or network details'}
Set-WidgetField 'sampleInvalidated' $false
Invoke-WidgetMethod 'SelectMini' @(1)
$entry=$rows.Children[0]
Invoke-WidgetMethod 'RefreshMini'
if(!$entry -or $entry -ne $rows.Children[0]){throw 'Static daily traffic rebuilt'}
Invoke-WidgetMethod 'SelectMini' @(4)
$lan=$type.GetField('lanRows',$private).GetValue($window)
if($lan[0].Tag -ne $device){throw 'Missing cached device'}
Set-WidgetField 'sampleInvalidated' $true
Invoke-WidgetMethod 'RefreshMini'
if($lan[0].Tag -or $lan[0].Visibility -eq 'Visible'){throw 'Stale device still available'}
Set-WidgetField 'sampleInvalidated' $false
Invoke-WidgetMethod 'RefreshMini'
if($lan[0].Tag -ne $device -or $plot.Times.Length -ne 24){throw 'Widget did not recover'}
Write-Output 'Widget timing, retained DNS and traffic rows, stale sample reset and recovery passed.'
