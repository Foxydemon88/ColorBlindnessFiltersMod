$ErrorActionPreference = 'Stop'
$output = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot 'Core') -Filter '*.cs' | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'Tests\CoreTests.cs'
& $compiler /nologo /target:exe /warn:4 "/out:$output\CoreTests.exe" $sources
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& (Join-Path $output 'CoreTests.exe')
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
