<#
.SYNOPSIS
    Builds Project XNA with the plain .NET Framework 4 C# compiler. XNA Game Studio is not required.

.DESCRIPTION
    Compiles every <Compile Include> of "Project XNA.csproj" with the C# 5 compiler that ships with the
    .NET Framework (csc.exe, v4.0.30319) against the XNA Framework 4.0 assemblies. Only the XNA Framework
    Redistributable 4.0 has to be installed. The project file stays the single list of source files, so a
    build from Visual Studio and a build from this script always compile the same set.

    The content project (tile PNG -> XNB) is not built here. The game runs without the Content folder:
    textures fall back to procedural drawing.

    Output: Project XNA\Project XNA\bin\x86\<Configuration>\Project XNA.exe

.PARAMETER Configuration
    Debug (default) or Release. Same defines and optimisation settings as the project file.

.PARAMETER XnaPath
    Folder that holds the XNA 4.0 assemblies (searched recursively). Default: the Global Assembly Cache,
    which is where the redistributable installs them.

.PARAMETER CscPath
    Full path of the C# compiler to use. Default: %WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

.EXAMPLE
    .\build.ps1

.EXAMPLE
    .\build.ps1 -Configuration Release

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build.ps1
    Use this form when the execution policy blocks unsigned scripts.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    [string]$XnaPath,

    [string]$CscPath
)

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

function Fail([string]$message) {
    Write-Host ("ERROR: " + $message) -ForegroundColor Red
    exit 1
}

# --- PATHS ---

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Join-Path (Join-Path $repoRoot 'Project XNA') 'Project XNA'
$projectFile = Join-Path $projectDir 'Project XNA.csproj'
if (-not (Test-Path -LiteralPath $projectFile)) {
    Fail "Project file not found: $projectFile"
}

# --- COMPILER ---

if (-not $CscPath) {
    if (-not $env:WINDIR) {
        Fail 'This script needs Windows (or pass -CscPath and -XnaPath explicitly).'
    }
    $CscPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $CscPath)) {
    Fail "C# compiler not found: $CscPath. The .NET Framework 4 (or a newer 4.x) provides it."
}

# --- XNA REFERENCES ---

$xnaAssemblies = @(
    'Microsoft.Xna.Framework',
    'Microsoft.Xna.Framework.Game',
    'Microsoft.Xna.Framework.Graphics'
)
$xnaVersionFolder = 'v4.0_4.0.0.0__842cf8be1de50553'

$references = @()
foreach ($name in $xnaAssemblies) {
    $candidates = @()
    if ($XnaPath) {
        if (-not (Test-Path -LiteralPath $XnaPath)) { Fail "XnaPath not found: $XnaPath" }
        $candidates = @(Get-ChildItem -LiteralPath $XnaPath -Recurse -Filter "$name.dll" -File)
    }
    else {
        if (-not $env:WINDIR) { Fail 'Pass -XnaPath: there is no Global Assembly Cache to search outside Windows.' }
        foreach ($gac in @('GAC_32', 'GAC_MSIL')) {
            $assemblyDir = Join-Path (Join-Path (Join-Path $env:WINDIR 'Microsoft.NET\assembly') $gac) $name
            if (Test-Path -LiteralPath $assemblyDir) {
                $candidates += @(Get-ChildItem -LiteralPath $assemblyDir -Recurse -Filter "$name.dll" -File)
            }
        }
    }

    # Prefer the 4.0.0.0 build when several versions sit side by side.
    $match = @($candidates | Where-Object { $_.Directory.Name -eq $xnaVersionFolder }) + @($candidates)
    if ($match.Count -eq 0) {
        Fail ("XNA Framework 4.0 assembly '$name.dll' was not found. " +
              'Install the Microsoft XNA Framework Redistributable 4.0, or pass -XnaPath <folder with the XNA assemblies>.')
    }
    $references += $match[0].FullName
}

# --- SOURCE LIST (from the project file) ---

[xml]$project = Get-Content -LiteralPath $projectFile -Raw
$ns = New-Object System.Xml.XmlNamespaceManager($project.NameTable)
$ns.AddNamespace('m', 'http://schemas.microsoft.com/developer/msbuild/2003')

$separator = [System.IO.Path]::DirectorySeparatorChar
$sources = @($project.SelectNodes('//m:Compile/@Include', $ns) | ForEach-Object { $_.Value.Replace('\', $separator) })
if ($sources.Count -eq 0) {
    Fail "No <Compile Include> entries found in $projectFile"
}

$missing = @($sources | Where-Object { -not (Test-Path -LiteralPath (Join-Path $projectDir $_)) })
if ($missing.Count -gt 0) {
    Fail ("Listed in 'Project XNA.csproj' but missing on disk: " + ($missing -join ', '))
}

# A .cs file that is not in the project file is skipped by Visual Studio too, so it is only worth a warning.
$onDisk = @(Get-ChildItem -LiteralPath $projectDir -Recurse -Filter '*.cs' -File |
    ForEach-Object { $_.FullName.Substring($projectDir.Length + 1) } |
    Where-Object { $_ -notmatch '^(bin|obj)[\\/]' })
$unlisted = @($onDisk | Where-Object { $sources -notcontains $_ })
if ($unlisted.Count -gt 0) {
    Write-Warning ("Not compiled, because 'Project XNA.csproj' does not list them: " + ($unlisted -join ', '))
}

# --- RESPONSE FILE ---
# Every path is relative to the project folder (the compiler runs there), so the file stays valid when the
# repository lives under a path with spaces or non-ASCII characters.

$outDir = Join-Path (Join-Path 'bin' 'x86') $Configuration
$objDir = Join-Path (Join-Path 'obj' 'x86') $Configuration
$exe = Join-Path $outDir 'Project XNA.exe'
$responseFile = Join-Path $objDir 'csc.rsp'

$lines = @(
    '-nologo',
    '-target:winexe',
    '-platform:x86',
    '-warn:4',
    '-fullpaths',   # absolute paths in diagnostics: clickable in editors, and CI can pin them to the changed line
    ('-out:"{0}"' -f $exe),
    '-win32icon:Game.ico'
)
if ($Configuration -eq 'Debug') {
    $lines += @('-define:DEBUG;TRACE;WINDOWS', '-debug:full', '-optimize-')
}
else {
    $lines += @('-define:TRACE;WINDOWS', '-debug:pdbonly', '-optimize+')
}
foreach ($reference in $references) { $lines += ('-reference:"{0}"' -f $reference) }
foreach ($source in $sources) { $lines += ('"{0}"' -f $source) }

# --- COMPILE ---

Push-Location -LiteralPath $projectDir
try {
    New-Item -ItemType Directory -Force -Path $outDir, $objDir | Out-Null

    # UTF-8 with a byte order mark: the encoding MSBuild itself uses for compiler response files.
    $utf8WithBom = New-Object System.Text.UTF8Encoding($true)
    [System.IO.File]::WriteAllLines((Join-Path $projectDir $responseFile), [string[]]$lines, $utf8WithBom)

    Write-Host ("Compiling {0} source files ({1}, x86)..." -f $sources.Count, $Configuration)
    & $CscPath ('@' + $responseFile)
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($exitCode -ne 0) {
    Write-Host ("Build FAILED (compiler exit code {0})." -f $exitCode) -ForegroundColor Red
    exit $exitCode
}

Write-Host ("Build succeeded: {0}" -f (Join-Path $projectDir $exe)) -ForegroundColor Green
