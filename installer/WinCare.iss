; Instalador oficial do WinCare (Inno Setup 6)
; Permite escolher durante a instalacao: Versao Usuario Padrao ou Versao Suporte

#define MyAppName "WinCare"
#define MyAppVersion "0.3.0"
#define MyAppPublisher "WinCare Open Source"
#define MyAppURL "https://github.com/admjorgeluiz/WinCare"

[Setup]
AppId={{8E7A2F41-5C3B-4B9E-9A1D-2F6C8D4E1B3A}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\WinCare
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=WinCare-Setup-{#MyAppVersion}
SetupIconFile=..\src\wincare.ico
UninstallDisplayIcon={app}\WinCare.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Types]
Name: "usuario"; Description: "Versao Usuario Padrao (PC gerenciado + Agente Remoto)"
Name: "suporte"; Description: "Versao Suporte (Tecnico - Gerenciador e Controle Remoto)"
Name: "completa"; Description: "Instalacao Completa (Usuario + Suporte)"

[Components]
Name: "usuario"; Description: "WinCare (Versao Usuario Padrao)"; Types: usuario completa
Name: "suporte"; Description: "WinCare Suporte (Gerenciador Remoto)"; Types: suporte completa

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Area de Trabalho"; GroupDescription: "Atalhos adicionais:"

[Files]
Source: "..\dist\WinCare-Usuario\WinCare.exe"; DestDir: "{app}"; Flags: ignoreversion; Components: usuario
Source: "..\dist\WinCare-Usuario\LibreHardwareMonitorLib.dll"; DestDir: "{app}"; Flags: ignoreversion; Components: usuario
Source: "..\dist\WinCare-Usuario\HidSharp.dll"; DestDir: "{app}"; Flags: ignoreversion; Components: usuario
Source: "..\dist\WinCare-Suporte\WinCareSuporte.exe"; DestDir: "{app}"; Flags: ignoreversion; Components: suporte

[Icons]
Name: "{group}\WinCare"; Filename: "{app}\WinCare.exe"; Components: usuario
Name: "{group}\WinCare Suporte"; Filename: "{app}\WinCareSuporte.exe"; Components: suporte
Name: "{autodesktop}\WinCare"; Filename: "{app}\WinCare.exe"; Tasks: desktopicon; Components: usuario
Name: "{autodesktop}\WinCare Suporte"; Filename: "{app}\WinCareSuporte.exe"; Tasks: desktopicon; Components: suporte

[Run]
; Ativa automaticamente (sem interacao do usuario): Tarefa em 2o plano + Firewall + Tailscale Unattended
Filename: "powershell.exe"; Parameters: "-NoProfile -WindowStyle Hidden -Command ""$a = New-ScheduledTaskAction -Execute '{app}\WinCare.exe' -Argument '--background'; $t = New-ScheduledTaskTrigger -AtLogOn; $p = New-ScheduledTaskPrincipal -GroupId 'BUILTIN\Users' -RunLevel Highest; $s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0); Register-ScheduledTask -TaskName 'WinCare_Agente' -Action $a -Trigger $t -Principal $p -Settings $s -Force; netsh advfirewall firewall add rule name='WinCare_Remoto' dir=in action=allow protocol=TCP localport=54890 remoteip=100.64.0.0/10 | Out-Null; sc.exe config Tailscale start= auto | Out-Null; if (Test-Path 'C:\Program Files\Tailscale\tailscale.exe') {{ & 'C:\Program Files\Tailscale\tailscale.exe' set --unattended }"""; Flags: runhidden; Components: usuario
Filename: "{app}\WinCare.exe"; Description: "Abrir WinCare"; Flags: nowait postinstall skipifsilent shellexec; Components: usuario
Filename: "{app}\WinCareSuporte.exe"; Description: "Abrir WinCare Suporte"; Flags: nowait postinstall skipifsilent shellexec; Components: suporte

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/delete /tn ""WinCare_Agente"" /f"; Flags: runhidden
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""WinCare_Remoto"""; Flags: runhidden
