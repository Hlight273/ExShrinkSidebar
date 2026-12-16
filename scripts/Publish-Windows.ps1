#Requires -Version 7.0

<#
.SYNOPSIS
发布 Windows x64 自包含单文件 EXE，并生成可分发的 ZIP。
.PARAMETER RepoRoot
待发布的源码目录，默认使用脚本所在仓库。
.PARAMETER NoOpen
跳过打开产物目录，供 GitHub Actions 等非交互环境使用。
.OUTPUTS
返回生成的 ZIP 文件对象，供工作流获取绝对路径。
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$NoOpen
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$repoPath = (Resolve-Path -LiteralPath $RepoRoot).ProviderPath
$solutionPath = Join-Path $repoPath 'ExShrinkSidebar.sln'
if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
    throw "Solution not found: $solutionPath"
}

# 完整版 MSBuild 才能解析本项目的 SHDocVw COM 引用。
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

# 暂存和替换都在仓库内执行，避免目录联接将发布操作重定向到其他位置。
foreach ($dir in @($objDir, $distDir, $packageDir)) {
    $item = Get-Item -LiteralPath $dir -Force -ErrorAction SilentlyContinue
    if ($item -and (-not $item.PSIsContainer -or $item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint))) {
        throw "Expected a regular directory: $dir"
    }
}
[IO.Directory]::CreateDirectory($distDir) | Out-Null
[IO.Directory]::CreateDirectory($objDir) | Out-Null

# 同一工作区的 MSBuild 输出和 dist 由一次打包独占，避免同时发布时交叉替换产物。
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
    '/p:IncludeNativeLibrariesForSelfExtract=true'
    '/p:IncludeAllContentForSelfExtract=true'
    '/p:CopyOutputSymbolsToPublishDirectory=false'
    "/p:PublishDir=$publishDir"
    '/nologo'
    '/v:minimal'
)
try {
    & $msbuild @publishArguments | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "MSBuild publish failed with exit code $LASTEXITCODE."
    }

    $publishedItems = @(Get-ChildItem -LiteralPath $publishDir -Force)
    if ($publishedItems.Count -ne 1 -or $publishedItems[0].PSIsContainer -or $publishedItems[0].Name -cne $exeName) {
        throw "Expected a single $exeName in $publishDir."
    }
    Compress-Archive -LiteralPath $publishedItems[0].FullName -DestinationPath (Join-Path $publishDir $zipName)

    # 完整打包后才替换 dist。只接管脚本生成的文件，保留用户放在目录里的其他内容。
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
            # 回滚失败时保留备份目录，防止清理步骤删除上一次成功产物。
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

Write-Host "EXE: $exePath"
Write-Host "ZIP: $zipPath"
Write-Host "Output folder: $packageDir"
if (-not $NoOpen) {
    Start-Process -FilePath explorer.exe -ArgumentList ('"{0}"' -f $packageDir)
}

Get-Item -LiteralPath $zipPath
