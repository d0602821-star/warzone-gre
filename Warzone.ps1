[CmdletBinding()]
param(
 [ValidateSet('Status','Auto','PL','DE','HY2','Shortcuts','Once')][string]$Action='Status',
 [string]$Router='192.168.1.1',
 [ValidateRange(1,65535)][int]$Port=22,
 [ValidateRange(1,65535)][int]$GamePort=3074,
 [string]$Identity="",
 [switch]$Geo
)
$ErrorActionPreference='Stop'
if ($Identity -and ($Identity.Contains('"') -or !(Test-Path -LiteralPath $Identity -PathType Leaf))){throw 'Проверьте SSH-ключ.'}
if ($Router -notmatch '^\d{1,3}(\.\d{1,3}){3}$' -or ![Net.IPAddress]::TryParse($Router,[ref]$null)){throw 'Проверьте IPv4 роутера.'}
$names=[ordered]@{Status='Статус';Auto='Auto';PL='Польша';DE='Германия';HY2='Hysteria 2'}
if($Action -eq 'Shortcuts'){
 $folder=Join-Path ([Environment]::GetFolderPath('Desktop')) 'Warzone GRE'
 [void][IO.Directory]::CreateDirectory($folder)
 $ws=New-Object -ComObject WScript.Shell
 foreach($k in $names.Keys){
  $file=Join-Path $folder ("Warzone "+$names[$k]+'.lnk')
  $s=$ws.CreateShortcut($file)
  $s.TargetPath="$PSHOME\powershell.exe"
  $s.Arguments="-NoProfile -File ""$PSCommandPath"" -Action $k -Router $Router -Port $Port -GamePort $GamePort"
  if($Geo -and $k -eq 'Status'){$s.Arguments+=' -Geo'}
  if($Identity){$s.Arguments+=' -Identity "'+$Identity+'"'}
  $s.WorkingDirectory=$PSScriptRoot
  $s.Save()
 }
 Write-Host "Готово. $folder";return
}
$ssh=(Get-Command ssh.exe -CommandType Application).Source
$base=@('-p',"$Port",'-o','ConnectTimeout=6','-o','StrictHostKeyChecking=yes','-o','ServerAliveInterval=5','-o','ServerAliveCountMax=1')
if($Identity){$base+=@('-o','IdentitiesOnly=yes','-i',$Identity)}
if($Action -notin 'Status','Once'){
 try {
  if((Get-Process cod -ErrorAction SilentlyContinue) -or (Get-NetUDPEndpoint -LocalPort $GamePort -ErrorAction SilentlyContinue)){throw "Закройте игру. UDP $GamePort занят."}
  $mode=$Action.ToLowerInvariant()
  & $ssh @base "root@$Router" "/usr/sbin/wz18 $mode && head -n 1 /tmp/wz18.health"
  if($LASTEXITCODE){throw 'Режим не подтверждён.'}
  Write-Host "Выбран режим $($names[$Action])" -ForegroundColor Green
 } catch {Write-Host $_ -ForegroundColor Red}
 [void](Read-Host 'Enter для выхода');return
}
$geoCache=@{}
function Show-WarzoneFrame([string[]]$Rows){
 $vps=($Rows -match '^vps ' |Select-Object -First 1) -split ' '
 $state=($Rows -match '^mode='|Select-Object -First 1)
 $game=($Rows -match '^game '|Select-Object -First 1) -split ' '
 $rtt=($Rows -match '^rtt '|Select-Object -First 1) -split ' '
 if(!$state){throw 'Нет ответа от монитора.'}
 Write-Host "Call of Duty: Warzone   |   $(Get-Date -Format HH:mm:ss)   |   10 с" -ForegroundColor Cyan
 Write-Host $state
 Write-Host ($Rows -match '^health=')
 Write-Host "PL  $($vps[1])    DE  $($vps[2])"
 if(!$game[1]){Write-Host 'Поток матча пока не обнаружен.' -ForegroundColor Yellow;return}
 $addr=$game[1]
 $place=''
 if($Geo -and $addr -match '^\d{1,3}(\.\d{1,3}){3}$'){
  if(!$geoCache.ContainsKey($addr)){
   try{
    $loc=Invoke-RestMethod -Uri "https://ipwho.is/$addr" -TimeoutSec 3
    if($loc.success){$geoCache[$addr]=("$($loc.country), $($loc.city)" -replace '[\x00-\x1f]','')}else{$geoCache[$addr]='место неизвестно'}
   }catch{$geoCache[$addr]='место неизвестно'}
  }
  $place=$geoCache[$addr]
 }
 $via=$names[$game[3]]
 if(!$via){$via='не подтверждён'}
 Write-Host "Сервер  $($addr):$($game[2])  $place"
 Write-Host "Текущий выход  $via    ↑ $($game[4])  ↓ $($game[5]) пакетов за 2 с" -ForegroundColor Cyan
 if($rtt[1] -and $rtt[2] -and $state -match '^mode=direct'){
  $colors=@('Gray','Gray')
  if($rtt[1] -match '^\d+(\.\d+)?$' -and $rtt[2] -match '^\d+(\.\d+)?$' -and [double]$rtt[1] -ne [double]$rtt[2]){
   if([double]$rtt[1] -lt [double]$rtt[2]){$colors=@('Green','Red')}else{$colors=@('Red','Green')}
  }
  Write-Host "Польша     $($rtt[1]) мс  ($($rtt[4])/5)" -ForegroundColor $colors[0]
  Write-Host "Германия   $($rtt[2]) мс  ($($rtt[5])/5)" -ForegroundColor $colors[1]
  if($state -match 'preference=auto'){Write-Host "Auto для нового соединения  $($names[$rtt[3]])"}
 }else{Write-Host 'Нет свежей пары UDP-замеров.'}
}
do {
 $t=[Diagnostics.Stopwatch]::StartNew()
 try{
  $rows=@(& $ssh @base -o BatchMode=yes "root@$Router" '/etc/wz18/snapshot')
  if($Action -eq 'Status'){Clear-Host}
  if($LASTEXITCODE){throw 'Проверьте ключ SSH, known_hosts и установку GRE на OpenWrt.'}
  Show-WarzoneFrame $rows
 }catch{Write-Host $_ -ForegroundColor Yellow}
 if($Action -eq 'Once'){break}
 Write-Host 'Ctrl+C для выхода' -ForegroundColor DarkGray
 Start-Sleep -Milliseconds ([Math]::Max(100,10000-[int]$t.ElapsedMilliseconds))
}while($true)

