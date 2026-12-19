$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    Write-Error "未找到系统自带 C# 编译器: $csc"
    exit 1
}

$srcDir   = Join-Path $PSScriptRoot 'src'
$manifest = Join-Path $srcDir 'app.manifest'
$outExe   = Join-Path $PSScriptRoot 'BatteryChargeLimit.exe'

$sources = @(
    (Join-Path $srcDir 'WmiBattery.cs'),
    (Join-Path $srcDir 'SystemIntegration.cs'),
    (Join-Path $srcDir 'TrayIconRenderer.cs'),
    (Join-Path $srcDir 'MainForm.cs'),
    (Join-Path $srcDir 'Program.cs')
)

Write-Host "正在编译 BatteryChargeLimit.exe ..." -ForegroundColor Cyan
& $csc /nologo /optimize+ /utf8output /codepage:65001 /target:winexe /platform:anycpu `
    /r:System.Management.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    /win32manifest:$manifest `
    /out:$outExe `
    @sources

if ($LASTEXITCODE -ne 0) {
    Write-Error "编译失败"
    exit 1
}

Write-Host ("编译完成: {0} ({1:N1} KB)" -f $outExe, ((Get-Item $outExe).Length / 1KB)) -ForegroundColor Green
