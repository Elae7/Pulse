$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path dist/Pinglo.exe))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$t=$a.GetType('Pulse.MainWindow')
$lan=$t.GetMethod('SameLan',$flags)
foreach($case in @(@('192.168.1.1','255.255.255.0','192.168.1.2',$true),@('192.168.1.1','255.255.255.0','192.168.2.2',$false),@('192.168.1.1','255.255.255.0','192.168.1.255',$false),@('192.168.1.1','255.0.255.0','192.168.1.2',$false))){
 if($lan.Invoke($null,$case[0..2]) -ne $case[3]){throw 'Subnet boundary failed'}
}
'Subnet boundaries OK'
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
try{
 $listener.Start()
 $method=$t.GetMethod('ProbePort',$flags)
 $task=$method.Invoke($null,@([Net.IPAddress]::Loopback,[Net.IPAddress]::Loopback,$listener.LocalEndpoint.Port,[Threading.CancellationToken]::None))
 if($task.GetAwaiter().GetResult() -ne 'Открыт'){throw 'Open port'}
 $port=$listener.LocalEndpoint.Port
 $listener.Stop()
 $task=$method.Invoke($null,@([Net.IPAddress]::Loopback,[Net.IPAddress]::Loopback,$port,[Threading.CancellationToken]::None))
 if($task.GetAwaiter().GetResult() -notin @('Закрыт','Нет ответа')){$task.Result;throw 'Closed port'}
 'Open and closed port OK'
}finally{$listener.Stop()}
$packet=[byte[]]::new(40)
$packet[0]=69;$packet[3]=40;$packet[9]=6
$packet[12]=192;$packet[14]=2;$packet[15]=1
$packet[16]=192;$packet[18]=2;$packet[19]=2
$packet[20]=1;$packet[21]=187;$packet[22]=20;$packet[23]=1
$pt=$a.GetType('Pulse.PacketSummary')
$read=$pt.GetMethod('Read',$flags)
foreach($big in @($false,$true)){
 $file=Join-Path $PWD 'dist/example.pcap'
 $memory=[IO.MemoryStream]::new()
 $writer=[IO.BinaryWriter]::new($memory)
 function Write-TestWord([uint32]$word){
  $bytes=[BitConverter]::GetBytes($word)
  if($big){[Array]::Reverse($bytes)}
  $writer.Write($bytes)
 }
 Write-TestWord 2712847316
 if($big){$writer.Write([byte[]]@(0,2,0,4))}else{$writer.Write([byte[]]@(2,0,4,0))}
 Write-TestWord 0
 Write-TestWord 0
 Write-TestWord 65535
 Write-TestWord 101
 Write-TestWord 1
 Write-TestWord 0
 Write-TestWord 40
 Write-TestWord 40
 $writer.Write($packet)
 [IO.File]::WriteAllBytes($file,$memory.ToArray())
 $summary=$read.Invoke($null,@([string]$file))
 $text=$pt.GetMethod('Text',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($summary,$null)
 if(!$text.Contains('192.0.2.1:443') -or !$text.Contains('192.0.2.2:5121')){throw 'PCAP flow'}
 $raw=$memory.ToArray()
 $raw[53]=168;$raw[54]=1
 [IO.File]::WriteAllBytes($file,$raw)
 $rows=$t.GetMethod('ReadRouter',$flags).Invoke($null,@([string]$file,'192.168.1.10','255.255.255.0'))
 $instance=[Reflection.BindingFlags]'NonPublic,Instance'
 if($rows.Count -ne 1 -or $rows[0].GetType().GetField('Up',$instance).GetValue($rows[0]) -ne 40){throw 'Router upload accounting'}
 $writer.Dispose();$memory.Dispose()
}
'Both PCAP byte orders OK'
[IO.File]::WriteAllBytes($file,[byte[]]::new(24))
try{$read.Invoke($null,@([string]$file));throw 'Unexpected malformed acceptance'}catch{if($_.Exception.ToString().Contains('Unexpected malformed acceptance')){throw};'Malformed PCAP rejected'}
'Done'
