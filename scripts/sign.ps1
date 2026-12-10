param(
    [Parameter(Mandatory=$true)]
    [string]$CertPath,
    [Parameter(Mandatory=$true)]
    [string]$CertPassword,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $signtool) {
    Write-Error "signtool.exe nao encontrado. Instale o Windows SDK (Signing Tools)."
    exit 1
}

$targets = @(
    (Join-Path $PSScriptRoot "..\dist\WinCare-Usuario\WinCare.exe"),
    (Join-Path $PSScriptRoot "..\dist\WinCare-Suporte\WinCareSuporte.exe")
)

$setup = Get-ChildItem (Join-Path $PSScriptRoot "..\dist\WinCare-Setup-*.exe") -ErrorAction SilentlyContinue | Select-Object -First 1
if ($setup) { $targets += $setup.FullName }

foreach ($file in $targets) {
    if (Test-Path $file) {
        Write-Host "Assinando $file ..." -ForegroundColor Cyan
        & $signtool.FullName sign /fd SHA256 /f $CertPath /p $CertPassword /tr $TimestampUrl /td SHA256 $file
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
}

Write-Host "Assinatura concluida com sucesso!" -ForegroundColor Green
