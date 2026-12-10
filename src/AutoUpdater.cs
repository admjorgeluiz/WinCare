using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    public static class AutoUpdater
    {
        // Defina seu repositorio GitHub no formato "usuario/repositorio"
        public const string GitHubRepo = "admjorgeluiz/WinCare";

        public static string CurrentVersion
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return string.Format("{0}.{1}.{2}", v.Major, v.Minor, v.Build);
            }
        }

        public static void CheckForUpdatesAsync(Form owner, bool silentIfUpToDate)
        {
            if (string.IsNullOrEmpty(GitHubRepo) || GitHubRepo.StartsWith("SEU-USUARIO/"))
            {
                if (!silentIfUpToDate && owner != null)
                {
                    MessageBox.Show(
                        "Configure o repositorio GitHub em src\\AutoUpdater.cs (GitHubRepo) antes de publicar a release.",
                        "Auto-Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                    string url = "https://api.github.com/repos/" + GitHubRepo + "/releases/latest";

                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "OtimizadorWindows/" + CurrentVersion;
                    req.Timeout = 8000;

                    string json;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream()))
                    {
                        json = sr.ReadToEnd();
                    }

                    string tag = ExtractJsonString(json, "tag_name");
                    if (string.IsNullOrEmpty(tag)) return;

                    string cleanTag = tag.TrimStart('v', 'V');
                    Version remoteVer, localVer;
                    if (!Version.TryParse(NormalizeVer(cleanTag), out remoteVer)) return;
                    if (!Version.TryParse(NormalizeVer(CurrentVersion), out localVer)) return;

                    if (remoteVer <= localVer)
                    {
                        if (!silentIfUpToDate)
                            ShowMsg(owner, "Voce ja esta na versao mais recente (v" + CurrentVersion + ").", "Atualizacoes", MessageBoxIcon.Information);
                        return;
                    }

                    string downloadUrl = FindSetupAssetUrl(json);
                    if (string.IsNullOrEmpty(downloadUrl))
                        downloadUrl = ExtractJsonString(json, "html_url");

                    if (owner == null || owner.IsDisposed) return;
                    owner.BeginInvoke((Action)delegate
                    {
                        var res = MessageBox.Show(
                            owner,
                            string.Format("Nova versao disponivel: v{0} (voce esta na v{1}).\n\nDeseja baixar e instalar a atualizacao agora?", cleanTag, CurrentVersion),
                            "Atualizacao Disponivel",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Information);

                        if (res == DialogResult.Yes)
                        {
                            if (downloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                DownloadAndRunInstaller(owner, downloadUrl, cleanTag);
                            else
                                try { Process.Start(downloadUrl); } catch { }
                        }
                    });
                }
                catch (Exception ex)
                {
                    if (!silentIfUpToDate)
                        ShowMsg(owner, "Nao foi possivel verificar atualizacoes:\n" + ex.Message, "Auto-Update", MessageBoxIcon.Warning);
                }
            });
        }

        private static void DownloadAndRunInstaller(Form owner, string url, string version)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string tempExe = Path.Combine(Path.GetTempPath(), "WinCare-Setup-" + version + ".exe");
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "OtimizadorWindows/" + CurrentVersion);
                        wc.DownloadFile(url, tempExe);
                    }

                    Process.Start(new ProcessStartInfo
                    {
                        FileName = tempExe,
                        Arguments = "/SILENT",
                        UseShellExecute = true
                    });

                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    ShowMsg(owner, "Erro ao baixar atualizacao:\n" + ex.Message, "Auto-Update", MessageBoxIcon.Error);
                }
            });
        }

        private static string NormalizeVer(string v)
        {
            string[] parts = v.Split('.');
            if (parts.Length == 2) return v + ".0.0";
            if (parts.Length == 3) return v + ".0";
            return v;
        }

        private static string ExtractJsonString(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static string FindSetupAssetUrl(string json)
        {
            MatchCollection matches = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"");
            foreach (Match m in matches)
            {
                string u = m.Groups[1].Value;
                if (u.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && u.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0)
                    return u;
            }
            return null;
        }

        private static void ShowMsg(Form owner, string msg, string title, MessageBoxIcon icon)
        {
            if (owner == null || owner.IsDisposed) return;
            try
            {
                owner.BeginInvoke((Action)delegate
                {
                    MessageBox.Show(owner, msg, title, MessageBoxButtons.OK, icon);
                });
            }
            catch { }
        }
    }
}
