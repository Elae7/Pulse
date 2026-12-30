param([string]$Directory=(Join-Path (Split-Path $PSScriptRoot -Parent) 'dist'))
$ErrorActionPreference='Stop'
function Get-PingloRange($Samples,[string]$Field,[double]$Divisor=1) {
 $values=@($Samples | ForEach-Object {[double]$_.$Field / $Divisor} | Sort-Object)
 if($values.Count -eq 0){return 'n/a'}
 $middle=[int][Math]::Floor($values.Count/2)
 $median=($values[$middle]+$values[$values.Count-1-$middle])/2
 return ('{0:N2} / {1:N2} / {2:N2}' -f $values[0],$median,$values[-1])
}
foreach($test in 'soak','tray-soak'){
 $path=Join-Path $Directory "$test.csv"
 if(!(Test-Path -LiteralPath $path)){continue}
 $samples=@(Import-Csv -LiteralPath $path)
 if(!$samples.Count){continue}
 $last=$samples[-1]
 $start=[int]$last.seconds-180
 $recent=@($samples|Where-Object {[int]$_.seconds -gt $start})
 $stats=[ordered]@{
  Test=$test
  Seconds=[int]$last.seconds
  Observations=$samples.Count
  WorkingSetMiB=Get-PingloRange $samples 'working' 1MB
  PrivateMiB=Get-PingloRange $samples 'private' 1MB
  Last180sWorkingSetMiB=Get-PingloRange $recent 'working' 1MB
  Last180sPrivateMiB=Get-PingloRange $recent 'private' 1MB
  Last180sHandles=Get-PingloRange $recent 'handles'
  Last180sGDI=Get-PingloRange $recent 'gdi'
  Last180sUSER=Get-PingloRange $recent 'user'
 }
 if($test -eq 'soak'){
  $post=@($samples|Where-Object {[int]$_.afterGC -eq 1})
  $stats.Cycles=[int]$last.cycles
  $stats.Dialogs=[int]$last.dialogs
  $stats.AfterGCManagedMiB=Get-PingloRange $post 'managed' 1MB
  $stats.AfterGCOldViews=Get-PingloRange $post 'oldViews'
  $stats.AfterGCClosedDialogs=Get-PingloRange $post 'closedDialogs'
 }else{
  $stats.HistoryEntriesAtEnd=[int]$last.samples
  $stats.IconReadyAtStart=[int]$last.iconReady
  $stats.CPUSeconds=[Math]::Round([double]$last.cpuMs/1000,2)
 }
 [pscustomobject]$stats|Format-List
}
