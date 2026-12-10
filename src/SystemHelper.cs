using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.ServiceProcess;
using System.Text;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;

namespace OtimizadorWindows
{
    public class SystemSummary
    {
        public string Model { get; set; }
        public string Cpu { get; set; }
        public string Ram { get; set; }
        public string Os { get; set; }
        public string LastBoot { get; set; }
        public string Gpu { get; set; }
        public string PowerPlan { get; set; }
        public List<DiskItem> Disks { get; set; }
        public List<EventAlert> BootErrors { get; set; }

        public SystemSummary()
        {
            Disks = new List<DiskItem>();
            BootErrors = new List<EventAlert>();
        }
    }

    public class DiskItem
    {
        public string Drive { get; set; }
        public string Label { get; set; }
        public string Format { get; set; }
        public double FreeGb { get; set; }
        public double TotalGb { get; set; }
        public double FreePct { get; set; }
        public string Status { get; set; }
    }

    public class EventAlert
    {
        public string Time { get; set; }
        public int EventId { get; set; }
        public string Message { get; set; }
    }

    public class StartupEntry
    {
        public string Name { get; set; }
        public string Command { get; set; }
        public string Scope { get; set; } // HKCU ou HKLM
        public string RegPath { get; set; }
    }

    public class ServiceEntry
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string Status { get; set; }
        public string StartMode { get; set; }
    }

    public class ThermalSnapshot
    {
        public double? CpuTempC { get; set; }
        public double? CpuPackageTempC { get; set; }
        public List<KeyValuePair<string, double>> CpuCoreTemps { get; set; }
        public double? GpuTempC { get; set; }
        public string GpuInfo { get; set; }
        public double? DiskTempC { get; set; }
        public int CpuLoadPct { get; set; }
        public int CpuClockMhz { get; set; }
        public int CpuMaxClockMhz { get; set; }
        public string Notes { get; set; }

        public ThermalSnapshot()
        {
            CpuCoreTemps = new List<KeyValuePair<string, double>>();
        }
    }

    public static class SystemHelper
    {
        public static SystemSummary CollectSummary()
        {
            var summary = new SystemSummary();

            // 1. Computer System
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model, TotalPhysicalMemory FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string man = Convert.ToString(obj["Manufacturer"] ?? "").Trim();
                        string mod = Convert.ToString(obj["Model"] ?? "").Trim();
                        summary.Model = (man + " " + mod).Trim();

                        double totalGb = Convert.ToDouble(obj["TotalPhysicalMemory"] ?? 0) / (1024.0 * 1024.0 * 1024.0);
                        summary.Ram = string.Format("{0:N1} GB total", totalGb);
                        break;
                    }
                }
            }
            catch { summary.Model = "Nao disponivel"; }

            // 2. CPU
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, LoadPercentage FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = Convert.ToString(obj["Name"] ?? "").Trim();
                        string cores = Convert.ToString(obj["NumberOfCores"] ?? "?");
                        string threads = Convert.ToString(obj["NumberOfLogicalProcessors"] ?? "?");
                        string load = Convert.ToString(obj["LoadPercentage"] ?? "0");
                        summary.Cpu = string.Format("{0} ({1}C/{2}T) - Uso: {3}%", name, cores, threads, load);
                        break;
                    }
                }
            }
            catch { summary.Cpu = "Nao disponivel"; }

            // 3. OS + Free RAM + Last Boot
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Caption, BuildNumber, FreePhysicalMemory, LastBootUpTime FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string cap = Convert.ToString(obj["Caption"] ?? "").Trim();
                        string build = Convert.ToString(obj["BuildNumber"] ?? "").Trim();
                        summary.Os = string.Format("{0} (Build {1})", cap, build);

                        double freeGb = Convert.ToDouble(obj["FreePhysicalMemory"] ?? 0) / (1024.0 * 1024.0);
                        summary.Ram = string.Format("{0} | {1:N1} GB livre", summary.Ram, freeGb);

                        string bootRaw = Convert.ToString(obj["LastBootUpTime"] ?? "");
                        if (!string.IsNullOrEmpty(bootRaw))
                        {
                            DateTime dt = ManagementDateTimeConverter.ToDateTime(bootRaw);
                            summary.LastBoot = dt.ToString("dd/MM/yyyy HH:mm:ss");
                        }
                        break;
                    }
                }
            }
            catch { summary.Os = "Nao disponivel"; }

            // 4. GPU
            try
            {
                var gpus = new List<string>();
                using (var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = Convert.ToString(obj["Name"] ?? "").Trim();
                        if (!string.IsNullOrEmpty(name)) gpus.Add(name);
                    }
                }
                summary.Gpu = gpus.Count > 0 ? string.Join(" | ", gpus.ToArray()) : "Nao disponivel";
            }
            catch { summary.Gpu = "Nao disponivel"; }

            // 5. Power Plan
            try
            {
                string pwr = RunCommandCapture("powercfg", "/getactivescheme");
                int idx = pwr.IndexOf('(');
                int end = pwr.LastIndexOf(')');
                if (idx >= 0 && end > idx)
                    summary.PowerPlan = pwr.Substring(idx + 1, end - idx - 1);
                else
                    summary.PowerPlan = pwr.Trim();
            }
            catch { summary.PowerPlan = "Nao disponivel"; }

            // 6. Disks
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.IsReady && d.DriveType == DriveType.Fixed)
                    {
                        double totalGb = d.TotalSize / (1024.0 * 1024.0 * 1024.0);
                        double freeGb = d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                        double pct = totalGb > 0 ? (freeGb / totalGb) * 100.0 : 0;
                        string status = pct < 15.0 ? "CRITICO (<15%)" : (pct < 25.0 ? "ATENCAO (<25%)" : "OK");
                        summary.Disks.Add(new DiskItem
                        {
                            Drive = d.Name,
                            Label = string.IsNullOrEmpty(d.VolumeLabel) ? "(Sem rotulo)" : d.VolumeLabel,
                            Format = d.DriveFormat,
                            FreeGb = freeGb,
                            TotalGb = totalGb,
                            FreePct = pct,
                            Status = status
                        });
                    }
                }
            }
            catch { }

            // 7. Recent Service/Boot errors (last 7 days)
            try
            {
                DateTime since = DateTime.Now.AddDays(-7);
                using (var log = new EventLog("System"))
                {
                    int count = 0;
                    for (int i = log.Entries.Count - 1; i >= 0 && count < 15; i--)
                    {
                        EventLogEntry e = log.Entries[i];
                        if (e.TimeGenerated < since) break;
                        long id = e.InstanceId & 0xFFFF;
                        if (e.Source == "Service Control Manager" && (id == 7000 || id == 7009 || id == 7034))
                        {
                            string msg = (e.Message ?? "").Replace("\r", " ").Replace("\n", " ");
                            if (msg.Length > 180) msg = msg.Substring(0, 180) + "...";
                            summary.BootErrors.Add(new EventAlert
                            {
                                Time = e.TimeGenerated.ToString("dd/MM HH:mm"),
                                EventId = (int)id,
                                Message = msg
                            });
                            count++;
                        }
                    }
                }
            }
            catch { }

            return summary;
        }

        public static List<StartupEntry> GetStartupEntries()
        {
            var list = new List<StartupEntry>();
            ReadRunKey(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU (Usuario)", list);
            ReadRunKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM (Sistema)", list);
            return list;
        }

        private static void ReadRunKey(RegistryKey root, string subKey, string scope, List<StartupEntry> target)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKey, false))
                {
                    if (key == null) return;
                    foreach (string name in key.GetValueNames())
                    {
                        string val = Convert.ToString(key.GetValue(name) ?? "");
                        target.Add(new StartupEntry
                        {
                            Name = name,
                            Command = val,
                            Scope = scope,
                            RegPath = subKey
                        });
                    }
                }
            }
            catch { }
        }

        public static bool RemoveStartupEntry(StartupEntry entry)
        {
            try
            {
                RegistryKey root = entry.Scope.StartsWith("HKCU") ? Registry.CurrentUser : Registry.LocalMachine;
                using (RegistryKey key = root.OpenSubKey(entry.RegPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(entry.Name, false);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static List<ServiceEntry> GetAutomaticServices()
        {
            var list = new List<ServiceEntry>();
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DisplayName, State, StartMode FROM Win32_Service WHERE StartMode='Auto' OR StartMode='Disabled'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = Convert.ToString(obj["Name"] ?? "");
                        string disp = Convert.ToString(obj["DisplayName"] ?? "");
                        string state = Convert.ToString(obj["State"] ?? "");
                        string mode = Convert.ToString(obj["StartMode"] ?? "");
                        list.Add(new ServiceEntry
                        {
                            Name = name,
                            DisplayName = disp,
                            Status = state,
                            StartMode = mode
                        });
                    }
                }
                list.Sort(delegate(ServiceEntry a, ServiceEntry b)
                {
                    return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
                });
            }
            catch { }
            return list;
        }

        public static string SetServiceStartMode(string serviceName, string scMode)
        {
            return RunCommandCapture("sc.exe", string.Format("config \"{0}\" start= {1}", serviceName, scMode));
        }

        public static string SetHighPerformancePowerPlan()
        {
            string res = RunCommandCapture("powercfg", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
            if (string.IsNullOrWhiteSpace(res))
                return "Plano de energia alterado para Alto Desempenho.";
            return res.Trim();
        }

        public static string BlockOneDrive()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (Process p in Process.GetProcessesByName("OneDrive"))
                {
                    try { p.Kill(); } catch { }
                }
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\OneDrive"))
                {
                    key.SetValue("DisableFileSyncNGSC", 1, RegistryValueKind.DWord);
                    key.SetValue("DisableFileSync", 1, RegistryValueKind.DWord);
                }
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (runKey != null) runKey.DeleteValue("OneDrive", false);
                }
                sb.AppendLine("OneDrive bloqueado via Politicas do Windows e removido da inicializacao.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("Erro ao bloquear OneDrive: " + ex.Message);
            }
            return sb.ToString().Trim();
        }

        public static string BlockCopilot()
        {
            var sb = new StringBuilder();
            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot"))
                {
                    key.SetValue("TurnOffWindowsCopilot", 1, RegistryValueKind.DWord);
                }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Policies\Microsoft\Windows\WindowsCopilot"))
                {
                    key.SetValue("TurnOffWindowsCopilot", 1, RegistryValueKind.DWord);
                }
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", true))
                {
                    if (key != null) key.SetValue("ShowCopilotButton", 0, RegistryValueKind.DWord);
                }
                RunCommandCapture("powershell.exe", "-NoProfile -Command \"Get-AppxPackage -AllUsers *Microsoft.Copilot* | Remove-AppxPackage -ErrorAction SilentlyContinue\"");
                sb.AppendLine("Copilot bloqueado via Politicas do Windows e ocultado da barra de tarefas.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("Erro ao bloquear Copilot: " + ex.Message);
            }
            return sb.ToString().Trim();
        }

        public static string DisableEdgeAutoLaunch()
        {
            try
            {
                int removed = 0;
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (runKey != null)
                    {
                        foreach (string name in runKey.GetValueNames())
                        {
                            if (name.StartsWith("MicrosoftEdgeAutoLaunch", StringComparison.OrdinalIgnoreCase))
                            {
                                runKey.DeleteValue(name, false);
                                removed++;
                            }
                        }
                    }
                }
                return removed > 0 ? "Microsoft Edge AutoLaunch removido da inicializacao." : "Microsoft Edge AutoLaunch ja nao estava ativo.";
            }
            catch (Exception ex)
            {
                return "Erro ao desativar Edge AutoLaunch: " + ex.Message;
            }
        }

        public static string CleanTempFolders()
        {
            int filesDeleted = 0;
            long bytesFreed = 0;

            string[] dirs = new string[]
            {
                Path.GetTempPath(),
                @"C:\Windows\Temp"
            };

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                try
                {
                    foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(file);
                            long len = fi.Length;
                            fi.IsReadOnly = false;
                            fi.Delete();
                            filesDeleted++;
                            bytesFreed += len;
                        }
                        catch { }
                    }
                    foreach (string sub in Directory.GetDirectories(dir))
                    {
                        try { Directory.Delete(sub, true); } catch { }
                    }
                }
                catch { }
            }

            double mb = bytesFreed / (1024.0 * 1024.0);
            return string.Format("Limpeza Temp concluida (Prefetch preservado): {0} arquivos removidos ({1:N1} MB liberados).", filesDeleted, mb);
        }

        public static readonly HashSet<string> CriticalServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RpcSs", "RpcEptMapper", "DcomLaunch", "LSM", "SamSs", "PlugPlay",
            "Power", "ProfSvc", "EventLog", "Schedule", "Dhcp", "Dnscache",
            "nsi", "BFE", "MpsSvc", "CryptSvc", "TrustedInstaller", "Winmgmt",
            "LanmanWorkstation", "LanmanServer", "Netman", "NlaSvc", "AudioSrv",
            "CoreMessagingRegistrar", "UserManager", "SystemEventsBroker"
        };

        public static bool IsCriticalService(string serviceName)
        {
            return !string.IsNullOrEmpty(serviceName) && CriticalServices.Contains(serviceName);
        }

        public static List<string> DetectRunningSensitiveApps()
        {
            var found = new List<string>();
            string[] watch = new string[] { "chrome", "msedge", "firefox", "brave", "opera", "code" };
            foreach (string name in watch)
            {
                try
                {
                    if (Process.GetProcessesByName(name).Length > 0)
                        found.Add(name);
                }
                catch { }
            }
            return found;
        }

        public static string CreateRestorePoint()
        {
            return RunCommandCapture("powershell.exe",
                "-NoProfile -Command \"Enable-ComputerRestore -Drive 'C:\\' -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'Antes_OtimizadorWindows' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop; Write-Output 'Ponto de restauracao criado com sucesso.'\"");
        }

        public static string RunCommandCapture(string fileName, string arguments)
        {
            try
            {
                Encoding oem = Encoding.GetEncoding(850);
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = oem,
                    StandardErrorEncoding = oem,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);
                    return (stdout + "\n" + stderr).Trim();
                }
            }
            catch (Exception ex)
            {
                return "Erro: " + ex.Message;
            }
        }

        public static Encoding GetCommandEncoding(string fileName)
        {
            string exe = Path.GetFileName(fileName ?? "").ToLowerInvariant();
            if (exe == "winget.exe" || exe == "winget") return Encoding.UTF8;
            if (exe == "sfc.exe" || exe == "sfc") return Encoding.Unicode;
            if (exe == "dism.exe" || exe == "dism" || exe == "defrag.exe" || exe == "defrag") return Encoding.GetEncoding(1252);
            return Encoding.GetEncoding(850);
        }

        public static int RunCommandStreaming(string fileName, string arguments, Action<string> onLine)
        {
            try
            {
                Encoding enc = GetCommandEncoding(fileName);
                string lastLine = null;
                int progressTick = 0;

                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = enc,
                    StandardErrorEncoding = enc,
                    CreateNoWindow = true
                };

                Action<string> handleLine = delegate(string raw)
                {
                    if (string.IsNullOrWhiteSpace(raw) || onLine == null) return;
                    string clean = raw.Replace("\0", "").TrimEnd();
                    if (string.IsNullOrWhiteSpace(clean)) return;

                    // Ignora linhas exatamente iguais consecutivas (comum no DISM)
                    if (clean == lastLine) return;

                    // Compacta linhas muito frequentes de progresso do DISM/CHKDSK
                    bool isProgress = (clean.StartsWith("[") && clean.Contains("%")) ||
                                      (clean.StartsWith("Progresso:") && !clean.Contains("100%"));
                    if (isProgress)
                    {
                        progressTick++;
                        if (progressTick % 8 != 1 && !clean.Contains("100.0%")) return;
                    }

                    lastLine = clean;
                    onLine(clean);
                };

                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { handleLine(e.Data); };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { handleLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                if (onLine != null) onLine("Erro ao executar " + fileName + ": " + ex.Message);
                return -1;
            }
        }

        public static ThermalSnapshot ReadThermalSnapshot()
        {
            var snap = new ThermalSnapshot();

            // 1. CPU Load & Clock
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT LoadPercentage, CurrentClockSpeed, MaxClockSpeed FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        snap.CpuLoadPct = Convert.ToInt32(obj["LoadPercentage"] ?? 0);
                        snap.CpuClockMhz = Convert.ToInt32(obj["CurrentClockSpeed"] ?? 0);
                        snap.CpuMaxClockMhz = Convert.ToInt32(obj["MaxClockSpeed"] ?? 0);
                        break;
                    }
                }
            }
            catch { }

            // 2. ACPI Thermal Zone (CPU / Placa-mae)
            try
            {
                double maxAcpi = -1;
                using (var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        double raw = Convert.ToDouble(obj["CurrentTemperature"] ?? 0);
                        double c = (raw - 2732.0) / 10.0;
                        if (c > 0 && c < 130 && c > maxAcpi) maxAcpi = c;
                    }
                }
                if (maxAcpi > 0) snap.CpuTempC = maxAcpi;
            }
            catch { }

            // 3. SSD / Disk Temperature (WMI Storage)
            try
            {
                double maxDisk = -1;
                using (var searcher = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT Temperature FROM MSFT_StorageReliabilityCounter"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        if (obj["Temperature"] != null)
                        {
                            double t = Convert.ToDouble(obj["Temperature"]);
                            if (t > 0 && t < 120 && t > maxDisk) maxDisk = t;
                        }
                    }
                }
                if (maxDisk > 0) snap.DiskTempC = maxDisk;
            }
            catch { }

            // 4. NVIDIA GPU (nvidia-smi, se disponivel)
            try
            {
                string smi = RunCommandCapture("nvidia-smi", "--query-gpu=name,temperature.gpu,utilization.gpu --format=csv,noheader,nounits");
                if (!string.IsNullOrWhiteSpace(smi) && !smi.StartsWith("Erro:", StringComparison.OrdinalIgnoreCase) && smi.Contains(","))
                {
                    string firstLine = smi.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                    string[] parts = firstLine.Split(',');
                    if (parts.Length >= 3)
                    {
                        double gTemp;
                        if (double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out gTemp))
                            snap.GpuTempC = gTemp;
                        snap.GpuInfo = string.Format("{0} | Uso: {1}%", parts[0].Trim(), parts[2].Trim());
                    }
                }
            }
            catch { }

            if (!snap.CpuTempC.HasValue)
                snap.Notes = "Sensor ACPI de CPU nao exposto pela placa-mae (acompanhe Clock/Uso para detectar thermal throttling).";

            return snap;
        }
    }

    public class HardwareThermalMonitor : IDisposable
    {
        private Computer computer;
        private bool opened;

        public HardwareThermalMonitor()
        {
            try
            {
                computer = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsStorageEnabled = true,
                    IsMotherboardEnabled = false,
                    IsMemoryEnabled = false,
                    IsControllerEnabled = false,
                    IsNetworkEnabled = false
                };
                computer.Open();
                opened = true;
            }
            catch
            {
                opened = false;
            }
        }

        public ThermalSnapshot ReadSnapshot()
        {
            if (!opened || computer == null)
                return SystemHelper.ReadThermalSnapshot();

            var snap = new ThermalSnapshot();
            double? anyCpuTemp = null;
            double maxCoreTemp = -1;
            double maxClock = 0;
            double maxDisk = -1;

            try
            {
                foreach (IHardware hw in computer.Hardware)
                {
                    hw.Update();
                    foreach (IHardware sub in hw.SubHardware)
                        sub.Update();

                    if (hw.HardwareType == HardwareType.Cpu)
                    {
                        foreach (ISensor s in hw.Sensors)
                        {
                            if (!s.Value.HasValue) continue;
                            double val = s.Value.Value;

                            if (s.SensorType == SensorType.Temperature && val > 0 && val < 130)
                            {
                                string n = s.Name ?? "";
                                if (n.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    n.IndexOf("Tctl", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    n.IndexOf("Tdie", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    if (!snap.CpuPackageTempC.HasValue || val > snap.CpuPackageTempC.Value)
                                        snap.CpuPackageTempC = val;
                                }
                                else if ((n.IndexOf("Core #", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                          n.IndexOf("CCD", StringComparison.OrdinalIgnoreCase) >= 0) &&
                                         n.IndexOf("Distance", StringComparison.OrdinalIgnoreCase) < 0)
                                {
                                    snap.CpuCoreTemps.Add(new KeyValuePair<string, double>(n, val));
                                    if (val > maxCoreTemp) maxCoreTemp = val;
                                }
                                else if (n.IndexOf("Distance", StringComparison.OrdinalIgnoreCase) < 0)
                                {
                                    if (!anyCpuTemp.HasValue || val > anyCpuTemp.Value)
                                        anyCpuTemp = val;
                                }
                            }
                            else if (s.SensorType == SensorType.Load &&
                                     string.Equals(s.Name, "CPU Total", StringComparison.OrdinalIgnoreCase))
                            {
                                snap.CpuLoadPct = (int)Math.Round(val);
                            }
                            else if (s.SensorType == SensorType.Clock &&
                                     (s.Name ?? "").IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                if (val > maxClock) maxClock = val;
                            }
                        }
                    }
                    else if (hw.HardwareType == HardwareType.GpuNvidia ||
                             hw.HardwareType == HardwareType.GpuAmd ||
                             hw.HardwareType == HardwareType.GpuIntel)
                    {
                        double? gTemp = null;
                        double? gLoad = null;
                        foreach (ISensor s in hw.Sensors)
                        {
                            if (!s.Value.HasValue) continue;
                            if (s.SensorType == SensorType.Temperature && s.Value.Value > 0 && s.Value.Value < 130)
                            {
                                if (!gTemp.HasValue || (s.Name ?? "").IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                                    gTemp = s.Value.Value;
                            }
                            else if (s.SensorType == SensorType.Load &&
                                     (s.Name ?? "").IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                gLoad = s.Value.Value;
                            }
                        }
                        if (gTemp.HasValue && (!snap.GpuTempC.HasValue || gTemp.Value > snap.GpuTempC.Value))
                        {
                            snap.GpuTempC = gTemp.Value;
                            snap.GpuInfo = gLoad.HasValue
                                ? string.Format("{0} | Uso: {1:N0}%", hw.Name, gLoad.Value)
                                : hw.Name;
                        }
                    }
                    else if (hw.HardwareType == HardwareType.Storage)
                    {
                        foreach (ISensor s in hw.Sensors)
                        {
                            if (s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value.Value > 0 && s.Value.Value < 120)
                            {
                                if (s.Value.Value > maxDisk) maxDisk = s.Value.Value;
                            }
                        }
                    }
                }
            }
            catch { }

            if (snap.CpuPackageTempC.HasValue)
                snap.CpuTempC = snap.CpuPackageTempC.Value;
            else if (maxCoreTemp > 0)
                snap.CpuTempC = maxCoreTemp;
            else if (anyCpuTemp.HasValue)
                snap.CpuTempC = anyCpuTemp.Value;

            if (maxClock > 0) snap.CpuClockMhz = (int)Math.Round(maxClock);
            if (maxDisk > 0) snap.DiskTempC = maxDisk;

            return snap;
        }

        public void Dispose()
        {
            if (computer != null)
            {
                try { computer.Close(); } catch { }
                computer = null;
            }
            opened = false;
        }
    }

    public class CrashSafeLogger : IDisposable
    {
        private readonly object sync = new object();
        private FileStream fs;
        private StreamWriter writer;
        public string FilePath { get; private set; }

        public CrashSafeLogger(string prefix)
        {
            string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            Directory.CreateDirectory(logDir);
            string fileName = string.Format("{0}_{1:yyyy-MM-dd_HH-mm-ss}.log", prefix, DateTime.Now);
            FilePath = Path.Combine(logDir, fileName);

            fs = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 4096, FileOptions.WriteThrough);
            writer = new StreamWriter(fs, Encoding.UTF8) { AutoFlush = true };
        }

        public void WriteLine(string text)
        {
            if (text == null) return;
            lock (sync)
            {
                if (writer == null) return;
                try
                {
                    writer.WriteLine("[{0:yyyy-MM-dd HH:mm:ss}] {1}", DateTime.Now, text.TrimEnd('\r', '\n'));
                    fs.Flush(true);
                }
                catch { }
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (writer != null) { try { writer.Dispose(); } catch { } writer = null; }
                if (fs != null) { try { fs.Dispose(); } catch { } fs = null; }
            }
        }
    }
}
