#Requires -Version 5.1

<#
.SYNOPSIS
Publish a self-contained Windows x64 executable and package it as a ZIP.
.PARAMETER RepoRoot
Source directory to publish. Defaults to the repository containing this script.
.PARAMETER NoOpen
Skip opening the output folder and waiting for input in automated runs.
.OUTPUTS
With -NoOpen, returns the ZIP file object so callers can read its absolute path.
#>
[CmdletBinding()]
param(
    [string]$RepoRoot,
    [switch]$NoOpen
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$publishOutput = @()
try {
    # Windows PowerShell 5.1 can evaluate parameter defaults before setting PSScriptRoot.
    if (-not $PSBoundParameters.ContainsKey('RepoRoot')) {
        $RepoRoot = Split-Path -Parent $PSScriptRoot
    }
    $repoPath = (Resolve-Path -LiteralPath $RepoRoot).ProviderPath
    $solutionPath = Join-Path $repoPath 'ExShrinkSidebar.sln'
    if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
        throw "Solution not found: $solutionPath"
    }

    # Full MSBuild is required to resolve the SHDocVw COM reference.
    $msbuild = (Get-Command MSBuild.exe -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1).Source
    if (-not $msbuild) {
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        if (Test-Path -LiteralPath $vswhere -PathType Leaf) {
            $msbuildPaths = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe'
            if ($LASTEXITCODE -ne 0) {
                throw "vswhere failed with exit code $LASTEXITCODE."
            }
            $msbuild = $msbuildPaths | Select-Object -First 1
        }
    }
    if (-not $msbuild) {
        throw 'MSBuild.exe not found. Install Visual Studio or Build Tools with .NET desktop development and the .NET 8 SDK.'
    }

    $distDir = Join-Path $repoPath 'dist'
    $objDir = Join-Path $repoPath 'obj'
    $packageDir = Join-Path $distDir 'windows-x64'
    $exeName = 'ExShrinkSidebar.exe'
    $zipName = 'ExShrinkSidebar-Windows.zip'
    $exePath = Join-Path $packageDir $exeName
    $zipPath = Join-Path $packageDir $zipName

    # Reject directory junctions that could redirect publishing outside the repository.
    foreach ($dir in @($objDir, $distDir, $packageDir)) {
        $item = Get-Item -LiteralPath $dir -Force -ErrorAction SilentlyContinue
        if ($item -and (-not $item.PSIsContainer -or $item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint))) {
            throw "Expected a regular directory: $dir"
        }
    }
    [IO.Directory]::CreateDirectory($distDir) | Out-Null
    [IO.Directory]::CreateDirectory($objDir) | Out-Null

    # Lock the workspace so concurrent runs cannot overwrite each other's output.
    $lockPath = Join-Path $objDir 'windows-package.lock'
    $packageLock = [IO.FileStream]::new($lockPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write,
        [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
    $stagingDir = Join-Path $objDir ('windows-package-' + [guid]::NewGuid().ToString('N'))
    $publishDir = Join-Path $stagingDir 'publish'
    $previousDir = Join-Path $stagingDir 'previous'

    $publishArguments = @(
        $solutionPath
        '/restore'
        '/t:Publish'
        '/p:Configuration=Release'
        '/p:RuntimeIdentifier=win-x64'
        '/p:SelfContained=true'
        '/p:PublishSingleFile=true'
        '/p:PublishTrimmed=false'
        '/p:PreferredUILang=en-US'
        '/p:IncludeNativeLibrariesForSelfExtract=true'
        '/p:IncludeAllContentForSelfExtract=true'
        '/p:CopyOutputSymbolsToPublishDirectory=false'
        "/p:PublishDir=$publishDir"
        '/nologo'
        '/v:minimal'
    )
    try {
        # Set the language for MSBuild and its .NET SDK tools for this invocation.
        $previousVsLang = $env:VSLANG
        $previousDotnetUiLanguage = $env:DOTNET_CLI_UI_LANGUAGE
        try {
            $env:VSLANG = '1033'
            $env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
            & $msbuild @publishArguments | Tee-Object -Variable publishOutput | Out-Host
        } finally {
            $env:VSLANG = $previousVsLang
            $env:DOTNET_CLI_UI_LANGUAGE = $previousDotnetUiLanguage
        }
        if ($LASTEXITCODE -ne 0) {
            throw "MSBuild publish failed with exit code $LASTEXITCODE."
        }

        $publishedItems = @(Get-ChildItem -LiteralPath $publishDir -Force)
        if ($publishedItems.Count -ne 1 -or $publishedItems[0].PSIsContainer -or $publishedItems[0].Name -cne $exeName) {
            throw "Expected a single $exeName in $publishDir."
        }
        Compress-Archive -LiteralPath $publishedItems[0].FullName -DestinationPath (Join-Path $publishDir $zipName)

        # Replace the previous package only once the new archive is complete.
        if (Test-Path -LiteralPath $packageDir) {
            $unexpectedItems = Get-ChildItem -LiteralPath $packageDir -Force | Where-Object {
                $_.PSIsContainer -or $_.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or $_.Name -notin @($exeName, $zipName)
            }
            if ($unexpectedItems) {
                throw "Unexpected files in the package directory: $packageDir"
            }
            [IO.Directory]::Move($packageDir, $previousDir)
        }
        try {
            [IO.Directory]::Move($publishDir, $packageDir)
        } catch {
            if (Test-Path -LiteralPath $previousDir -PathType Container) {
                # Keep the backup available if the rollback fails.
                try {
                    [IO.Directory]::Move($previousDir, $packageDir)
                } catch {
                    throw "Could not restore the previous package. It is available at $previousDir. $_"
                }
            }
            throw
        }
        if (Test-Path -LiteralPath $previousDir -PathType Container) {
            Remove-Item -LiteralPath (Join-Path $previousDir $exeName), (Join-Path $previousDir $zipName) -ErrorAction SilentlyContinue
            [IO.Directory]::Delete($previousDir)
        }
    } finally {
        try {
            if ((Test-Path -LiteralPath $stagingDir -PathType Container) -and
                -not (Test-Path -LiteralPath $previousDir -PathType Container)) {
                $resolvedStagingDir = (Resolve-Path -LiteralPath $stagingDir).ProviderPath
                if ([IO.Path]::GetDirectoryName($resolvedStagingDir) -ieq $objDir -and
                    -not (Get-Item -LiteralPath $resolvedStagingDir -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
                    Remove-Item -LiteralPath $resolvedStagingDir -Recurse -Force
                }
            }
        } finally {
            $packageLock.Dispose()
        }
    }

    $zipFile = Get-Item -LiteralPath $zipPath
    Write-Host "Publish complete."
    Write-Host "EXE: $exePath"
    Write-Host "ZIP: $zipPath"
    Write-Host "Output folder: $packageDir"
    if ($NoOpen) {
        $zipFile
    } else {
        Start-Process -FilePath explorer.exe -ArgumentList ('"{0}"' -f $packageDir)
        if ($Host.Name -eq 'ConsoleHost') {
            Write-Host 'Press Enter to exit.'
            [void][Console]::ReadLine()
        }
    }
} catch {
    $publishError = $_

    # Record each failure for review after the console closes.
    try {
        $logName = 'ExShrinkSidebar-Publish-{0:yyyyMMdd-HHmmssfff}-{1}.log' -f (Get-Date), $PID
        $logPath = Join-Path ([IO.Path]::GetTempPath()) $logName
        $logLines = @(
            "PowerShell $($PSVersionTable.PSVersion)"
            "Source: $RepoRoot"
            $publishOutput
            ($publishError | Format-List * -Force | Out-String -Width 240)
        )
        [IO.File]::WriteAllLines($logPath, [string[]]$logLines)
        Write-Host "Publish error log: $logPath"
    } catch {
        Write-Warning "Could not save the publish error log: $_"
    }
    throw $publishError
}
