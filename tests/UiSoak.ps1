param([int]$Seconds=900)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fw\WPF\$_.dll"}
& "$fw\csc.exe" /nologo /target:winexe /out:dist\UiSoak.exe /r:System.Xaml.dll @refs tests\UiSoak.cs
if($LASTEXITCODE){throw 'Harness compilation failed'}
$job=Start-Process -FilePath "$PWD\dist\UiSoak.exe" -WindowStyle Hidden -ArgumentList "$Seconds" -PassThru
if(!$job.WaitForExit(($Seconds+60)*1000)){ $job.Kill(); throw 'UI test timeout' }
if($job.ExitCode){throw 'UI test failed. Check dist/soak-error.txt'}
Get-Content dist/soak.csv -Tail 3
