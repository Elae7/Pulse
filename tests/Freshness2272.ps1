$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$timing=$a.GetType('Pulse.MeasurementTiming')
$private=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$w=$t.GetConstructor($private,$null,[type[]]@([string]),$null).Invoke([object[]]@([string](Join-Path $PWD ("dist/freshness-"+[Guid]::NewGuid().ToString("N")+"/options.txt"))))
function Set-Field($name,$value){$t.GetField($name,$private).SetValue($w,$value)}
function Field($name){$t.GetField($name,$private).GetValue($w)}
function Prop($name){$t.GetProperty($name,$private).GetValue($w,$null)}
function Call([string]$name,[object[]]$values=@()){$m=$t.GetMethod($name,$private);if(!$m){$m=$t.GetMethod($name,$static)};if(!$m){throw "Missing method: $name"};$m.Invoke($w,$values)}
function Timing([string]$name,[object[]]$values){$timing.GetMethod($name,$static).Invoke($null,$values)}
function Layout($root,[double]$width,[double]$height){$size=[Windows.Size]::new($width,$height);$root.Measure($size);$root.Arrange([Windows.Rect]::new($size));$root.UpdateLayout()}
function Find-Tag($root,$tag){if($root -is [Windows.FrameworkElement] -and $root.Tag -eq $tag){return $root};foreach($child in [Windows.LogicalTreeHelper]::GetChildren($root)){if($child -is [Windows.DependencyObject]){$found=Find-Tag $child $tag;if($found){return $found}}}}
function Sample([DateTime]$time,[long]$tick,[double]$ping,[bool]$probe=$true,[string]$id='synthetic'){
 $s=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
 $s.At=$time;$s.CounterTick=$tick;$s.Ip='10.254.77.10';$s.Gateway='10.254.77.1';$s.Mask='255.255.255.0';$s.Id=$id;$s.Adapter='Fixture';$s.Probe=$probe;$s.Ping=$ping;$s.Wifi=$true;$s.Down=6;$s.Up=2;$s.Signal=84
 return $s
}
function Device([string]$ip,[string]$mac,[string]$name,[bool]$recent=$true){
 $d=$a.GetType('Pulse.Device').GetConstructor([type[]]@([string],[string],[string],[string],[bool])).Invoke([object[]]@($ip,$mac,$name,'Cache',$true));$d.Recent=$recent;return $d
}
Set-Field 'firstRun' $false;Set-Field 'winter' $false;Set-Field 'running' $true
# No network or system profile calls: all readings are synthetic and the read is deliberately marked busy.
$freq=[long][Diagnostics.Stopwatch]::Frequency;$tick=100*$freq;$wall=[DateTime]::new(2026,1,1,0,0,0)
foreach($case in @(@(4,4,$true),@(15,15,$true),@(16,16,$false),@(1,30,$false),@(30,1,$false),@(-1,1,$false),@(1,-1,$false),@(1,5,$false))){
 $got=Timing 'Fresh' @($tick,$wall,([long]($tick+$case[0]*$freq)),$wall.AddSeconds($case[1]),([double]15))
 if($got -ne $case[2]){throw 'Wrong clock freshness classification'}
}
if((Timing 'CanStart' @($tick,([long]($tick+$freq-1)))) -or !(Timing 'CanStart' @($tick,([long]($tick+$freq))))){throw 'Minimum cadence not bounded'}
if(!(Timing 'AcceptEpoch' @(1,1,2,2,$false,$false,'A','A')) -or (Timing 'AcceptEpoch' @(1,2,2,2,$false,$false,'A','A')) -or (Timing 'AcceptEpoch' @(1,1,2,3,$false,$false,'A','A')) -or (Timing 'AcceptEpoch' @(1,1,2,2,$true,$false,'A','A')) -or (Timing 'AcceptEpoch' @(1,1,2,2,$false,$false,'A','B'))){throw 'Old completion accepted'}
$deviceProbe=$a.GetType('Pulse.Network').GetMethod('DeviceProbeMeasured',$static)
if(!$deviceProbe.Invoke($null,[object[]]@([Net.NetworkInformation.IPStatus]::Success,$true,$true,$tick,$wall,([long]($tick+$freq)),$wall.AddSeconds(1))) -or
 $deviceProbe.Invoke($null,[object[]]@([Net.NetworkInformation.IPStatus]::Success,$true,$true,$tick,$wall,([long]($tick+4*$freq)),$wall.AddSeconds(4))) -or
 $deviceProbe.Invoke($null,[object[]]@([Net.NetworkInformation.IPStatus]::TimedOut,$true,$true,$tick,$wall,([long]($tick+$freq)),$wall.AddSeconds(8))) -or
 $deviceProbe.Invoke($null,[object[]]@([Net.NetworkInformation.IPStatus]::Success,$true,$false,$tick,$wall,([long]($tick+$freq)),$wall.AddSeconds(1))) -or
 $deviceProbe.Invoke($null,[object[]]@([Net.NetworkInformation.IPStatus]::DestinationHostUnreachable,$true,$true,$tick,$wall,([long]($tick+$freq)),$wall.AddSeconds(1)))){
 throw 'Delayed, mismatched, or non-measured device probe accepted'
}
$before=Sample $wall $tick 12;$before.Rx=100;$before.Tx=100
$after=Sample $wall.AddSeconds(1) ($tick+$freq) 15;$after.Rx=125100;$after.Tx=10;$after.Rates($before)
if($after.Down -ne 1 -or ![double]::IsNaN($after.Up)){throw 'Counter reset not isolated by direction'}
$jump=Sample $wall.AddSeconds(30) ($tick+2*$freq) 75;$jump.Rx=250100;$jump.Tx=250100;$jump.Rates($after)
if(![double]::IsNaN($jump.Down) -or ![double]::IsNaN($jump.Up)){throw 'Rate bridged discontinuity'}
$tracker=Field 'connectionStatus';$observe=$tracker.GetType().GetMethod('Observe',$private);$reset=$tracker.GetType().GetMethod('Reset',$private)
$reset.Invoke($tracker,$null)
foreach($i in 0..2){$s=Sample $wall.AddSeconds($i) ($tick+$i*$freq) 10;$observe.Invoke($tracker,[object[]]@($s,$false,100))}
if($tracker.GetType().GetProperty('Status',$private).GetValue($tracker,$null).ToString() -ne 'RouterSteady'){throw 'Fixture not steady'}
$s=Sample $wall.AddSeconds(60) ($tick+3*$freq) 200;$observe.Invoke($tracker,[object[]]@($s,$false,100))
if($tracker.GetType().GetProperty('Status',$private).GetValue($tracker,$null).ToString() -ne 'Starting'){throw 'Wall-clock jump retained old diagnosis'}
$history=$t.GetField('history',$private).GetValue($w)
$history.Clear();$history.Add($before);$history.Add($after);$history.Add($jump)
$q=$a.GetType('Pulse.LinkQuality').GetMethod('Measure',$static).Invoke($null,[object[]]@(,$history))
if($q.GetType().GetField('Jitter',$private).GetValue($q) -ne 3){throw 'Jitter incorrectly bridged clock jump'}
foreach($lang in 'ru','en'){
 $a.GetType('Pulse.Locale').GetField('Choice',$static).SetValue($null,$lang)
 foreach($light in $false,$true){foreach($graphite in $false,$true){
  Set-Field 'light' $light;Set-Field 'graphite' $graphite;Set-Field 'paused' $false
  Set-Field 'sampleInvalidated' $false;Set-Field 'sampleNetworkRevision' ([int](Prop 'NetworkRevision'))
  Set-Field 'mode' 1;Set-Field 'page' 0
  $s=Sample ([DateTime]::Now.AddSeconds(-20)) ([Diagnostics.Stopwatch]::GetTimestamp()-20*$freq) 14
  $history.Clear();$history.Add($s);Set-Field 'now' $s
  Call 'Draw';Layout $w.Content 600 355
  if((Prop 'HasFreshSample') -or (Field 'monitorPrimary').Text -match '^14$' -or (Call 'CurrentDiagnosis').ToString() -ne 'ReadUnavailable'){throw 'Stale current value shown'}
  if($lang -eq 'en' -and (Field 'monitorCaption').Text -notmatch '^Last reading'){throw 'Stale label still Live'}
  $oldRevision=Field 'sampleRevision';$count=$history.Count;Call 'FreshnessWatchdog'
  if(!(Field 'sampleInvalidated') -or !(Field 'refreshRequested') -or (Field 'sampleRevision') -le $oldRevision -or $history.Count -ne $count -or !(Field 'running')){throw 'Watchdog did not invalidate busy sample safely'}
  $rev=Field 'sampleRevision';Call 'FreshnessWatchdog';if((Field 'sampleRevision') -ne $rev){throw 'Watchdog repeatedly invalidates'}
  [void](Call 'MiniBody');if($lang -eq 'en' -and (Field 'miniFirst').Text -ne 'No readings'){throw 'Mini showed stale ping'}
  # Simulate the eventual accepted new reading, not an actual LAN request.
  $fresh=Sample ([DateTime]::Now) ([Diagnostics.Stopwatch]::GetTimestamp()) 19
  $history.Clear();$history.Add($fresh);Set-Field 'now' $fresh;Set-Field 'sampleInvalidated' $false
  Call 'DrawView' @($true);Layout $w.Content 600 355
  if(!(Prop 'HasFreshSample') -or (Field 'monitorPrimary').Text -ne '19'){throw 'Fresh value did not return'}
  $quick=Sample ([DateTime]::Now) ([Diagnostics.Stopwatch]::GetTimestamp()) 77;$quick.Down=42;$quick.Up=8;Set-Field 'quick' $quick
  if((Call 'WidgetRateSample').Down -ne 42 -or $fresh.Down -ne 6 -or $fresh.Ping -ne 19){throw 'Fast widget mutated router reading'}
  $fresh.Probe=$false;$fresh.Ping=[double]::NaN;Call 'DrawView' @($true);$unknown=(Field 'monitorPrimary').Text
  $fresh.Probe=$true;Call 'DrawView' @($true)
  if($unknown -eq (Field 'monitorPrimary').Text -or (Call 'CurrentDiagnosis').ToString() -ne 'RouterSilent'){throw 'Unmeasured and timeout states collapsed'}
  # No fictitious map edges. Use existing network view with two endpoint records and cached neighbor.
  $fresh.Ping=18;$fresh.Devices.Add((Device $fresh.Ip '02:00:00:00:00:10' 'Fixture PC'));$fresh.Devices.Add((Device $fresh.Gateway '02:00:00:00:00:01' 'Fixture gateway'));$d=Device '10.254.77.20' '02:00:00:00:00:20' 'Fixture device';$fresh.Devices.Add($d)
  Call 'NetworkTab' @(1);Layout $w.Content 600 355
  $line=Find-Tag $w.Content 'map-link-line';$node=Find-Tag $w.Content ('map-node-'+$d.Ip+'/'+$d.Mac)
  if(!$line -or $line.StrokeDashArray.Count -ne 0 -or !$node){throw 'Actual measured link or cached card missing'}
  if($lang -eq 'en' -and [Windows.Automation.AutomationProperties]::GetName($node) -notmatch 'Not checked'){throw 'Cache presented as confirmed'}
  $fresh.Probe=$false;$fresh.Ping=[double]::NaN;Call 'DrawView' @($true);Layout $w.Content 600 355
  $line=Find-Tag $w.Content 'map-link-line';if($line.StrokeDashArray.Count -eq 0){throw 'Unmeasured gateway link drawn solid'}
  $fresh.Probe=$true;Call 'DrawView' @($true);$noReply=Find-Tag $w.Content 'map-link-status'
  if($lang -eq 'en' -and $noReply.Text -ne 'No reply'){throw 'Timeout map label inaccurate'}
  $fresh.Ping=18
  # Prove old external and AI epochs become ineligible synchronously, before dispatcher handles burst.
  $ext=[Activator]::CreateInstance($a.GetType('Pulse.ExternalCheck'),$true)
  Set-Field 'externalCheck' $ext;Set-Field 'externalCheckedEpoch' ([int](Field 'externalEpoch'));Set-Field 'externalNetworkRevision' ([int](Prop 'NetworkRevision'));Set-Field 'externalAt' ([DateTime]::UtcNow);Set-Field 'externalTick' ([Diagnostics.Stopwatch]::GetTimestamp())
  if(!(Call 'FreshExternalCheck')){throw 'Fresh external fixture not accepted'}
  Set-Field 'assistantAnswer' 'Fixture';Set-Field 'assistantNetwork' $fresh.Id;Set-Field 'assistantEpoch' ([int](Field 'externalEpoch'));Set-Field 'assistantNetworkRevision' ([int](Prop 'NetworkRevision'));Set-Field 'assistantEnglish' ($lang -eq 'en')
  if(!(Call 'AssistantContextMatches')){throw 'Fresh AI fixture invalid'}
  $rev=Field 'sampleRevision';foreach($i in 1..10){Call 'SignalNetworkMeasurementChange'}
  if((Prop 'HasFreshSample') -or (Call 'FreshExternalCheck') -or (Call 'AssistantContextMatches')){throw 'Old result accepted after address event'}
  Call 'HandleNetworkMeasurementChange';Call 'HandleNetworkMeasurementChange'
  if((Field 'sampleRevision') -ne ($rev+1) -or (Field 'externalCheck') -or (Field 'assistantAnswer') -or !(Field 'refreshRequested') -or !(Field 'running')){throw 'Address burst was not coalesced or old evidence retained'}
  Set-Field 'sampleNetworkRevision' ([int](Prop 'NetworkRevision'));Set-Field 'sampleInvalidated' $false
  Call 'PowerChanged' @($null,[Microsoft.Win32.PowerModeChangedEventArgs]::new([Microsoft.Win32.PowerModes]::Resume))
  if(Prop 'HasFreshSample'){throw 'Resume did not invalidate old snapshot immediately'}
  Call 'HandleNetworkMeasurementChange'
 }} 
}
Write-Output 'Precision: clock jumps/age/future, bounded cadence, rejected old epoch, rate counter reset, jitter gap, 8 locale/theme UI watchdog + stale/tray mini, real vs unmeasured map, address burst, resume all passed.'
