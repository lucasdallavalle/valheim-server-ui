param(
    [Parameter(Mandatory=$true)][string]$Managed,
    [Parameter(Mandatory=$true)][string]$ConditionalSync,
    [switch]$Probe
)
$ErrorActionPreference="Stop"
$compiler="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
$refs=@("BepInEx","0Harmony","assembly_valheim","assembly_utils","UnityEngine","UnityEngine.CoreModule","UnityEngine.PhysicsModule","UnityEngine.IMGUIModule","UnityEngine.TextRenderingModule","UnityEngine.AudioModule","UnityEngine.AnimationModule","UnityEngine.InputLegacyModule") | ForEach-Object {"/r:$Managed/$_.dll"}
$refs += "/r:$ConditionalSync"
& $compiler /nologo /codepage:65001 /r:netstandard.dll /t:library /optimize+ /out:MundoCraftSync.dll @refs MundoCraftSync.cs SceneClock24.cs Scenes24.cs Actors24.cs AchievementSession26.cs Achievements26.cs
if ($LASTEXITCODE) { throw "Plugin build failed" }
if ($Probe) {
    & $compiler /nologo /codepage:65001 /r:netstandard.dll /t:library /optimize+ /out:Probe.dll /r:MundoCraftSync.dll @refs Probe.cs
    if ($LASTEXITCODE) { throw "Test probe build failed" }
}
