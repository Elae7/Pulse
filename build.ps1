$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path "$fw\csc.exe")){$fw=Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319'}
New-Item -ItemType Directory -Force dist|Out-Null
Copy-Item -LiteralPath 'src\Pinglo.ico' -Destination 'dist\Pulse.ico' -Force
$refs=@('WindowsBase','PresentationCore','PresentationFramework')|ForEach-Object {"/r:$fw\WPF\$_.dll"}
& "$fw\csc.exe" /nologo /resource:src/vendors.gz,vendors.gz /resource:src/english.tsv,pinglo.en /target:winexe /platform:anycpu /optimize+ /win32icon:dist\Pulse.ico /win32manifest:src\app.manifest /out:dist\Pinglo.exe /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll @refs src\*.cs
if($LASTEXITCODE){throw 'Compilation failed'}
Get-FileHash dist\Pinglo.exe|Format-List Hash,Path