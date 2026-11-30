# Runs the standalone scenarios (src\Metalama\tests\Standalone) on Windows ARM64, against the Metalama.Compiler
# package of a build that ran elsewhere. Started by the TestWinArm64 TeamCity configuration (eng-Metalama\src\Program.cs),
# which downloads that package and writes eng-Metalama\Versions.g.props before this script runs.
#
# What it exists to cover is tasks\net472-arm64, the compiler deployment that Metalama.Compiler.props selects when the
# desktop MSBuild runs natively on ARM64 (#104, #196). Nothing on x64 loads it.

[CmdletBinding()]
param(
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'

if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne [System.Runtime.InteropServices.Architecture]::Arm64)
{
    throw "This script must run on Windows ARM64. The operating system architecture is $([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)."
}

# The engineering tool starts MSBuild\Current\Bin\MSBuild.exe unless ENG_MSBUILD_EXE says otherwise, and that one does
# not run as a native ARM64 process. Windows sets PROCESSOR_ARCHITECTURE per process, so under emulation it does not read
# ARM64, Metalama.Compiler.props falls back to tasks\net472, and every scenario passes without touching the ARM64 payload.
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'

if (-not (Test-Path $vswhere))
{
    throw "vswhere.exe was not found at '$vswhere'. Visual Studio or Build Tools must be installed on the agent."
}

$installationPath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -property installationPath

if (-not $installationPath)
{
    throw 'No Visual Studio or Build Tools installation with MSBuild was found.'
}

$msbuild = Join-Path $installationPath 'MSBuild\Current\Bin\arm64\MSBuild.exe'

if (-not (Test-Path $msbuild))
{
    throw "The native ARM64 MSBuild was not found at '$msbuild'."
}

Write-Host "Using '$msbuild'."
$env:ENG_MSBUILD_EXE = $msbuild

$repoDirectory = Split-Path $PSScriptRoot -Parent

# --solution implies --no-dependencies: the scenarios run against the downloaded package, and Roslyn is not built here.
& (Join-Path $repoDirectory 'Build.ps1') test --configuration $Configuration --solution 2 --include-tests

if ($LASTEXITCODE -ne 0)
{
    exit $LASTEXITCODE
}

# Under the default bridged configuration the desktop MSBuild loads tasks\net10.0, so only the 'framework' entry of
# Issue199CoreTargetsPath, which sets RoslynCompilerType=Framework, reaches tasks\net472-arm64. Its log records the
# task assembly it resolved. Asserting it here keeps a green run from meaning that the ARM64 payload was never loaded.
$log = Join-Path $repoDirectory 'artifacts\logs\Issue199CoreTargetsPath.csproj.framework.Rebuild.log'

if (-not (Test-Path $log))
{
    Write-Error "'$log' was not found, so it cannot be confirmed that the scenarios loaded tasks\net472-arm64."
    exit 1
}

if (-not (Select-String -Path $log -SimpleMatch -Quiet -Pattern 'tasks\net472-arm64\Microsoft.Build.Tasks.CodeAnalysis.dll'))
{
    Write-Error "'$log' does not show tasks\net472-arm64\Microsoft.Build.Tasks.CodeAnalysis.dll as the resolved task assembly. The scenarios did not exercise the ARM64 payload."
    exit 1
}

Write-Host 'The framework scenarios ran on tasks\net472-arm64.'
exit 0
