#Requires -Version 5.1
[CmdletBinding(DefaultParameterSetName='Auto')]
param(
    [Parameter(ParameterSetName='Auto')]
    [ValidateSet('themes','editor','drag','dropdown','profiles','details','dock','layout')]
    [string]$Case,
    [Parameter(ParameterSetName='Interactive', Mandatory)]
    [switch]$Interactive
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$msbuild = (Get-Command MSBuild.exe -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (!$msbuild) {
    $finder = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $msbuild = & $finder -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (!$msbuild) { throw 'Visual Studio MSBuild.exe required.' }

& $msbuild (Join-Path $root 'ExShrinkSidebar.sln') /restore /p:Configuration=Debug /p:RuntimeIdentifier=win-x64 /nologo /v:quiet
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$exe = Get-Item (Join-Path $root 'artifacts\bin\Debug\net8.0-windows\win-x64\ExShrinkSidebar.exe')
Write-Host "$($exe.FullName)  $($exe.LastWriteTime)"
$options = @('--ui-test')
if ($Case) { $options += @('--case', $Case.ToLowerInvariant()) }
if ($Interactive) {
    $options += '--interactive'
    Start-Process -FilePath $exe.FullName -WorkingDirectory $root -ArgumentList $options
    return
}
$started = [DateTime]::UtcNow.AddSeconds(-1)
$process = Start-Process -FilePath $exe.FullName -WorkingDirectory $root -ArgumentList $options -WindowStyle Hidden -PassThru
if (!$process.WaitForExit(105000)) {
    $process.Kill()
    $process.WaitForExit()
    exit 124
}
$folder = Get-ChildItem (Join-Path $root 'artifacts\ui-tests') -Directory -Filter "*-$($process.Id)-*" |
    Where-Object { $_.CreationTimeUtc -ge $started } | Sort-Object Name -Descending | Select-Object -First 1
if (!$folder) { throw 'Missing UI test run directory.' }
$report = Join-Path $folder.FullName 'report.json'
Write-Host $report
Get-Content -LiteralPath (Join-Path $folder.FullName 'summary.md') -Encoding UTF8
$result = Get-Content -LiteralPath $report -Raw -Encoding UTF8 | ConvertFrom-Json
if ($process.ExitCode -ne $result.code) { throw 'UI test exit code mismatch.' }
exit $process.ExitCode
