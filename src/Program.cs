using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            bool startInBackground = false;
            bool agentSystemMode = false;

            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startInBackground = true;
                    }
                    else if (string.Equals(a, "--agent-system", StringComparison.OrdinalIgnoreCase))
                    {
                        agentSystemMode = true;
                    }
                }
            }

            try { SetProcessDPIAware(); } catch { }

            if (agentSystemMode)
            {
                int port;
                string token;
                RemoteConfig.Load(out port, out token);
                using (var server = new RemoteAgentServer())
                {
                    server.Start(port, token);
                    Thread.Sleep(Timeout.Infinite);
                }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(startInBackground));
        }
    }
}
