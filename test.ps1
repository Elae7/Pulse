$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
foreach($command in @('--self-test','--preview docs')){
 $proc=Start-Process -FilePath "$PWD\dist\Pinglo.exe" -ArgumentList $command -WindowStyle Hidden -PassThru
 if(!$proc.WaitForExit(30000)){throw "Timeout: $command"}
 if($proc.ExitCode -ne 0){throw "Test failed: $command ($($proc.ExitCode))"}
}
$hash=(Get-FileHash dist\Pinglo.exe -Algorithm SHA256).Hash
[IO.File]::WriteAllText("$PWD\dist\SHA256SUMS.txt","$hash  Pinglo.exe"+[Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output 'Tests passed'