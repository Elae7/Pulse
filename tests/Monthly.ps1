$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$t=$a.GetType('Pulse.MainWindow')
$f=[Reflection.BindingFlags]'NonPublic,Instance'
$folder=Join-Path $PWD ('dist/month-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($folder)|Out-Null
function New-MonthWindow {
 $w=$t.GetConstructor($f,$null,[type[]]@([string]),$null).Invoke([object[]]@("$folder/options.txt"))
 $t.GetField('previewOnly',$f).SetValue($w,$true)
 $w
}
function Invoke-MonthMethod($name,[object[]]$values=@()){$t.GetMethod($name,$f).Invoke($w,$values)}
$w=New-MonthWindow
$file="$folder/week-v2.dat"
$lines=foreach($days in 30,29,6){
 $key=Invoke-MonthMethod 'HourKey' @([DateTime]::Today.AddDays(-$days).AddHours(12))
 "$key,3,3,30,12,0"
}
[IO.File]::WriteAllLines($file,[string[]]$lines)
Invoke-MonthMethod LoadWeek
$sample=[Activator]::CreateInstance($a.GetType('Pulse.Sample'),$true)
$sample.Probe=$true
$sample.Wifi=$true
$sample.Signal=41
foreach($delay in 245,12,[double]::NaN){
 $sample.Ping=$delay
 Invoke-MonthMethod CountWeek @($sample,$false)
}
Invoke-MonthMethod SaveWeek
$w=New-MonthWindow
Invoke-MonthMethod LoadWeek
if($t.GetField('hours',$f).GetValue($w).Count -ne 3){throw 'Retention or migration failed'}
foreach($lang in 'ru','en'){
 $a.GetType('Pulse.Locale').GetField('Choice',[Reflection.BindingFlags]'NonPublic,Static').SetValue($null,$lang)
 foreach($days in 7,30){
  $report=Invoke-MonthMethod BuildReport @($days)
  $summary=$report.GetType().GetProperty('Summary',$f).GetValue($report)
  $insight=$report.GetType().GetProperty('Insight',$f).GetValue($report)
  $total=if($days -eq 7){6}else{9}
  if($summary -notmatch "^$total " -or $summary -notmatch '245' -or $insight -notmatch 'Wi-Fi.*2'){throw "$summary / $insight"}
  $t.GetField('reportDays',$f).SetValue($w,$days)
  Invoke-MonthMethod OpenHistory @(2)
  $pdf=$t.GetField('body',$f).GetValue($w)
  function Find-PdfButton($node){
   if($node -is [Windows.Controls.Button] -and $node.Content -eq ([char]0x2193 + " PDF")){return $node}
   if($node -is [Windows.DependencyObject]){
    foreach($child in [Windows.LogicalTreeHelper]::GetChildren($node)){Find-PdfButton $child}
   }
  }
  $button=Find-PdfButton $pdf
  if(!$button -or !$button.IsEnabled){throw 'PDF button unavailable'}
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
  $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while($t.GetField('pdfBusy',$f).GetValue($w)){
   $frame=[Windows.Threading.DispatcherFrame]::new()
   [void]$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
   [Windows.Threading.Dispatcher]::PushFrame($frame)
   Start-Sleep -Milliseconds 10
   if($timer.Elapsed.TotalSeconds -gt 10){throw 'PDF timeout'}
  }
  $out=Get-ChildItem "$folder/Pinglo/*.pdf"|Sort-Object LastWriteTimeUtc|Select-Object -Last 1
  $bytes=[IO.File]::ReadAllBytes($out.FullName)
  if([Text.Encoding]::ASCII.GetString($bytes,0,8) -ne '%PDF-1.4'){throw 'Invalid PDF'}
  Copy-Item $out.FullName "dist/sample-$lang-$days.pdf"
  Write-Output "$lang $days $summary"
 }
}
if((Get-ChildItem "$folder/Pinglo/*.pdf").Count -ne 4){throw 'PDF overwrite or export failure'}
