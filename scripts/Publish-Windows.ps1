#Requires -Version 5.1

<#
.SYNOPSIS
打包 Windows x64 发行版.旧标签仅构建原版.
.OUTPUTS
指定 -NoOpen 时输出本轮生成的 ZIP 文件对象.
#>
[CmdletBinding()]
param(
    [string]$RepoRoot,
    [switch]$NoOpen
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

# 备份、安装和回滚都可能遇到短时占用；只重试可恢复的访问冲突，不覆盖已有目录。
function Move-PackageDirectory {
    param([string]$Source, [string]$Destination)

    # 首次失败后最多再等三秒，避免长时间阻塞发布和清理共用锁。
    $maxAttempts = 4
    for ($attempt = 1; ; $attempt++) {
        try {
            [IO.Directory]::Move($Source, $Destination)
            return
        } catch {
            # 拒绝访问、共享冲突和锁冲突的 Win32 错误码分别为 5、32、33。
            $cause = $_.Exception.GetBaseException()
            if (($cause.HResult -band 0xffff) -notin 5, 32, 33) { throw }
            if ($attempt -ge $maxAttempts) {
                throw "Cannot move '$Source' to '$Destination'. Close running copies, Explorer windows or terminals using these folders and check write permissions. $($cause.Message)"
            }
            Write-Warning "Directory busy or access denied: $Source -> $Destination. Retrying in 1 second ($attempt/$maxAttempts)."
            Start-Sleep -Seconds 1
        }
    }
}

$publishOutput = @()
$retainedPackage = $null
$interactiveConsole = !$NoOpen -and $Host.Name -eq 'ConsoleHost' -and ![Console]::IsInputRedirected
try {
    # Windows PowerShell 5.1 设置脚本目录前可能已计算默认参数.
    if (-not $PSBoundParameters.ContainsKey('RepoRoot')) {
        $RepoRoot = Split-Path -Parent $PSScriptRoot
    }
    $repoPath = (Resolve-Path -LiteralPath $RepoRoot).ProviderPath
    $solutionPath = Join-Path $repoPath 'ExShrinkSidebar.sln'
    if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
        throw "Solution not found: $solutionPath"
    }

    # SHDocVw 的 COM 引用需要完整版 MSBuild.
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
    $artifacts = Join-Path $repoPath 'artifacts'
    $objDir = Join-Path $artifacts 'packaging'
    $packageDir = Join-Path $distDir 'windows-x64'
    $exeName = 'ExShrinkSidebar.exe'
    $zipName = 'ExShrinkSidebar-Windows.zip'
    # 依据目标提交的工程能力选择版本，禁止在 Lite 构建失败时降级.
    $dual = Test-Path -LiteralPath (Join-Path $repoPath 'src\ExShrinkSidebar\ExShrinkSidebar.csproj') -PathType Leaf
    $variants = [ordered]@{ Full = $zipName }
    if ($dual) { $variants.Lite = 'ExShrinkSidebar-Windows-Lite.zip' }

    # 拒绝可能将发布重定向到仓库外的目录链接.
    foreach ($dir in @($artifacts, $objDir, $distDir, $packageDir)) {
        $item = Get-Item -LiteralPath $dir -Force -ErrorAction SilentlyContinue
        if ($item -and (-not $item.PSIsContainer -or $item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint))) {
            throw "Expected a regular directory: $dir"
        }
    }
    [IO.Directory]::CreateDirectory($distDir) | Out-Null
    [IO.Directory]::CreateDirectory($objDir) | Out-Null

    # 发布与清理互斥，避免替换过程中丢失产物.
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
        '/p:PublishSingleFile=true'
        '/p:PublishTrimmed=false'
        '/p:PreferredUILang=en-US'
        '/p:IncludeNativeLibrariesForSelfExtract=true'
        '/p:IncludeAllContentForSelfExtract=true'
        '/p:CopyOutputSymbolsToPublishDirectory=false'
        '/nologo'
        '/v:minimal'
    )
    try {
        # 仅在本轮调用期间固定构建工具语言.
        $previousVsLang = $env:VSLANG
        $previousDotnetUiLanguage = $env:DOTNET_CLI_UI_LANGUAGE
        try {
            $env:VSLANG = '1033'
            $env:DOTNET_CLI_UI_LANGUAGE = 'en-US'
            foreach ($variant in $variants.Keys) {
                $output = if ($dual) { Join-Path $publishDir $variant } else { $publishDir }
                $selfContained = $variant -eq 'Full'
                & $msbuild @publishArguments "/p:SelfContained=$selfContained" "/p:PublishDir=$output" |
                    Tee-Object -Variable publishOutput | Out-Host
                if ($LASTEXITCODE -ne 0) {
                    throw "MSBuild $variant publish failed with exit code $LASTEXITCODE."
                }

                $items = @(Get-ChildItem -LiteralPath $output -Force)
                if ($items.Count -ne 1 -or $items[0].PSIsContainer -or $items[0].Name -cne $exeName) {
                    throw "Expected a single $exeName in $output."
                }
                Compress-Archive -LiteralPath $items[0].FullName -DestinationPath (Join-Path $publishDir $variants[$variant])
            }
        } finally {
            $env:VSLANG = $previousVsLang
            $env:DOTNET_CLI_UI_LANGUAGE = $previousDotnetUiLanguage
        }

        # 仅保留已经完成全部压缩的版本；正式目录接管成功前不清理这些文件。
        $retainedPackage = $publishDir
        if (Test-Path -LiteralPath $packageDir) {
            # 允许旧单包布局，但不删除用户额外放入的文件或链接.
            foreach ($item in Get-ChildItem -LiteralPath $packageDir -Force) {
                if ($item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw "Unexpected link: $item" }
                if ($item.PSIsContainer -and $variants.Contains($item.Name)) {
                    foreach ($child in Get-ChildItem -LiteralPath $item.FullName -Force) {
                        if ($child.PSIsContainer -or $child.Name -ne $exeName -or $child.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
                            throw "Unexpected package item: $child"
                        }
                    }
                } elseif ($item.PSIsContainer -or ($item.Name -ne $exeName -and $item.Name -notin $variants.Values)) {
                    throw "Unexpected package item: $item"
                }
            }
            Move-PackageDirectory $packageDir $previousDir
        }
        try {
            Move-PackageDirectory $publishDir $packageDir
            $retainedPackage = $null
        } catch {
            if (Test-Path -LiteralPath $previousDir -PathType Container) {
                # 回滚失败时保留备份.
                try {
                    Move-PackageDirectory $previousDir $packageDir
                } catch {
                    throw "Could not restore the previous package. It is available at $previousDir. $_"
                }
            }
            throw
        }
        if (Test-Path -LiteralPath $previousDir -PathType Container) {
            if ([IO.Path]::GetDirectoryName((Resolve-Path -LiteralPath $previousDir).ProviderPath) -ine $stagingDir) {
                throw "Unexpected backup path: $previousDir"
            }
            Remove-Item -LiteralPath $previousDir -Recurse -Force
        }
    } finally {
        try {
            if (!$retainedPackage -and (Test-Path -LiteralPath $stagingDir -PathType Container) -and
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

    $zipFiles = foreach ($name in $variants.Values) { Get-Item -LiteralPath (Join-Path $packageDir $name) }
    Write-Host "Publish complete: $packageDir"
    if ($NoOpen) {
        $zipFiles
    } else {
        Start-Process -FilePath explorer.exe -ArgumentList ('"{0}"' -f $packageDir)
        if ($interactiveConsole) {
            Write-Host 'Press Enter to exit.'
            [void][Console]::ReadLine()
        }
    }
} catch {
    $publishError = $_
    Write-Host "Publish failed: $($publishError.Exception.Message)" -ForegroundColor Red
    if ($retainedPackage) {
        Write-Host "New packages retained at: $retainedPackage" -ForegroundColor Yellow
    }

    # 控制台关闭后仍可查看错误.
    try {
        $logName = 'ExShrinkSidebar-Publish-{0:yyyyMMdd-HHmmssfff}-{1}.log' -f (Get-Date), $PID
        $logPath = Join-Path ([IO.Path]::GetTempPath()) $logName
        $logLines = @(
            "PowerShell $($PSVersionTable.PSVersion)"
            "Source: $RepoRoot"
            if ($retainedPackage) { "New packages retained at: $retainedPackage" }
            $publishOutput
            ($publishError | Format-List * -Force | Out-String -Width 240)
        )
        [IO.File]::WriteAllLines($logPath, [string[]]$logLines)
        Write-Host "Publish error log: $logPath"
    } catch {
        Write-Warning "Could not save the publish error log: $_"
    }
    if ($interactiveConsole) {
        Write-Host 'Press Enter to exit.'
        [void][Console]::ReadLine()
    }
    throw $publishError
}
