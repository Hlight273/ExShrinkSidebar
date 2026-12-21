#Requires -Version 5.1
<#
.SYNOPSIS
清理构建目录；验收记录与整个发行目录仅在显式指定时清理.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [switch]$IncludeTests,
    [switch]$IncludeDist
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Split-Path -Parent $PSScriptRoot)).ProviderPath
if (!(Test-Path -LiteralPath (Join-Path $root 'ExShrinkSidebar.sln') -PathType Leaf)) {
    throw "Not a solution directory: $root"
}

$artifacts = Join-Path $root 'artifacts'
$packaging = Join-Path $artifacts 'packaging'
foreach ($path in @($artifacts, $packaging)) {
    $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    if ($item -and (!$item.PSIsContainer -or $item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint))) {
        throw "Unsafe path: $path"
    }
}

$targets = @('artifacts\bin', 'artifacts\obj')
if ($IncludeTests) { $targets += 'artifacts\ui-tests' }
if ($IncludeDist) { $targets += 'dist' }

# 与打包脚本共用锁；预览模式不创建文件.
if (!$WhatIfPreference) {
    [IO.Directory]::CreateDirectory($packaging) | Out-Null
    $lock = [IO.FileStream]::new((Join-Path $packaging 'windows-package.lock'), [IO.FileMode]::CreateNew,
        [IO.FileAccess]::Write, [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
}
try {
    # 先逐层排除目录联接和符号链接，再删除已核实的固定目标.
    $verified = foreach ($relative in $targets) {
        $path = Join-Path $root $relative
        if (!(Test-Path -LiteralPath $path)) { continue }
        $resolved = (Resolve-Path -LiteralPath $path).ProviderPath
        $item = Get-Item -LiteralPath $resolved -Force
        if ($resolved -ine $path -or !$item.PSIsContainer -or $item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw "Unsafe target: $path"
        }
        $pending = [Collections.Generic.Stack[string]]::new()
        $pending.Push($resolved)
        while ($pending.Count) {
            foreach ($child in Get-ChildItem -LiteralPath $pending.Pop() -Force) {
                if ($child.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
                    throw "Unexpected link: $($child.FullName)"
                }
                if ($child.PSIsContainer) { $pending.Push($child.FullName) }
            }
        }
        $resolved
    }
    foreach ($path in $verified) {
        if ($PSCmdlet.ShouldProcess($path, 'Remove directory')) {
            Remove-Item -LiteralPath $path -Force -Recurse
        }
    }
} finally {
    if ($lock) { $lock.Dispose() }
}
