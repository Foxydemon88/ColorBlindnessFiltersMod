param([string]$GameDir = 'C:\Games\Alta\A Township Tale')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$managed = Join-Path $GameDir 'A Township Tale_Data\Managed'
$loader = Join-Path $GameDir 'MelonLoader\net35'
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$tablet = Join-Path $GameDir 'Mods\TabletUILib-PC.dll'
if (-not (Test-Path -LiteralPath $tablet)) { $tablet = Join-Path $GameDir 'Mods\TabletUILib.dll' }
$required = @(
    (Join-Path $loader 'MelonLoader.dll'),
    (Join-Path $loader '0Harmony.dll'),
    $tablet,
    (Join-Path $GameDir 'Plugins\TavernLib.dll'),
    (Join-Path $managed 'Unity.Postprocessing.Runtime.dll')
)
foreach ($path in $required + @($compiler)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing dependency: $path" }
}
$output = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$references = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' | ForEach-Object { '/r:' + $_.FullName })
$references += @($required[0..3] | ForEach-Object { '/r:' + $_ })
$sources = @((Join-Path $root 'Mod.cs'), (Join-Path $root 'RadialIcon.cs')) + @(Get-ChildItem (Join-Path $root 'Core') -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /target:library /nostdlib+ /noconfig /optimize+ /warn:4 "/out:$output\ColorBlindMod.dll" $references $sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)" }
Get-Item -LiteralPath (Join-Path $output 'ColorBlindMod.dll') | Select-Object FullName, Length
