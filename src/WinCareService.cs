using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;

namespace OtimizadorWindows
{
    public class WinCareService : ServiceBase
    {
        [DllImport("kernel32.dll")]
        private static extern uint WTSGetActiveConsoleSessionId();

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(IntPtr hExistingToken, uint dwDesiredAccess, IntPtr lpTokenAttributes, int ImpersonationLevel, int TokenType, out IntPtr phNewToken);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool SetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, ref uint TokenInformation, uint TokenInformationLength);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessAsUser(
            IntPtr hToken, string lpApplicationName, string lpCommandLine,
            IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles,
            uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        private const uint MAXIMUM_ALLOWED = 0x02000000;
        private const int SecurityIdentification = 1;
        private const int TokenPrimary = 1;
        private const int TokenSessionId = 12;
        private const uint CREATE_NO_WINDOW = 0x08000000;

        private volatile bool running;
        private Thread watchThread;
        private int activeAgentPid = -1;
        private uint activeSessionId = 0xFFFFFFFF;

        public WinCareService()
        {
            ServiceName = "WinCareService";
            CanStop = true;
            CanShutdown = true;
        }

        protected override void OnStart(string[] args)
        {
            running = true;
            watchThread = new Thread(WatchLoop) { IsBackground = true };
            watchThread.Start();
        }

        protected override void OnStop()
        {
            running = false;
            KillAgent();
        }

        protected override void OnShutdown()
        {
            OnStop();
        }

        private void WatchLoop()
        {
            string exePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WinCare.exe");

            while (running)
            {
                try
                {
                    uint sessionId = WTSGetActiveConsoleSessionId();
                    if (sessionId != 0xFFFFFFFF && File.Exists(exePath))
                    {
                        bool alive = IsAgentAlive();
                        if (!alive || sessionId != activeSessionId)
                        {
                            KillAgent();
                            if (LaunchAgentInSession(exePath, sessionId))
                            {
                                activeSessionId = sessionId;
                            }
                        }
                    }
                }
                catch { }

                for (int i = 0; i < 30 && running; i++)
                    Thread.Sleep(100);
            }
        }

        private bool IsAgentAlive()
        {
            if (activeAgentPid <= 0) return false;
            try
            {
                Process p = Process.GetProcessById(activeAgentPid);
                return !p.HasExited;
            }
            catch { return false; }
        }

        private void KillAgent()
        {
            if (activeAgentPid <= 0) return;
            try
            {
                Process p = Process.GetProcessById(activeAgentPid);
                if (!p.HasExited) p.Kill();
            }
            catch { }
            activeAgentPid = -1;
        }

        private bool LaunchAgentInSession(string exePath, uint sessionId)
        {
            IntPtr hToken = IntPtr.Zero;
            IntPtr hDupToken = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(Process.GetCurrentProcess().Handle, MAXIMUM_ALLOWED, out hToken))
                    return false;

                if (!DuplicateTokenEx(hToken, MAXIMUM_ALLOWED, IntPtr.Zero, SecurityIdentification, TokenPrimary, out hDupToken))
                    return false;

                if (!SetTokenInformation(hDupToken, TokenSessionId, ref sessionId, sizeof(uint)))
                    return false;

                STARTUPINFO si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(si);
                si.lpDesktop = @"winsta0\default";

                PROCESS_INFORMATION pi;
                string cmdLine = string.Format("\"{0}\" --agent-system", exePath);
                string workDir = Path.GetDirectoryName(exePath);

                if (CreateProcessAsUser(hDupToken, exePath, cmdLine, IntPtr.Zero, IntPtr.Zero, false, CREATE_NO_WINDOW, IntPtr.Zero, workDir, ref si, out pi))
                {
                    activeAgentPid = pi.dwProcessId;
                    CloseHandle(pi.hThread);
                    CloseHandle(pi.hProcess);
                    return true;
                }
                return false;
            }
            finally
            {
                if (hDupToken != IntPtr.Zero) CloseHandle(hDupToken);
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
            }
        }

        public static void Main()
        {
            ServiceBase.Run(new WinCareService());
        }
    }
}
