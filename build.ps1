$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
 $hashes=foreach($name in 'Warzone-Setup','Warzone-Preview'){
  $out=Join-Path $PWD "$name.exe"
  $kind=if($name -eq 'Warzone-Setup'){'FULL'}else{'DEMO'}
  & $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll "/define:$kind" "/out:$out" /resource:warzone-gre.sh,warzone-gre.sh /resource:podkop-ports.sh,podkop-ports.sh /resource:Warzone.ps1,Warzone.ps1 /resource:checks.sh,checks.sh *.cs |Out-Host
  if($LASTEXITCODE){throw 'Compile error'}
  $err=[IO.Path]::GetTempFileName()
  try{
   $proc=Start-Process -FilePath $out -ArgumentList '--self-test' -RedirectStandardError $err -WindowStyle Hidden -PassThru -Wait
   if($proc.ExitCode){Get-Content $err |Out-Host;throw 'Self-test failed'}
  }finally{Remove-Item -LiteralPath $err}
  "$((Get-FileHash $out).Hash.ToLowerInvariant())  $name.exe"
 }
 $hashes | Set-Content SHA256SUMS.txt -Encoding ascii
 $hashes
}finally{Pop-Location}
