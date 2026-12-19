param([string]$Podkop="$PSScriptRoot\..\podkop-ports\podkop-ports.sh")
$ErrorActionPreference='Stop'
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(!(Test-Path $Podkop)){throw "Provide -Podkop path to podkop-ports.sh"}
$exe="$PSScriptRoot\Warzone-Setup.exe"
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" "/resource:$PSScriptRoot\warzone-gre.sh,warzone-gre.sh" "/resource:$Podkop,podkop-ports.sh" "/resource:$PSScriptRoot\Warzone.ps1,Warzone.ps1" "$PSScriptRoot\Wizard.cs"
if ($LASTEXITCODE){throw 'Build failed'}
$proc=Start-Process -FilePath $exe -ArgumentList '--self-test' -WindowStyle Hidden -PassThru -Wait
if ($proc.ExitCode){throw "Self-test failed: $($proc.ExitCode)"}
Get-FileHash $exe -Algorithm SHA256 | Format-List

