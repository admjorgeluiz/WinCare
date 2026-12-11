# WinCare

![Version](https://img.shields.io/badge/version-0.4.0--beta-38bdf8?style=flat-square)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(x64)-0078d4?style=flat-square)
![Framework](https://img.shields.io/badge/.NET%20Framework-4.x%20(Nativo)-512bd4?style=flat-square)
![License](https://img.shields.io/badge/license-MIT-22c55e?style=flat-square)

**WinCare** é uma suíte open-source leve e nativa para Windows 10/11 focada em **diagnóstico de hardware, manutenção preventiva segura, monitoramento térmico real (por núcleo) e suporte remoto privado via VPN (Tailscale / WireGuard)**.

Projetado para ser compilado diretamente com o `csc.exe` nativo do Windows (sem depender de Visual Studio) e distribuído em duas edições através de um único instalador: **Usuário Padrão** e **Suporte (Técnico)**.

---

## Principais Recursos

### 1. WinCare — Versão Usuário Padrão (`WinCare.exe`)
* **Raio-X do PC**: resumo de CPU, RAM, espaço em disco (com alertas visuais), GPU, plano de energia e leitura automática de erros/timeouts de serviços no boot (Event Viewer — últimos 7 dias).
* **Inicialização e Serviços**: gerencia entradas de inicialização (`HKCU`/`HKLM`) e permite atrasar (`delayed-auto`) ou desativar serviços não essenciais, com **proteção integrada contra serviços críticos do Windows**.
* **Bloqueios e Otimizações Seguras**:
  * Plano de energia **Alto Desempenho**.
  * Bloqueio oficial via políticas do Windows para **OneDrive**, **Copilot** e **Edge AutoLaunch**.
  * Limpeza segura de `%TEMP%` e `C:\Windows\Temp` (**preservando o Prefetch**).
  * **TRIM no SSD** (`defrag C: /L`), **Flush DNS** e criação de **Ponto de Restauração**.
* **Manutenção Completa com Logs à Prova de Desligamento**:
  * Executa `Winget`, `DISM /RestoreHealth`, `DISM /StartComponentCleanup`, `SFC /scannow` e `CHKDSK C: /scan` em tempo real.
  * Todos os logs são gravados linha a linha diretamente no disco (`FileOptions.WriteThrough` + `Flush`) em `logs\`, garantindo preservação mesmo em caso de queda de energia ou reinício súbito.
* **Temperatura e Estresse**:
  * Leitura real de sensores via **LibreHardwareMonitorLib** (**CPU Package**, todos os núcleos individuais, GPU NVIDIA/AMD/Intel e SSD/HD).
  * Teste de estresse multi-core opcional (100% de carga em todos os processadores lógicos) com gravação contínua de temperatura em disco.
* **Acesso Remoto (Agente em Segundo Plano)**:
  * Gera automaticamente um **token criptográfico único de 16 caracteres** por instalação (`remote_config.ini`).
  * Inicia silenciosamente na bandeja do sistema (`--background`) e configura o serviço do **Tailscale** em modo `unattended` + Tarefa Agendada com elevação automática.

### 2. WinCare Suporte — Versão Técnico (`WinCareSuporte.exe`)
* **Gerenciador de Máquinas**: cadastro persistente em `%AppData%\WinCare\remote_pcs.txt` com verificação automática de status **Online / Offline** a cada 10 segundos.
* **Controle Remoto**: visualização de tela ao vivo com controle de mouse, teclado (inclusive na **Tela de Bloqueio / UAC** via `WinCareService`) e seletor de qualidade (`Rápido`, `Balanceado`, `Alta`) sobre Tailscale ou WireGuard.
* **Diagnóstico Silencioso**: puxa **Raio-X Remoto** e **Temperaturas em tempo real** sem interromper quem está usando o computador remoto.
* **Exportação por QR Code**: gera um QR Code com toda a lista de PCs para importar instantaneamente no app mobile.

### 3. WinCare Suporte Mobile — Android (`mobile/`)
* App nativo em **Flutter** compatível com o mesmo protocolo binário TCP do WinCare.
* **Leitor de QR Code integrado**: aponte a câmera para o QR Code do `WinCare` ou `WinCare Suporte` para parear/importar todos os PCs em segundos.
* Controle remoto touch, diagnóstico remoto (Raio-X e Temperaturas), grupos por local e envio de texto Unicode.

### 4. Auto-Update Integrado
* Ambas as versões verificam automaticamente novas releases em [GitHub Releases](https://github.com/admjorgeluiz/WinCare/releases) e oferecem atualização em 1 clique.

---

## Estrutura do Projeto

```text
WinCare/
├── src/
│   ├── AssemblyInfo.cs        # Metadados e versao do executavel
│   ├── AutoUpdater.cs         # Verificacao e instalacao via GitHub Releases
│   ├── Program.cs             # Ponto de entrada (WinCare Usuario)
│   ├── SupportProgram.cs      # Ponto de entrada (WinCare Suporte)
│   ├── MainForm.cs            # Interface principal (6 abas + System Tray)
│   ├── SupportForm.cs         # Interface do Tecnico + Visualizador Remoto
│   ├── ModernControls.cs      # Controles customizados Fluent Dark (GDI+)
│   ├── SystemHelper.cs        # WMI, Registro, Logs Crash-Safe e Sensores Termicos
│   ├── RemoteProtocol.cs      # Protocolo binario, autenticacao e config
│   ├── RemoteAgentServer.cs   # Servidor TCP remoto (tela, input, diagnostico)
│   └── app.manifest           # Manifesto UAC (requireAdministrator) e DPI
├── installer/
│   └── WinCare.iss            # Script do instalador Inno Setup 6
├── scripts/
│   └── sign.ps1               # Assinatura de codigo (SHA-256 + Timestamp)
├── build.ps1                  # Compilacao nativa via csc.exe (.NET 4.x)
├── LICENSE                    # Licenca MIT
└── README.md
```

---

## Como Compilar a partir do Código-Fonte

### Pré-requisitos
* Windows 10 ou 11 (x64) com **.NET Framework 4.x** (já incluso no Windows).
* Dependências NuGet (`LibreHardwareMonitorLib.dll` e `HidSharp.dll`, target `net472`) colocadas na pasta `lib\` antes de compilar.

### Compilação
No PowerShell, na raiz do repositório:

```powershell
.\build.ps1
```

Os executáveis serão gerados separados em `dist\WinCare-Usuario\WinCare.exe` e `dist\WinCare-Suporte\WinCareSuporte.exe`.

### Gerar o Instalador
1. Instale o [Inno Setup 6](https://jrsoftware.org/isinfo.php).
2. Abra `installer\WinCare.iss` e clique em **Compile**.
3. O instalador será gerado em `dist\WinCare-Setup-0.3.0.exe`, permitindo escolher entre **Usuário Padrão**, **Suporte** ou **Completa**.

---

## Segurança e Privacidade
* Nenhuma senha ou token fixo existe no código-fonte — cada instalação gera seu próprio token aleatório em `remote_config.ini`.
* Recomenda-se utilizar o acesso remoto **exclusivamente sobre VPN privada** (como **Tailscale** ou **WireGuard**), sem expor a porta TCP `54890` diretamente na internet pública.

## Licença
Distribuído sob a licença **MIT**. Veja [LICENSE](LICENSE) para mais detalhes.
