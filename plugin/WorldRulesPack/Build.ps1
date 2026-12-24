param(
    [Parameter(Mandatory)][string]$Managed,
    [Parameter(Mandatory)][string]$Core,
    [Parameter(Mandatory)][long]$WorldUid,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$WorldName,
    [ValidateSet('server','client')][string]$Target='server',
    [string]$Compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
)
$ErrorActionPreference = 'Stop'
$Managed = (Resolve-Path $Managed).Path
$Core = (Resolve-Path $Core).Path
$out = Join-Path $PSScriptRoot "build\$Target"
New-Item -ItemType Directory -Force $out | Out-Null
function Invoke-Checked([string]$program, [string[]]$arguments) {
    & $program @arguments
    if ($LASTEXITCODE -ne 0) {throw "Failed to run $program ($LASTEXITCODE)"}
}
function Expand-Templates([string]$folder, [long]$uid, [string]$world) {
    foreach ($file in Get-ChildItem "$PSScriptRoot\$folder\*.cs.in") {
        $source = [IO.File]::ReadAllText($file.FullName)
        $source = $source.Replace('@UID@', $uid.ToString()).Replace('@WORLD@', $world).Replace('@SLUG@', $world.ToLowerInvariant())
        [IO.File]::WriteAllText((Join-Path $out $file.BaseName), $source)
    }
}
Push-Location $out
try {
    foreach ($folder in 'server','client','tests') {Expand-Templates $folder 987654 'SyntheticWorld'}
    Invoke-Checked $Compiler @('/nologo','/out:RulesTest.exe','TestRules.cs','PresetList.cs')
    Invoke-Checked "$out\RulesTest.exe" @()
    Invoke-Checked $Compiler @('/nologo','/out:ClientTest.exe','ScopeTest.cs','SemPerdas.cs')
    Invoke-Checked "$out\ClientTest.exe" @()
    Invoke-Checked $Compiler @('/nologo','/out:XpTest.exe','TestXp.cs','MundoSkills.cs')
    Invoke-Checked "$out\XpTest.exe" @()
    Invoke-Checked $Compiler @('/nologo','/out:FishTest.exe','TestFish.cs','MundoFish.cs')
    Invoke-Checked "$out\FishTest.exe" @()
    Expand-Templates $Target $WorldUid $WorldName
    $flags = @('/nologo','/noconfig','/nostdlib','/target:library','/optimize+',"/r:$Core\BepInEx.dll","/r:$Core\0Harmony.dll")
    foreach ($ref in 'mscorlib','System','System.Core','netstandard','assembly_valheim','UnityEngine','UnityEngine.CoreModule') {
        $flags += "/r:$Managed\$ref.dll"
    }
    if ($Target -eq 'server') {
        Invoke-Checked $Compiler ($flags + @("/r:$Managed\assembly_utils.dll",'/out:MundoFish.dll','MundoFish.cs'))
        Invoke-Checked $Compiler ($flags + @('/out:MundoRules.dll','MundoRules.cs','PresetList.cs'))
        Invoke-Checked $Compiler ($flags + @('/out:MundoSkills.dll','MundoSkills.cs'))
    } else {
        Invoke-Checked $Compiler ($flags + @('/out:SemPerdas.dll','SemPerdas.cs'))
    }
} finally {Pop-Location}
