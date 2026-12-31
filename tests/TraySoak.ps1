param([int]$Seconds=660,[switch]$Isolated)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fw\WPF\$_.dll"}
& "$fw\csc.exe" /nologo /target:winexe /out:dist\TraySoak.exe /r:System.Xaml.dll @refs tests\TraySoak.cs
if($LASTEXITCODE){throw 'Harness compilation failed'}
$arguments=if($Isolated){"$Seconds isolated"}else{"$Seconds"}
$job=Start-Process -FilePath "$PWD\dist\TraySoak.exe" -WindowStyle Hidden -ArgumentList $arguments -PassThru
if(!$job.WaitForExit(($Seconds+60)*1000)){ $job.Kill(); throw 'Tray test timeout' }
if($job.ExitCode){throw 'Tray test failed'}
Get-Content dist/tray-soak.csv -Tail 3
