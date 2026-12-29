param(
    [Parameter(Mandatory)][string]$Managed,
    [Parameter(Mandatory)][long]$WorldUid,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$WorldName
)
$ErrorActionPreference = 'Stop'
$managedPath = (Resolve-Path -LiteralPath $Managed).Path
$out = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'MundoDeath.cs.in'))
$source = $template.Replace('@UID@', $WorldUid.ToString()).Replace('@NAME@', $WorldName)
[IO.File]::WriteAllText((Join-Path $out 'MundoDeath.cs'), $source)
dotnet build (Join-Path $PSScriptRoot 'MundoDeath.csproj') -c Release "-p:ValheimManaged=$managedPath"
if ($LASTEXITCODE) { throw 'MundoDeath build failed' }
