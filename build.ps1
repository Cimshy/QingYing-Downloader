param(
    [switch]$SkipRuntime,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'

$projectRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$sourceRoot = Join-Path $projectRoot 'src'
$distRoot = [System.IO.Path]::GetFullPath((Join-Path $projectRoot 'dist'))
$appRoot = Join-Path $distRoot 'QingYing-Downloader'
$runtimeSource = Join-Path $projectRoot 'upstream-latest\dist\douyin-dl-sidecar'
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not $distRoot.StartsWith($projectRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'Refusing to clean a build directory outside the project root.'
}

if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The Windows C# compiler was not found.'
}

if (Test-Path -LiteralPath $distRoot) {
    $distItem = Get-Item -LiteralPath $distRoot -Force
    if (-not $distItem.PSIsContainer -or $distItem.Attributes.ToString().Contains('ReparsePoint')) {
        throw 'The build directory is not a normal directory.'
    }
    Remove-Item -LiteralPath $distRoot -Recurse -Force
}

New-Item -ItemType Directory -Path $appRoot -Force | Out-Null

$sources = Get-ChildItem -LiteralPath $sourceRoot -Filter '*.cs' -File |
    Sort-Object Name |
    ForEach-Object { $_.FullName }

$compilerArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    '/debug:pdbonly',
    ('/out:' + (Join-Path $appRoot 'QingYing.exe')),
    ('/win32manifest:' + (Join-Path $projectRoot 'app.manifest')),
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Runtime.Serialization.dll',
    '/reference:System.Security.dll'
) + $sources

& $compiler $compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }

if (-not $SkipTests) {
    $testOutput = Join-Path $distRoot 'QingYing.Tests.exe'
    $testSources = @(
        (Join-Path $sourceRoot 'AppModels.cs'),
        (Join-Path $sourceRoot 'AppStateStore.cs'),
        (Join-Path $sourceRoot 'LinkParser.cs'),
        (Join-Path $sourceRoot 'OutputInterpreter.cs'),
        (Join-Path $sourceRoot 'SearchResultParser.cs'),
        (Join-Path $projectRoot 'tests\TestRunner.cs')
    )
    & $compiler /nologo /target:exe /platform:x64 /optimize+ "/out:$testOutput" /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll /reference:System.Security.dll $testSources
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & $testOutput
    if ($LASTEXITCODE -ne 0) { throw 'Automated tests failed.' }
}

if (-not $SkipRuntime) {
    if (-not (Test-Path -LiteralPath $runtimeSource -PathType Container)) {
        throw 'The patched upstream backend was not found. Build upstream-latest first or use -SkipRuntime.'
    }
    $runtimeTarget = Join-Path $appRoot 'runtime'
    New-Item -ItemType Directory -Path $runtimeTarget -Force | Out-Null
    Copy-Item -LiteralPath $runtimeSource -Destination $runtimeTarget -Recurse
}

New-Item -ItemType Directory -Path (Join-Path $appRoot 'licenses') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination (Join-Path $appRoot 'README.md')
Copy-Item -LiteralPath (Join-Path $projectRoot 'LICENSE') -Destination (Join-Path $appRoot 'LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $projectRoot 'THIRD_PARTY_NOTICES.md') -Destination (Join-Path $appRoot 'THIRD_PARTY_NOTICES.md')
Copy-Item -LiteralPath (Join-Path $projectRoot 'licenses\jiji262-douyin-downloader-LICENSE.txt') -Destination (Join-Path $appRoot 'licenses')

$measure = Get-ChildItem -LiteralPath $appRoot -File -Recurse | Measure-Object -Property Length -Sum
Write-Output ('BUILD_OK=' + $appRoot)
Write-Output ('FILES=' + $measure.Count)
Write-Output ('SIZE_MB=' + [Math]::Round($measure.Sum / 1MB, 1))
