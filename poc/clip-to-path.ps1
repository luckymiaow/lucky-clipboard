# clip-to-path.ps1
# 剪贴板图片 -> 图片 + 文件 + 文本路径（复合格式）PoC
#
# 用途：验证“截图后在终端 Ctrl+V 得到临时文件路径，在聊天/文档里仍得到图片”。
# 依赖：Windows PowerShell 5.1+ / PowerShell 7（需要 STA，脚本会自动重启自身）
#
# 用法：
#   pwsh -File .\clip-to-path.ps1 -Once        # 立即转换当前剪贴板
#   pwsh -File .\clip-to-path.ps1 -Watch       # 常驻监听（Ctrl+C 退出）
#   pwsh -File .\clip-to-path.ps1 -SelfTest    # 自测（会临时改写剪贴板，结束后恢复）
#
# 参数：
#   -OutDir   临时图片目录，默认 %TEMP%\lucky
#   -MaxKeep  最多保留多少张，默认 30
#   -NoText   不写入文本路径（仅 图片+文件，适合只想让支持 CF_HDROP 的终端使用）

[CmdletBinding()]
param(
    [switch]$Once,
    [switch]$Watch,
    [switch]$SelfTest,
    [string]$OutDir = (Join-Path $env:TEMP 'lucky'),
    [int]$MaxKeep = 30,
    [switch]$NoText
)

$ErrorActionPreference = 'Stop'
$MarkerFormat = 'LuckyClipboardPath'

# ---------- 确保 STA ----------
if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') {
    $exe = (Get-Process -Id $PID).Path
    $argLine = '-NoProfile -STA -ExecutionPolicy Bypass -File "{0}"' -f $PSCommandPath
    if ($Once)     { $argLine += ' -Once' }
    if ($Watch)    { $argLine += ' -Watch' }
    if ($SelfTest) { $argLine += ' -SelfTest' }
    if ($NoText)   { $argLine += ' -NoText' }
    $argLine += ' -OutDir "{0}" -MaxKeep {1}' -f $OutDir, $MaxKeep
    $p = Start-Process -FilePath $exe -ArgumentList $argLine -NoNewWindow -Wait -PassThru
    exit $p.ExitCode
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

function Remove-OldFiles {
    Get-ChildItem $OutDir -Filter '*.png' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -Skip $MaxKeep |
        Remove-Item -Force -ErrorAction SilentlyContinue
}

function Test-Marker {
    try {
        $data = [System.Windows.Forms.Clipboard]::GetDataObject()
        return ($null -ne $data) -and $data.GetDataPresent($MarkerFormat)
    } catch { return $false }
}

function Set-CompositeClipboard {
    param([System.Drawing.Image]$Image, [string]$Path)

    $do = New-Object System.Windows.Forms.DataObject
    $do.SetImage($Image)
    if (-not $NoText) {
        $do.SetText($Path)
    }
    $do.SetData([System.Windows.Forms.DataFormats]::FileDrop, [string[]]@($Path))
    $do.SetData($MarkerFormat, $true)

    # 剪贴板可能被其他程序短暂占用，重试几次
    for ($i = 0; $i -lt 8; $i++) {
        try {
            [System.Windows.Forms.Clipboard]::SetDataObject($do, $true)
            return $true
        } catch {
            Start-Sleep -Milliseconds 120
        }
    }
    return $false
}

function Convert-ClipboardImage {
    if (-not [System.Windows.Forms.Clipboard]::ContainsImage()) {
        return $null
    }
    if (Test-Marker) {
        return $null
    }

    $img = [System.Windows.Forms.Clipboard]::GetImage()
    if ($null -eq $img) {
        return $null
    }

    try {
        $stamp = Get-Date -Format 'yyyyMMdd_HHmmss_fff'
        $name = 'shot_{0}_{1}.png' -f $stamp, ([guid]::NewGuid().ToString('N').Substring(0, 4))
        $path = Join-Path $OutDir $name
        $img.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)

        if (-not (Set-CompositeClipboard -Image $img -Path $path)) {
            Write-Warning "写入剪贴板失败：$path"
            return $null
        }

        Remove-OldFiles
        return $path
    } finally {
        $img.Dispose()
    }
}

# ---------- 自测 ----------
if ($SelfTest) {
    $oldText = [System.Windows.Forms.Clipboard]::GetText()
    $oldImg = [System.Windows.Forms.Clipboard]::GetImage()

    $testBmp = New-Object System.Drawing.Bitmap 64, 64
    $g = [System.Drawing.Graphics]::FromImage($testBmp)
    $g.Clear([System.Drawing.Color]::FromArgb(30, 120, 220))
    $g.Dispose()

    $do = New-Object System.Windows.Forms.DataObject
    $do.SetImage($testBmp)
    [System.Windows.Forms.Clipboard]::SetDataObject($do, $true)
    $testBmp.Dispose()

    $path = Convert-ClipboardImage
    $okImage = [System.Windows.Forms.Clipboard]::ContainsImage()
    $okFile = [System.Windows.Forms.Clipboard]::ContainsFileDropList()
    $text = [System.Windows.Forms.Clipboard]::GetText()
    $okText = ($text -eq $path)
    $okMarker = Test-Marker
    $exists = Test-Path $path

    if ($oldImg) {
        $restore = New-Object System.Windows.Forms.DataObject
        $restore.SetImage($oldImg)
        [System.Windows.Forms.Clipboard]::SetDataObject($restore, $true)
    } elseif ($oldText) {
        [System.Windows.Forms.Clipboard]::SetText($oldText)
    }

    [pscustomobject]@{
        Path       = $path
        FileExists = $exists
        HasImage   = $okImage
        HasFileDrop= $okFile
        HasTextPath= $okText
        HasMarker  = $okMarker
    } | Format-List
    exit 0
}

# ---------- 单次 ----------
if ($Once) {
    $path = Convert-ClipboardImage
    if ($path) { Write-Output $path } else { Write-Output '<no image or already converted>' }
    exit 0
}

# ---------- 常驻 ----------
Write-Host "监听剪贴板图片 -> $OutDir  (Ctrl+C 退出)"
while ($true) {
    try {
        $path = Convert-ClipboardImage
        if ($path) { Write-Host ("-> " + $path) }
    } catch {
        # 剪贴板被占用等情况，忽略并继续
    }
    Start-Sleep -Milliseconds 250
}
