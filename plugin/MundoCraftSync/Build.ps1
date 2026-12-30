param(
    [Parameter(Mandatory=$true)][string]$Managed,
    [Parameter(Mandatory=$true)][string]$ConditionalSync,
    [switch]$Probe
)
$ErrorActionPreference="Stop"
$compiler="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$refs=@("BepInEx","0Harmony","assembly_valheim","assembly_utils","UnityEngine","UnityEngine.CoreModule","UnityEngine.PhysicsModule") | ForEach-Object {"/r:$Managed/$_.dll"}
$refs += "/r:$ConditionalSync"
& $compiler /nologo /r:netstandard.dll /t:library /optimize+ /out:MundoCraftSync.dll @refs MundoCraftSync.cs
if ($LASTEXITCODE) { throw "Plugin build failed" }
if ($Probe) {
    & $compiler /nologo /r:netstandard.dll /t:library /optimize+ /out:Probe.dll /r:MundoCraftSync.dll @refs Probe.cs
    if ($LASTEXITCODE) { throw "Test probe build failed" }
}
