param(
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
$proj = Join-Path $PSScriptRoot 'src\Lucky.Clipboard\Lucky.Clipboard.csproj'
$out = Join-Path $PSScriptRoot 'dist'

$args = @(
    'publish', $proj,
    '-c', 'Release',
    '-r', 'win-x64',
    '-p:PublishSingleFile=true',
    '-p:DebugType=None',
    '-o', $out
)

if ($SelfContained) {
    $args += @('--self-contained', 'true', '-p:IncludeNativeLibrariesForSelfExtract=true')
    Write-Host '发布模式：自包含（无需安装 .NET 运行时，体积较大）'
}
else {
    $args += @('--self-contained', 'false')
    Write-Host '发布模式：框架依赖（需要 .NET 8 Desktop Runtime，体积小）'
}

& dotnet @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $out | Select-Object Name, Length | Format-Table -AutoSize
