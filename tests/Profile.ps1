$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$window=$assembly.GetType('Pulse.MainWindow')
$locale=$assembly.GetType('Pulse.Locale').GetField('Choice',[Reflection.BindingFlags]'Static,NonPublic')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$folder=Join-Path $PWD ('dist/profile-check-'+[Guid]::NewGuid().ToString('N'))
$settingsPath=Join-Path $folder 'options.txt'
$constructor=$window.GetConstructor($flags,$null,[type[]]@([string]),$null)
function New-TestWindow {
 $constructor.Invoke([object[]]@([string]$settingsPath))
}
$first=New-TestWindow
if($window.GetField('graphite',$flags).GetValue($first)){throw 'Liquid Glass must be the default'}
[void][IO.Directory]::CreateDirectory($folder)
[IO.File]::WriteAllText($settingsPath,'appearance=studio')
$first=New-TestWindow
if($window.GetField('graphite',$flags).GetValue($first)){throw 'Legacy style fallback failed'}
$window.GetField('graphite',$flags).SetValue($first,$true)
$window.GetField('light',$flags).SetValue($first,$true)
$window.GetField('reduceMotion',$flags).SetValue($first,$true)
$locale.SetValue($null,'en')
$window.GetMethod('Persist',$flags).Invoke($first,$null)
$locale.SetValue($null,'ru')
$restored=New-TestWindow
if($locale.GetValue($null) -ne 'en' -or
   !$window.GetField('graphite',$flags).GetValue($restored) -or
   !$window.GetField('light',$flags).GetValue($restored) -or
   !$window.GetField('reduceMotion',$flags).GetValue($restored)){
 throw 'Language or appearance preferences were not restored'
}
'Language, Graphite, palette and motion preferences survived reopening.'
