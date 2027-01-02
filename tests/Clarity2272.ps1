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
function FindButton($root,$tag){Call 'FindTaggedButton' @($root,$tag)}
function Click($button){if(!$button){throw 'Missing UI action'};$button.RaiseEvent([System.Windows.RoutedEventArgs]::new([System.Windows.Controls.Button]::ClickEvent))}
function Layout($root,[double]$width,[double]$height){$size=[Windows.Size]::new($width,$height);$root.Measure($size);$root.Arrange([Windows.Rect]::new($size));$root.UpdateLayout()}
function Eq($left,$right,$message){if(![Object]::ReferenceEquals($left,$right)){throw $message}}
function Sample([DateTime]$time,[double]$ping,[bool]$probe=$true,[string]$id='synthetic'){
 $s=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
 $s.At=$time;$s.Ip='10.254.77.10';$s.Gateway='10.254.77.1';$s.Mask='255.255.255.0';$s.Id=$id;$s.Adapter='Fixture';$s.Probe=$probe;$s.Ping=$ping;$s.Wifi=$true;$s.Down=6;$s.Up=2;$s.Signal=84
 return $s
}
function Device([string]$ip,[string]$mac,[string]$name,[bool]$recent=$true){
 $d=$a.GetType('Pulse.Device').GetConstructor([type[]]@([string],[string],[string],[string],[bool])).Invoke([object[]]@($ip,$mac,$name,'Cache',$true));$d.Recent=$recent;return $d
}
Set-Field 'previewOnly' $true
Set-Field 'winter' $false
Set-Field 'firstRun' $false
Set-Field 'minutes' 1
$history=$t.GetField('history',$private).GetValue($w)
$start=[DateTime]::new(2026,1,1,23,59,48)
$plotType=$a.GetType('Pulse.Plot')
$select=$plotType.GetMethod('SelectAtFraction',$private)
$move=$plotType.GetMethod('MoveMarker',$private)
foreach($lang in 'ru','en'){
 $a.GetType('Pulse.Locale').GetField('Choice',[Reflection.BindingFlags]'NonPublic,Static').SetValue($null,$lang)
 foreach($light in $false,$true){foreach($graphite in $false,$true){
  Set-Field 'light' $light;Set-Field 'graphite' $graphite
  Set-Field 'mode' 1
  $history.Clear()
  $first=Sample $start 16
  $peak=Sample $start.AddSeconds(4) 245
  $live=Sample $start.AddSeconds(16) 12
  foreach($s in @($first,$peak,$live)){$history.Add($s)}
  Set-Field 'now' $live
  Set-Field 'page' 0
  Call 'Draw';Layout $w.Content 600 355
  $root=$w.Content;$body=Field 'body';$chart=Field 'currentPlot';$caption=Field 'monitorCaption';$hero=Field 'monitorPrimary';$readout=Field 'monitorReadout'
  $button=Field 'monitorReturn';$firstTile=@(Field 'tiles')[0]
  if($caption.Text -notmatch '00:00:04$' -or $hero.Text -ne '12' -or $button.Visibility -ne 'Collapsed'){throw 'Initial live reading incorrect'}
  # This is the exact hit-test path used by MouseLeftButtonDown.
  $select.Invoke($chart,[object[]]@(0.25))|Out-Null
  if($chart.SelectedTime -ne $peak.At -or $hero.Text -ne '245' -or $caption.Text -notmatch '01.01 23:59:52$' -or $button.Visibility -ne 'Visible' -or $readout.Text -match '\d\d:\d\d'){throw 'Historic click/marker or lone time label wrong'}
  $new=Sample $start.AddSeconds(20) 21;$history.Add($new);Set-Field 'now' $new
  Call 'DrawView' @($true);Layout $w.Content 600 355
  Eq $root $w.Content 'Root rebuilt on reading';Eq $body (Field 'body') 'Overview body rebuilt';Eq $chart (Field 'currentPlot') 'Plot rebuilt';Eq $firstTile (@(Field 'tiles')[0]) 'Metric tile rebuilt'
  if($chart.SelectedTime -ne $peak.At -or $hero.Text -ne '245'){throw 'Historic choice changed after new reading'}
  Click $button
  if($null -ne $chart.SelectedTime -or $hero.Text -ne '21' -or $caption.Text -notmatch '00:00:08$'){throw 'Return-to-live failed'}
  # Same code as keyboard arrows and Escape.
  $move.Invoke($chart,[object[]]@([Windows.Input.Key]::Left))|Out-Null
  if($chart.SelectedTime -ne $live.At -or $hero.Text -ne '12'){throw 'Keyboard left did not select old reading'}
  $move.Invoke($chart,[object[]]@([Windows.Input.Key]::Escape))|Out-Null
  if($null -ne $chart.SelectedTime -or $hero.Text -ne '21'){throw 'Escape did not restore live'}
  $select.Invoke($chart,[object[]]@(0.25))|Out-Null
  $expired=Sample $start.AddSeconds(180) 9;$history.Add($expired);Set-Field 'now' $expired;Call 'DrawView' @($true)
  if($null -ne $chart.SelectedTime -or $hero.Text -ne '9'){throw 'Expired historic selection did not reset'}
  $silent=Sample $start.AddSeconds(181) ([double]::NaN) $true;$history.Add($silent);Set-Field 'now' $silent;Call 'DrawView' @($true);$timeout=$hero.Text
  $unknown=Sample $start.AddSeconds(182) ([double]::NaN) $false;$history.Add($unknown);Set-Field 'now' $unknown;Call 'DrawView' @($true)
  if($hero.Text -eq $timeout){throw 'Missing data confused with unanswered probe'}
  $other=Sample $start.AddSeconds(183) 15 $true 'other';$history.Add($other);Set-Field 'now' $other;Call 'DrawView' @($true)
  if((Field 'currentPlot').SelectedTime -ne $null -or (Field 'monitorPrimary').Text -ne '15'){throw 'Network change retained old sample'}
  # Click the visible primary action, don't call HealthView directly.
  Click (Field 'monitorAction')
  if((Field 'page') -ne 8 -or (Field 'externalRunning') -or (Field 'assistantRequest')){throw 'Primary action did not route safely to diagnosis'}
  Layout $w.Content 600 355
  $healthBody=Field 'body';$healthTitle=Field 'healthTitle';$healthNext=Field 'healthNext'
  Call 'DrawView' @($true);Layout $w.Content 600 355
  Eq $healthBody (Field 'body') 'Collapsed diagnosis rebuilt';Eq $healthTitle (Field 'healthTitle') 'Conclusion replaced';Eq $healthNext (Field 'healthNext') 'Next action replaced'
  if(!$healthNext.Text -or (Field 'healthCopy')){throw 'Default diagnosis lost advice or exposed details'}
  $siteType=$a.GetType('Pulse.SiteCheck');$resultType=$a.GetType('Pulse.ExternalResult')
  $site1=[Activator]::CreateInstance($siteType,$true);$site2=[Activator]::CreateInstance($siteType,$true)
  $siteType.GetField('Result',$private).SetValue($site1,[Enum]::Parse($resultType,'SiteReached'))
  $siteType.GetField('Result',$private).SetValue($site2,[Enum]::Parse($resultType,'DnsUnavailable'))
  $siteType.GetField('Host',$private).SetValue($site1,'example.org');$siteType.GetField('Host',$private).SetValue($site2,'www.microsoft.com')
  $sites=[Array]::CreateInstance($siteType,2);$sites.SetValue($site1,0);$sites.SetValue($site2,1)
  $extType=$a.GetType('Pulse.ExternalCheck');$external=$extType.GetMethod('Summarize',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,[object[]]@(,$sites))
  Set-Field 'externalCheck' $external;Set-Field 'externalCheckedEpoch' ([int](Field 'externalEpoch'));Set-Field 'externalTick' ([Diagnostics.Stopwatch]::GetTimestamp());Set-Field 'externalAt' ([DateTime]::UtcNow)
  Call 'DrawView' @($true);Layout $w.Content 600 355
  if((Field 'healthSite').Text -notmatch '1/2'){throw 'Partial site evidence not expressed as actual count'}
  if($lang -eq 'en' -and (Field 'healthUncertainty').Text -notmatch 'does not establish'){throw 'Partial evidence lost uncertainty'}
  Set-Field 'externalTick' ([Diagnostics.Stopwatch]::GetTimestamp()-121*[Diagnostics.Stopwatch]::Frequency)
  Call 'DrawView' @($true)
  if($lang -eq 'en' -and (Field 'healthSite').Text -notmatch 'stale'){throw 'Expired site test still displayed as current'}
  Set-Field 'externalCheck' $null;Set-Field 'externalCheckedEpoch' ([int]-1)
  # Synthetic LAN list and rows remain the same objects even when device records are recreated.
  $base=Sample $start.AddSeconds(190) 18 $true 'lan'
  $d1=Device '10.254.77.20' '02:00:00:00:01:20' 'Synthetic one'
  $d2=Device '10.254.77.21' '02:00:00:00:01:21' 'Synthetic two'
  $base.Devices.Add($d1);$base.Devices.Add($d2);Set-Field 'now' $base
  Click (FindButton $w.Content 'nav-network');Layout $w.Content 600 355
  $lanBody=Field 'body';$scan=Field 'networkScan';$aRow=FindButton $w.Content ('network-device-'+$d1.Ip+'/'+$d1.Mac);$bRow=FindButton $w.Content ('network-device-'+$d2.Ip+'/'+$d2.Mac)
  if(!$aRow -or !$bRow){throw 'Fixture missing'}
  $next=Sample $start.AddSeconds(192) 18 $true 'lan'
  $d1New=Device $d1.Ip $d1.Mac 'Current name'
  $d2New=Device $d2.Ip $d2.Mac 'Synthetic two'
  $newDevice=Device '10.254.77.22' '02:00:00:00:01:22' 'New device'
  $next.Devices.Add($d2New);$next.Devices.Add($newDevice);$next.Devices.Add($d1New)
  Set-Field 'now' $next;Call 'DrawView' @($true);Layout $w.Content 600 355
  Eq $lanBody (Field 'body') 'LAN body rebuilt';Eq $scan (Field 'networkScan') 'LAN toolbar rebuilt'
  Eq $aRow (FindButton $w.Content ('network-device-'+$d1.Ip+'/'+$d1.Mac)) 'First row rebuilt';Eq $bRow (FindButton $w.Content ('network-device-'+$d2.Ip+'/'+$d2.Mac)) 'Second row rebuilt'
  if(![Windows.Automation.AutomationProperties]::GetName($aRow).StartsWith('Current name') -or !(FindButton $w.Content ('network-device-'+$newDevice.Ip+'/'+$newDevice.Mac))){throw 'Real device change hidden'}
  $next.Devices.Remove($d2New)|Out-Null;Call 'DrawView' @($true)
  if(FindButton $w.Content ('network-device-'+$d2.Ip+'/'+$d2.Mac)){throw 'Removed device remained clickable'}
  foreach($n in 40..65){$next.Devices.Add((Device ('10.254.77.'+$n) ('02:00:00:00:02:'+('{0:X2}' -f $n)) ('Fixture '+$n)))}
  Call 'DrawView' @($true);Layout $w.Content 600 355
  $scroll=Field 'view';$scroll.ScrollToVerticalOffset(180);Layout $w.Content 600 355
  if($scroll.VerticalOffset -le 0){throw 'Scroll fixture not scrollable'}
  $offset=$scroll.VerticalOffset
  [Windows.Input.FocusManager]::SetFocusedElement($w,$aRow)
  Call 'DrawView' @($true);Layout $w.Content 600 355
  if([Math]::Abs($scroll.VerticalOffset-$offset) -gt .5 -or ![Object]::ReferenceEquals([Windows.Input.FocusManager]::GetFocusedElement($w),$aRow)){throw 'Unchanged device refresh lost scroll or logical focus'}
  Click $aRow;Layout $w.Content 600 355
  if((Field 'networkSelectedName').Text -ne 'Current name' -or (Field 'watchIp') -ne $d1.Ip){throw 'Retained row opens stale device data'}
  Set-Field 'watchAt' $next.At;Set-Field 'watchDelay' $null;Set-Field 'watchMeasured' $true;Call 'DrawView' @($true)
  if($lang -eq 'en' -and (Field 'networkSelectedState').Text -notmatch 'No reply'){throw 'Selected response not updated'}
  Set-Field 'discoveryPhase' 'profile-failed';Call 'DrawView' @($true)
  if((Field 'networkSettings').Visibility -ne 'Visible'){throw 'Current profile guidance not updated'}
  Set-Field 'discoveryPhase' '';Call 'DrawView' @($true)
  if((Field 'networkSettings').Visibility -ne 'Collapsed'){throw 'Obsolete profile guidance still visible'}
  Call 'ClearWatch'
 }} 
}
Write-Output 'Clarity 2.27.2: 8 locale/theme combinations. Click/keyboard history, midnight, new sample, live reset, expired selection, missing probe, network switch, safe diagnosis, retained device rows & live changes passed.'
