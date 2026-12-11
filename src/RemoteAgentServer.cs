using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    public class RemoteAgentServer : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, int dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetThreadDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public INPUTUNION u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx, dy;
            public uint mouseData, dwFlags, time;
            public IntPtr dwExtraInfo;
        }

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_UNICODE = 0x0004;

        private const uint MAXIMUM_ALLOWED = 0x02000000;

        private static IntPtr SwitchToInputDesktop()
        {
            try
            {
                IntPtr hDesk = OpenInputDesktop(0, false, MAXIMUM_ALLOWED);
                if (hDesk != IntPtr.Zero)
                {
                    SetThreadDesktop(hDesk);
                }
                return hDesk;
            }
            catch { return IntPtr.Zero; }
        }

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private TcpListener listener;
        private volatile bool running;
        private Thread listenThread;
        private ImageCodecInfo jpegCodec;

        public int Port { get; private set; }
        public string Token { get; private set; }
        public bool IsRunning { get { return running; } }
        public Action<string> OnLog { get; set; }

        public RemoteAgentServer()
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.MimeType == "image/jpeg")
                {
                    jpegCodec = codec;
                    break;
                }
            }
        }

        private void Log(string msg)
        {
            if (OnLog != null)
            {
                try { OnLog(string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, msg)); } catch { }
            }
        }

        public bool Start(int port, string token)
        {
            Stop();
            Port = port;
            Token = string.IsNullOrEmpty(token) ? RemoteProtocol.GenerateSecureToken(16) : token;
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                running = true;
                listenThread = new Thread(AcceptLoop) { IsBackground = true };
                listenThread.Start();
                Log(string.Format("Agente remoto ativo na porta {0} (aceite automatico).", port));
                return true;
            }
            catch (Exception ex)
            {
                running = false;
                Log("Erro ao iniciar agente remoto: " + ex.Message);
                return false;
            }
        }

        public void Stop()
        {
            running = false;
            if (listener != null)
            {
                try { listener.Stop(); } catch { }
                listener = null;
            }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    client.NoDelay = true;
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch
                {
                    if (!running) break;
                    Thread.Sleep(200);
                }
            }
        }

        private void HandleClient(object state)
        {
            TcpClient client = state as TcpClient;
            if (client == null) return;
            string remoteEp = "";
            try { remoteEp = Convert.ToString(client.Client.RemoteEndPoint); } catch { }

            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                {
                    stream.ReadTimeout = 15000;
                    stream.WriteTimeout = 15000;

                    // 1. Handshake de autenticacao
                    RemoteMsgType msgType;
                    byte[] payload;
                    if (!RemoteProtocol.ReadMessage(stream, out msgType, out payload) || msgType != RemoteMsgType.Auth)
                    {
                        RemoteProtocol.SendText(stream, RemoteMsgType.AuthFail, "Handshake invalido");
                        return;
                    }

                    string receivedToken = Encoding.UTF8.GetString(payload ?? new byte[0]);
                    if (!string.Equals(receivedToken, Token, StringComparison.Ordinal))
                    {
                        Log("Tentativa recusada (token invalido) de " + remoteEp);
                        RemoteProtocol.SendText(stream, RemoteMsgType.AuthFail, "Token invalido");
                        return;
                    }

                    RemoteProtocol.SendText(stream, RemoteMsgType.AuthOk, Environment.MachineName);
                    Log("Suporte conectado (aceito automaticamente): " + remoteEp);

                    stream.ReadTimeout = 60000;
                    while (running && client.Connected)
                    {
                        if (!RemoteProtocol.ReadMessage(stream, out msgType, out payload))
                            break;

                        switch (msgType)
                        {
                            case RemoteMsgType.Ping:
                                RemoteProtocol.SendText(stream, RemoteMsgType.Pong,
                                    string.Format("{0}|{1}", Environment.MachineName, Environment.UserName));
                                break;

                            case RemoteMsgType.RequestFrame:
                                int quality = (payload != null && payload.Length > 0) ? payload[0] : 55;
                                if (quality < 20) quality = 20;
                                if (quality > 95) quality = 95;
                                byte[] frame = CaptureScreenJpeg(quality);
                                RemoteProtocol.SendMessage(stream, RemoteMsgType.FrameData, frame);
                                break;

                            case RemoteMsgType.MouseEvent:
                                HandleMouse(payload);
                                break;

                            case RemoteMsgType.KeyEvent:
                                HandleKey(payload);
                                break;

                            case RemoteMsgType.SendText:
                                HandleSendText(Encoding.UTF8.GetString(payload ?? new byte[0]));
                                break;

                            case RemoteMsgType.RequestXray:
                                RemoteProtocol.SendText(stream, RemoteMsgType.XrayData, BuildXrayText());
                                break;

                            case RemoteMsgType.RequestTemp:
                                RemoteProtocol.SendText(stream, RemoteMsgType.TempData, BuildTempText());
                                break;

                            case RemoteMsgType.RequestCleanTemp:
                                string cleanRes = SystemHelper.CleanTempFolders();
                                SystemHelper.RunCommandCapture("ipconfig.exe", "/flushdns");
                                RemoteProtocol.SendText(stream, RemoteMsgType.CommandResult, cleanRes + "\r\nCache DNS limpo com sucesso.");
                                break;

                            case RemoteMsgType.RequestReboot:
                                RemoteProtocol.SendText(stream, RemoteMsgType.CommandResult, "Reiniciando o PC remoto em 5 segundos...");
                                SystemHelper.RunCommandCapture("shutdown.exe", "/r /t 5 /c \"Reiniciado remotamente pelo WinCare Suporte\"");
                                break;
                        }
                    }
                }
            }
            catch { }
            finally
            {
                Log("Sessao de suporte encerrada: " + remoteEp);
            }
        }

        private byte[] CaptureScreenJpeg(int quality)
        {
            IntPtr hDesk = SwitchToInputDesktop();
            try
            {
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
                int w = bounds.Width;
                int h = bounds.Height;

                using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);

                    using (var ms = new MemoryStream())
                    {
                        // Header: 4 bytes width + 4 bytes height
                        ms.Write(BitConverter.GetBytes(w), 0, 4);
                        ms.Write(BitConverter.GetBytes(h), 0, 4);

                        if (jpegCodec != null)
                        {
                            using (var ep = new EncoderParameters(1))
                            {
                                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                                bmp.Save(ms, jpegCodec, ep);
                            }
                        }
                        else
                        {
                            bmp.Save(ms, ImageFormat.Jpeg);
                        }
                        return ms.ToArray();
                    }
                }
            }
            finally
            {
                if (hDesk != IntPtr.Zero) CloseDesktop(hDesk);
            }
        }

        private void HandleMouse(byte[] p)
        {
            if (p == null || p.Length < 13) return;
            IntPtr hDesk = SwitchToInputDesktop();
            try
            {
                byte action = p[0];
                int x = BitConverter.ToInt32(p, 1);
                int y = BitConverter.ToInt32(p, 5);
                int delta = BitConverter.ToInt32(p, 9);

                SetCursorPos(x, y);
                switch (action)
                {
                    case 1: mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero); break;
                    case 2: mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero); break;
                    case 3: mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero); break;
                    case 4: mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero); break;
                    case 5: mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, UIntPtr.Zero); break;
                    case 6: mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero); break;
                    case 7: mouse_event(MOUSEEVENTF_WHEEL, 0, 0, delta, UIntPtr.Zero); break;
                }
            }
            finally
            {
                if (hDesk != IntPtr.Zero) CloseDesktop(hDesk);
            }
        }

        private void HandleKey(byte[] p)
        {
            if (p == null || p.Length < 3) return;
            IntPtr hDesk = SwitchToInputDesktop();
            try
            {
                bool isDown = p[0] != 0;
                byte vk = p[1];
                keybd_event(vk, 0, isDown ? 0u : KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            finally
            {
                if (hDesk != IntPtr.Zero) CloseDesktop(hDesk);
            }
        }

        private void HandleSendText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            IntPtr hDesk = SwitchToInputDesktop();
            try
            {
                int sz = Marshal.SizeOf(typeof(INPUT));
                foreach (char ch in text)
                {
                    if (ch == '\r') continue;
                    if (ch == '\n')
                    {
                        keybd_event(0x0D, 0, 0, UIntPtr.Zero);
                        keybd_event(0x0D, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                        continue;
                    }
                    INPUT[] inputs = new INPUT[2];
                    inputs[0].type = INPUT_KEYBOARD;
                    inputs[0].u.ki.wScan = (ushort)ch;
                    inputs[0].u.ki.dwFlags = KEYEVENTF_UNICODE;

                    inputs[1].type = INPUT_KEYBOARD;
                    inputs[1].u.ki.wScan = (ushort)ch;
                    inputs[1].u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;

                    SendInput(2, inputs, sz);
                }
            }
            finally
            {
                if (hDesk != IntPtr.Zero) CloseDesktop(hDesk);
            }
        }

        private string BuildXrayText()
        {
            SystemSummary s = SystemHelper.CollectSummary();
            var sb = new StringBuilder();
            sb.AppendLine("=== RAIO-X REMOTO: " + Environment.MachineName + " ===");
            sb.AppendLine("Modelo:      " + s.Model);
            sb.AppendLine("Sistema:     " + s.Os);
            sb.AppendLine("CPU:         " + s.Cpu);
            sb.AppendLine("RAM:         " + s.Ram);
            sb.AppendLine("GPU:         " + s.Gpu);
            sb.AppendLine("Energia:     " + s.PowerPlan);
            sb.AppendLine("Ultimo Boot: " + s.LastBoot);
            sb.AppendLine("--- Discos ---");
            foreach (DiskItem d in s.Disks)
                sb.AppendLine(string.Format("  {0} ({1}) - {2:N1} GB livres / {3:N1} GB ({4:N1}%) [{5}]",
                    d.Drive, d.Label, d.FreeGb, d.TotalGb, d.FreePct, d.Status));
            sb.AppendLine("--- Erros de Servico/Boot (7 dias): " + s.BootErrors.Count + " ---");
            foreach (EventAlert e in s.BootErrors)
                sb.AppendLine(string.Format("  [{0}] ID {1}: {2}", e.Time, e.EventId, e.Message));
            return sb.ToString();
        }

        private string BuildTempText()
        {
            using (var mon = new HardwareThermalMonitor())
            {
                ThermalSnapshot s = mon.ReadSnapshot();
                var sb = new StringBuilder();
                sb.AppendLine("=== TEMPERATURAS REMOTAS: " + Environment.MachineName + " ===");
                sb.AppendLine("CPU Package: " + (s.CpuTempC.HasValue ? string.Format("{0:N1} C", s.CpuTempC.Value) : "N/D"));
                sb.AppendLine(string.Format("CPU Uso/Clk: {0}% | {1} MHz", s.CpuLoadPct, s.CpuClockMhz));
                if (s.CpuCoreTemps.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var kv in s.CpuCoreTemps)
                        parts.Add(string.Format("{0}: {1:N0} C", kv.Key, kv.Value));
                    sb.AppendLine("Cores:       " + string.Join(" | ", parts.ToArray()));
                }
                sb.AppendLine("GPU:         " + (s.GpuTempC.HasValue ? string.Format("{0:N0} C ({1})", s.GpuTempC.Value, s.GpuInfo) : "N/D"));
                sb.AppendLine("Disco:       " + (s.DiskTempC.HasValue ? string.Format("{0:N0} C", s.DiskTempC.Value) : "N/D"));
                return sb.ToString();
            }
        }

        public static List<string> GetLocalAndVpnIps()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            result.Add(string.Format("{0} ({1})", ua.Address, ni.Name));
                        }
                    }
                }
            }
            catch { }
            return result;
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
