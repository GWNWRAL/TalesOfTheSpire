param(
    [Parameter(Mandatory)]
    [string] $Godot,
    [string] $Output = (Join-Path $PSScriptRoot '../bin/Release/net9.0/TalesOfTheSpire.pck')
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Godot'
$source = Join-Path $PSScriptRoot 'source/painted'
$pack = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Force (Split-Path $pack) | Out-Null

function Invoke-Godot([string[]] $GodotArgs) {
    & $Godot --headless --path $project @GodotArgs
    if ($LASTEXITCODE -ne 0) { throw "Godot asset build failed ($LASTEXITCODE)." }
}

Invoke-Godot @('--script', 'res://build_art.gd', '--', 'slice', $source)
Invoke-Godot @('--editor', '--import')
Invoke-Godot @('--script', 'res://build_art.gd', '--', 'pack', $pack)
