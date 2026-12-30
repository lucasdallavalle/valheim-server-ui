param(
 [Parameter(Mandatory)][string]$Managed,
 [Parameter(Mandatory)][string]$Core,
 [Parameter(Mandatory)][long]$WorldUid,
 [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$WorldName,
 [string]$Go='go.exe'
)
$ErrorActionPreference='Stop'
$m=(Resolve-Path $Managed).Path
$corePath=(Resolve-Path $Core).Path
$w=Join-Path $PSScriptRoot build
New-Item -ItemType Directory -Force -Path $w | Out-Null
if((Get-FileHash "$m\assembly_valheim.dll").Hash -ne 'ee143639d82bb35ed40aa5184540443181c462d6e8f7527fea1523c03d75480e'){
 throw 'Recheck the game assembly and patch signatures before updating this build.'
}
"namespace MundoNetwork {internal static class World { public const long Id=${WorldUid}L;public const string Name=`"$WorldName`";}}" | Set-Content "$w\WorldNetwork.cs" -Encoding UTF8
$oldOS=$env:GOOS
$oldArch=$env:GOARCH
$oldCGO=$env:CGO_ENABLED
Push-Location $PSScriptRoot
try {
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /out:$w\PolicyTests.exe Policy.cs PolicyTest.cs
if($LASTEXITCODE){throw 'test compilation'}
& "$w\PolicyTests.exe"
if($LASTEXITCODE){throw 'policy tests'}
$refs=@("mscorlib","System","System.Core","netstandard","assembly_valheim","assembly_utils","UnityEngine","UnityEngine.CoreModule","SoftReferenceableAssets","com.rlabrecque.steamworks.net","Newtonsoft.Json")|ForEach-Object {"/r:$m\$_.dll"}
& $csc /nologo /target:library /nostdlib /noconfig /optimize+ /out:$w\MundoNetwork.dll @refs "/r:$corePath\BepInEx.dll" "/r:$corePath\0Harmony.dll" "$w\WorldNetwork.cs" Policy.cs MundoNetwork.cs Performance.cs V19.cs
if($LASTEXITCODE){throw "build failed"}
 Set-Location panel
 & $Go test .
 if($LASTEXITCODE){throw 'panel tests'}
 $env:GOOS='linux'
 $env:GOARCH='amd64'
 $env:CGO_ENABLED='0'
 & $Go build -trimpath -o "$w\network-panel" .
 if($LASTEXITCODE){throw 'panel build'}
 Get-FileHash "$w\MundoNetwork.dll","$w\network-panel"
} finally {
 $env:GOOS=$oldOS
 $env:GOARCH=$oldArch
 $env:CGO_ENABLED=$oldCGO
 Pop-Location
}
