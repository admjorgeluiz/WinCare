$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$srcDir = Join-Path $PSScriptRoot "src"
$libDir = Join-Path $PSScriptRoot "lib"
$outUserDir = Join-Path $PSScriptRoot "dist\WinCare-Usuario"
$outSupportDir = Join-Path $PSScriptRoot "dist\WinCare-Suporte"

New-Item -ItemType Directory -Force -Path $outUserDir, $outSupportDir | Out-Null

$outClient = Join-Path $outUserDir "WinCare.exe"
$outService = Join-Path $outUserDir "WinCareService.exe"
$outSupport = Join-Path $outSupportDir "WinCareSuporte.exe"

Write-Host "Compilando WinCare (Versao Usuario)..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ `
    /out:$outClient `
    /win32icon:"$srcDir\wincare.ico" `
    /win32manifest:"$srcDir\app.manifest" `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Management.dll `
    /r:System.ServiceProcess.dll `
    /r:"$libDir\LibreHardwareMonitorLib.dll" `
    /r:"$libDir\QRCoder.dll" `
    "$srcDir\AssemblyInfo.cs" `
    "$srcDir\AutoUpdater.cs" `
    "$srcDir\Program.cs" `
    "$srcDir\ModernControls.cs" `
    "$srcDir\QrDialog.cs" `
    "$srcDir\SystemHelper.cs" `
    "$srcDir\RemoteProtocol.cs" `
    "$srcDir\RemoteAgentServer.cs" `
    "$srcDir\MainForm.cs"

if ($LASTEXITCODE -ne 0) {
    Write-Host "Falha na compilacao do WinCare (codigo $LASTEXITCODE)" -ForegroundColor Red
    exit $LASTEXITCODE
}

Copy-Item "$libDir\LibreHardwareMonitorLib.dll", "$libDir\HidSharp.dll", "$libDir\QRCoder.dll" -Destination $outUserDir -Force
Copy-Item "$libDir\QRCoder.dll" -Destination $outSupportDir -Force

Write-Host "Compilando WinCareService (Servico SYSTEM para Tela de Bloqueio/UAC)..." -ForegroundColor Cyan
& $csc /nologo /target:exe /optimize+ `
    /out:$outService `
    /r:System.dll `
    /r:System.ServiceProcess.dll `
    "$srcDir\AssemblyInfo.cs" `
    "$srcDir\WinCareService.cs"

if ($LASTEXITCODE -ne 0) {
    Write-Host "Falha na compilacao do WinCareService (codigo $LASTEXITCODE)" -ForegroundColor Red
    exit $LASTEXITCODE
}

Write-Host "Compilando WinCare Suporte (Versao Tecnico)..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ `
    /out:$outSupport `
    /win32icon:"$srcDir\wincare.ico" `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:"$libDir\QRCoder.dll" `
    "$srcDir\AssemblyInfo.cs" `
    "$srcDir\AutoUpdater.cs" `
    "$srcDir\SupportProgram.cs" `
    "$srcDir\ModernControls.cs" `
    "$srcDir\QrDialog.cs" `
    "$srcDir\RemoteProtocol.cs" `
    "$srcDir\SupportForm.cs"

if ($LASTEXITCODE -eq 0) {
    Write-Host "Compilados com sucesso!" -ForegroundColor Green
    Get-Item $outClient, $outSupport | Select-Object FullName, Length, LastWriteTime
} else {
    Write-Host "Falha na compilacao do WinCare Suporte (codigo $LASTEXITCODE)" -ForegroundColor Red
    exit $LASTEXITCODE
}
