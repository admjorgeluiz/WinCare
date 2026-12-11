using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    public class ClinicPcEntry
    {
        public string Name { get; set; }
        public string Clinic { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string Token { get; set; }
    }

    public class SupportForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private static readonly Color BgWindow = Color.FromArgb(15, 17, 25);
        private static readonly Color BgCard = Color.FromArgb(26, 30, 44);
        private static readonly Color BgGrid = Color.FromArgb(22, 25, 37);
        private static readonly Color BgGridHeader = Color.FromArgb(32, 37, 54);
        private static readonly Color BorderSubtle = Color.FromArgb(44, 50, 72);
        private static readonly Color TextPrimary = Color.FromArgb(242, 245, 252);
        private static readonly Color TextMuted = Color.FromArgb(148, 158, 182);
        private static readonly Color Accent = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentOrange = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentRed = Color.FromArgb(239, 68, 68);

        private List<ClinicPcEntry> pcs = new List<ClinicPcEntry>();
        private DataGridView dgvPcs;
        private ModernTextBox txtName, txtClinic, txtHost, txtPort, txtToken;
        private TextBox txtLog;
        private ModernBadge lblOnlineSummary;
        private System.Windows.Forms.Timer onlineTimer;
        private volatile bool checkingOnline = false;

        private string PcsFilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinCare");
                try { Directory.CreateDirectory(dir); } catch { }
                string appDataFile = Path.Combine(dir, "remote_pcs.txt");
                if (!File.Exists(appDataFile))
                {
                    string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "remote_pcs.txt");
                    if (File.Exists(legacy))
                    {
                        try { File.Copy(legacy, appDataFile, false); } catch { }
                    }
                }
                return appDataFile;
            }
        }

        public SupportForm()
        {
            Text = "WinCare Suporte - Gerenciador Remoto";
            Size = new Size(1060, 720);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            try { Icon = UiDraw.CreateAppIcon(); } catch { }
            ApplyDarkChrome();
            BuildUi();
            LoadPcs();

            onlineTimer = new System.Windows.Forms.Timer { Interval = 10000 };
            onlineTimer.Tick += delegate { TestAllOnlineAsync(false); };
            Load += delegate
            {
                TestAllOnlineAsync(false);
                onlineTimer.Start();
                AutoUpdater.CheckForUpdatesAsync(this, true);
            };
        }

        private void ApplyDarkChrome()
        {
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
                int cornerPref = 2;
                DwmSetWindowAttribute(Handle, 33, ref cornerPref, sizeof(int));
                int captionColor = ColorTranslator.ToWin32(BgWindow);
                DwmSetWindowAttribute(Handle, 35, ref captionColor, sizeof(int));
            }
            catch { }
        }

        private void BuildUi()
        {
            Padding = new Padding(22, 16, 22, 18);

            // Header
            var header = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = BgWindow };
            var lt = new Label
            {
                Text = "WINCARE SUPORTE  •  Acesso Remoto",
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                ForeColor = Accent,
                Location = new Point(0, 0),
                AutoSize = true
            };
            var ls = new Label
            {
                Text = "Gerencie e acesse PCs remotamente via VPN (Tailscale / WireGuard)",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = TextMuted,
                Location = new Point(2, 34),
                AutoSize = true
            };
            header.Controls.Add(lt);
            header.Controls.Add(ls);

            lblOnlineSummary = new ModernBadge
            {
                Text = "● Verificando dispositivos...",
                FillColor = Color.FromArgb(24, 34, 54),
                BorderColor = Accent,
                ForeColor = Accent,
                Size = new Size(260, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(header.Width - 262, 14)
            };
            header.Controls.Add(lblOnlineSummary);

            // Add PC Card
            var addCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 86,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                AccentTopColor = Accent,
                Padding = new Padding(12)
            };

            txtName = AddField(addCard, "Nome do PC", "", 14, 150);
            txtClinic = AddField(addCard, "Grupo / Local", "", 174, 120);
            txtHost = AddField(addCard, "IP (Tailscale / WireGuard)", "", 304, 175);
            txtPort = AddField(addCard, "Porta", RemoteProtocol.DefaultPort.ToString(), 489, 68);
            txtToken = AddField(addCard, "Token do PC", "", 567, 165);

            var btnAdd = MakeBtn("Adicionar PC", AccentGreen, 165, "\uE710");
            btnAdd.Location = new Point(744, 31);
            btnAdd.Click += OnAddPcClick;
            addCard.Controls.Add(btnAdd);

            // Actions Bar
            var bar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = BgWindow };
            var btnConnect = MakeBtn("Conectar Tela", Accent, 170, "\uE7F4");
            btnConnect.Location = new Point(0, 10);
            btnConnect.Click += OnConnectScreenClick;

            var btnXray = MakeBtn("Raio-X Remoto", AccentOrange, 180, "\uE9D9");
            btnXray.Location = new Point(180, 10);
            btnXray.Click += delegate { RunRemoteDiagnostic(RemoteMsgType.RequestXray, "Raio-X"); };

            var btnTemp = MakeBtn("Temperaturas", AccentGreen, 160, "\uE9CA");
            btnTemp.Location = new Point(370, 10);
            btnTemp.Click += delegate { RunRemoteDiagnostic(RemoteMsgType.RequestTemp, "Temperaturas"); };

            var btnPing = MakeBtn("Testar Online", Color.FromArgb(99, 102, 241), 155, "\uE72C");
            btnPing.Location = new Point(540, 10);
            btnPing.Click += delegate { TestAllOnlineAsync(true); };

            var btnRemove = MakeBtn("Remover", AccentRed, 125, "\uE74D");
            btnRemove.Location = new Point(705, 10);
            btnRemove.Click += OnRemovePcClick;

            var btnExportMobile = MakeBtn("QR Code Celular", Color.FromArgb(50, 58, 82), 165, "\uED14");
            btnExportMobile.Location = new Point(840, 10);
            btnExportMobile.Click += OnExportForMobileClick;

            bar.Controls.Add(btnConnect);
            bar.Controls.Add(btnXray);
            bar.Controls.Add(btnTemp);
            bar.Controls.Add(btnPing);
            bar.Controls.Add(btnRemove);
            bar.Controls.Add(btnExportMobile);

            // Grid of PCs
            dgvPcs = new DataGridView
            {
                BackgroundColor = BgGrid,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(36, 42, 60),
                EnableHeadersVisualStyles = false,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 34,
                RowTemplate = { Height = 30 }
            };
            dgvPcs.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgGridHeader,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Padding = new Padding(8, 0, 8, 0)
            };
            dgvPcs.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgGrid,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9f),
                SelectionBackColor = Color.FromArgb(42, 54, 80),
                SelectionForeColor = Color.White,
                Padding = new Padding(8, 0, 8, 0)
            };
            dgvPcs.Columns.Add("Name", "Nome do PC");
            dgvPcs.Columns.Add("Clinic", "Grupo / Local");
            dgvPcs.Columns.Add("Host", "IP / Host");
            dgvPcs.Columns.Add("Port", "Porta");
            dgvPcs.Columns.Add("Status", "Status");
            dgvPcs.Columns[0].FillWeight = 85;
            dgvPcs.Columns[1].FillWeight = 60;
            dgvPcs.Columns[2].FillWeight = 75;
            dgvPcs.Columns[3].FillWeight = 35;
            dgvPcs.Columns[4].FillWeight = 65;
            dgvPcs.CellDoubleClick += delegate { OnConnectScreenClick(null, null); };
            UiDraw.ApplyDarkScrollbars(dgvPcs);

            var gridCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 220,
                CornerRadius = 12,
                FillColor = BgGrid,
                BorderColor = BorderSubtle,
                Padding = new Padding(8)
            };
            dgvPcs.Dock = DockStyle.Fill;
            gridCard.Controls.Add(dgvPcs);

            var spacer = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = BgWindow };

            // Log output
            txtLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = BgGrid,
                ForeColor = Color.FromArgb(200, 235, 255),
                Font = new Font("Consolas", 9.2f),
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill
            };
            UiDraw.ApplyDarkScrollbars(txtLog);
            var logCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = 12,
                FillColor = BgGrid,
                BorderColor = BorderSubtle,
                Padding = new Padding(8)
            };
            logCard.Controls.Add(txtLog);

            Controls.Add(logCard);
            Controls.Add(spacer);
            Controls.Add(gridCard);
            Controls.Add(bar);
            Controls.Add(addCard);
            Controls.Add(header);
        }

        private ModernTextBox AddField(Panel parent, string label, string defaultVal, int x, int width)
        {
            var lbl = new Label
            {
                Text = label,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8f),
                Location = new Point(x, 14),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            var tb = new ModernTextBox
            {
                Text = defaultVal,
                Location = new Point(x, 33),
                Size = new Size(width, 32)
            };
            parent.Controls.Add(lbl);
            parent.Controls.Add(tb);
            return tb;
        }

        private ModernButton MakeBtn(string text, Color bg, int width, string glyph = "")
        {
            return new ModernButton
            {
                Text = text,
                Glyph = glyph,
                FillColor = bg,
                HoverColor = ControlPaint.Light(bg, 0.14f),
                PressColor = ControlPaint.Dark(bg, 0.10f),
                Size = new Size(width, 36),
                CornerRadius = 9
            };
        }

        private void LoadPcs()
        {
            pcs.Clear();
            try
            {
                if (File.Exists(PcsFilePath))
                {
                    foreach (string line in File.ReadAllLines(PcsFilePath, Encoding.UTF8))
                    {
                        string[] p = line.Split('|');
                        if (p.Length >= 5)
                        {
                            int port;
                            if (!int.TryParse(p[3], out port)) port = RemoteProtocol.DefaultPort;
                            pcs.Add(new ClinicPcEntry
                            {
                                Name = p[0],
                                Clinic = p[1],
                                Host = p[2],
                                Port = port,
                                Token = p[4]
                            });
                        }
                    }
                }
            }
            catch { }
            RefreshGrid();
        }

        private void SavePcs()
        {
            try
            {
                var lines = new List<string>();
                foreach (var pc in pcs)
                    lines.Add(string.Format("{0}|{1}|{2}|{3}|{4}", pc.Name, pc.Clinic, pc.Host, pc.Port, pc.Token));
                File.WriteAllLines(PcsFilePath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        private void RefreshGrid()
        {
            dgvPcs.Rows.Clear();
            foreach (var pc in pcs)
            {
                int r = dgvPcs.Rows.Add(pc.Name, pc.Clinic, pc.Host, pc.Port.ToString(), "Nao testado");
                dgvPcs.Rows[r].Tag = pc;
            }
        }

        private void OnAddPcClick(object sender, EventArgs e)
        {
            string name = txtName.Text.Trim();
            string clinic = txtClinic.Text.Trim();
            string host = txtHost.Text.Trim();
            int port;
            if (!int.TryParse(txtPort.Text.Trim(), out port)) port = RemoteProtocol.DefaultPort;
            string token = txtToken.Text.Trim();

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(host))
            {
                MessageBox.Show("Informe o Nome do PC e o IP (Tailscale ou WireGuard).", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            pcs.Add(new ClinicPcEntry { Name = name, Clinic = clinic, Host = host, Port = port, Token = token });
            SavePcs();
            RefreshGrid();
            AppendLog("PC adicionado: " + name + " (" + host + ")");
        }

        private void OnRemovePcClick(object sender, EventArgs e)
        {
            ClinicPcEntry pc = GetSelectedPc();
            if (pc == null) return;
            pcs.Remove(pc);
            SavePcs();
            RefreshGrid();
        }

        private void OnExportForMobileClick(object sender, EventArgs e)
        {
            if (pcs.Count == 0)
            {
                MessageBox.Show("Nenhum PC cadastrado para exportar.", "Exportar p/ Celular", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var sb = new StringBuilder();
            sb.Append("[");
            for (int i = 0; i < pcs.Count; i++)
            {
                var pc = pcs[i];
                if (i > 0) sb.Append(",");
                sb.AppendFormat(
                    "{{\"name\":\"{0}\",\"group\":\"{1}\",\"host\":\"{2}\",\"port\":{3},\"token\":\"{4}\"}}",
                    (pc.Name ?? "").Replace("\"", ""),
                    (pc.Clinic ?? "Geral").Replace("\"", ""),
                    (pc.Host ?? "").Replace("\"", ""),
                    pc.Port,
                    (pc.Token ?? "").Replace("\"", ""));
            }
            sb.Append("]");
            QrHelper.ShowQrDialog(
                this,
                "Exportar PCs para o Celular",
                string.Format("Escaneie no WinCare Mobile para importar {0} PC(s)", pcs.Count),
                sb.ToString());
        }

        private ClinicPcEntry GetSelectedPc()
        {
            if (dgvPcs.SelectedRows.Count == 0)
            {
                MessageBox.Show("Selecione um PC na lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            return dgvPcs.SelectedRows[0].Tag as ClinicPcEntry;
        }

        private void OnConnectScreenClick(object sender, EventArgs e)
        {
            ClinicPcEntry pc = GetSelectedPc();
            if (pc == null) return;
            var viewer = new RemoteViewerForm(pc);
            viewer.Show();
        }

        private void TestAllOnlineAsync(bool verbose)
        {
            if (checkingOnline) return;
            int total = dgvPcs.Rows.Count;
            if (total == 0)
            {
                if (lblOnlineSummary != null)
                {
                    lblOnlineSummary.Text = "Nenhum PC cadastrado";
                    lblOnlineSummary.ForeColor = TextMuted;
                }
                return;
            }

            checkingOnline = true;
            if (verbose) AppendLog("Testando conexao com os PCs cadastrados...");

            int remaining = total;
            int onlineCount = 0;

            for (int i = 0; i < total; i++)
            {
                int rowIdx = i;
                ClinicPcEntry pc = dgvPcs.Rows[i].Tag as ClinicPcEntry;
                if (pc == null)
                {
                    if (Interlocked.Decrement(ref remaining) == 0) checkingOnline = false;
                    continue;
                }

                ThreadPool.QueueUserWorkItem(delegate
                {
                    string status = "● OFFLINE";
                    Color col = AccentRed;
                    bool isOnline = false;
                    try
                    {
                        using (var client = new TcpClient())
                        {
                            var ar = client.BeginConnect(pc.Host, pc.Port, null, null);
                            if (ar.AsyncWaitHandle.WaitOne(2200))
                            {
                                client.EndConnect(ar);
                                using (var stream = client.GetStream())
                                {
                                    stream.ReadTimeout = 2500;
                                    RemoteProtocol.SendText(stream, RemoteMsgType.Auth, pc.Token);
                                    RemoteMsgType t;
                                    byte[] p;
                                    if (RemoteProtocol.ReadMessage(stream, out t, out p) && t == RemoteMsgType.AuthOk)
                                    {
                                        status = "● ONLINE (" + Encoding.UTF8.GetString(p) + ")";
                                        col = AccentGreen;
                                        isOnline = true;
                                    }
                                    else
                                    {
                                        status = "● TOKEN INVALIDO";
                                        col = AccentOrange;
                                    }
                                }
                            }
                        }
                    }
                    catch { }

                    if (isOnline) Interlocked.Increment(ref onlineCount);
                    int left = Interlocked.Decrement(ref remaining);

                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (rowIdx < dgvPcs.Rows.Count)
                            {
                                dgvPcs.Rows[rowIdx].Cells[4].Value = status;
                                dgvPcs.Rows[rowIdx].Cells[4].Style.ForeColor = col;
                            }
                            if (left == 0)
                            {
                                checkingOnline = false;
                                if (lblOnlineSummary != null)
                                {
                                    lblOnlineSummary.Text = string.Format("● {0} de {1} online  •  {2:HH:mm:ss}", onlineCount, total, DateTime.Now);
                                    lblOnlineSummary.FillColor = onlineCount > 0 ? Color.FromArgb(20, 48, 38) : Color.FromArgb(55, 22, 26);
                                    lblOnlineSummary.BorderColor = onlineCount > 0 ? AccentGreen : AccentRed;
                                    lblOnlineSummary.ForeColor = onlineCount > 0 ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113);
                                    lblOnlineSummary.Invalidate();
                                }
                            }
                        });
                    }
                    catch
                    {
                        if (left == 0) checkingOnline = false;
                    }
                });
            }
        }

        private void RunRemoteDiagnostic(RemoteMsgType reqType, string label)
        {
            ClinicPcEntry pc = GetSelectedPc();
            if (pc == null) return;

            AppendLog(string.Format(">>> Solicitando {0} de {1} ({2})...", label, pc.Name, pc.Host));
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    using (var client = new TcpClient())
                    {
                        var ar = client.BeginConnect(pc.Host, pc.Port, null, null);
                        if (!ar.AsyncWaitHandle.WaitOne(4000))
                        {
                            AppendLog("Erro: Tempo esgotado ao conectar em " + pc.Host);
                            return;
                        }
                        client.EndConnect(ar);
                        using (var stream = client.GetStream())
                        {
                            stream.ReadTimeout = 20000;
                            RemoteProtocol.SendText(stream, RemoteMsgType.Auth, pc.Token);
                            RemoteMsgType t;
                            byte[] p;
                            if (!RemoteProtocol.ReadMessage(stream, out t, out p) || t != RemoteMsgType.AuthOk)
                            {
                                AppendLog("Erro de autenticacao: verifique o Token.");
                                return;
                            }

                            RemoteProtocol.SendMessage(stream, reqType, null);
                            if (RemoteProtocol.ReadMessage(stream, out t, out p))
                            {
                                AppendLog(Encoding.UTF8.GetString(p ?? new byte[0]));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppendLog("Erro ao consultar " + pc.Name + ": " + ex.Message);
                }
            });
        }

        private void AppendLog(string text)
        {
            if (txtLog.InvokeRequired)
            {
                txtLog.BeginInvoke((Action)delegate { AppendLog(text); });
                return;
            }
            txtLog.AppendText(text + "\r\n");
        }
    }

    public class RemoteViewerForm : Form
    {
        private readonly ClinicPcEntry target;
        private PictureBox picScreen;
        private ComboBox cmbQuality;
        private Label lblStatus;
        private volatile bool active = true;
        private TcpClient client;
        private NetworkStream stream;
        private readonly object sendLock = new object();
        private int remoteWidth = 1920;
        private int remoteHeight = 1080;

        public RemoteViewerForm(ClinicPcEntry pc)
        {
            target = pc;
            Text = string.Format("Controle Remoto - {0} ({1})", pc.Name, pc.Host);
            Size = new Size(1200, 740);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(15, 17, 25);
            ForeColor = Color.White;
            KeyPreview = true;
            DoubleBuffered = true;

            var topBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(24, 28, 40) };
            lblStatus = new Label
            {
                Text = "Conectando em " + pc.Host + "...",
                ForeColor = Color.FromArgb(56, 189, 248),
                Location = new Point(12, 11),
                AutoSize = true
            };
            var lblQ = new Label { Text = "Qualidade:", ForeColor = Color.Silver, Location = new Point(420, 11), AutoSize = true };
            cmbQuality = new ComboBox
            {
                Location = new Point(490, 8),
                Width = 120,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbQuality.Items.AddRange(new object[] { "Rapido (40%)", "Balanceado (60%)", "Alta (80%)" });
            cmbQuality.SelectedIndex = 1;

            topBar.Controls.Add(lblStatus);
            topBar.Controls.Add(lblQ);
            topBar.Controls.Add(cmbQuality);

            picScreen = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Color.Black
            };
            picScreen.MouseMove += OnScreenMouseMove;
            picScreen.MouseDown += OnScreenMouseDown;
            picScreen.MouseUp += OnScreenMouseUp;
            picScreen.MouseWheel += OnScreenMouseWheel;

            Controls.Add(picScreen);
            Controls.Add(topBar);

            KeyDown += OnViewerKeyDown;
            KeyUp += OnViewerKeyUp;
            Load += delegate { StartSession(); };
        }

        private byte GetSelectedQuality()
        {
            int idx = 1;
            try { Invoke((Action)delegate { idx = cmbQuality.SelectedIndex; }); } catch { }
            if (idx == 0) return 40;
            if (idx == 2) return 80;
            return 60;
        }

        private void StartSession()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    client = new TcpClient();
                    client.NoDelay = true;
                    var ar = client.BeginConnect(target.Host, target.Port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(5000))
                    {
                        SetStatus("Erro: tempo esgotado ao conectar.");
                        return;
                    }
                    client.EndConnect(ar);
                    stream = client.GetStream();
                    stream.ReadTimeout = 15000;

                    RemoteProtocol.SendText(stream, RemoteMsgType.Auth, target.Token);
                    RemoteMsgType t;
                    byte[] p;
                    if (!RemoteProtocol.ReadMessage(stream, out t, out p) || t != RemoteMsgType.AuthOk)
                    {
                        SetStatus("Erro: Token recusado pelo PC remoto.");
                        return;
                    }

                    SetStatus("Conectado em " + Encoding.UTF8.GetString(p) + " (Controle ativo)");

                    while (active && client.Connected)
                    {
                        byte q = GetSelectedQuality();
                        lock (sendLock)
                        {
                            RemoteProtocol.SendMessage(stream, RemoteMsgType.RequestFrame, new byte[] { q });
                        }

                        if (!RemoteProtocol.ReadMessage(stream, out t, out p)) break;
                        if (t == RemoteMsgType.FrameData && p != null && p.Length > 8)
                        {
                            int w = BitConverter.ToInt32(p, 0);
                            int h = BitConverter.ToInt32(p, 4);
                            remoteWidth = w;
                            remoteHeight = h;

                            using (var ms = new MemoryStream(p, 8, p.Length - 8))
                            {
                                Image img = Image.FromStream(ms);
                                BeginInvoke((Action)delegate
                                {
                                    Image old = picScreen.Image;
                                    picScreen.Image = img;
                                    if (old != null) old.Dispose();
                                });
                            }
                        }
                        Thread.Sleep(60);
                    }
                }
                catch (Exception ex)
                {
                    if (active) SetStatus("Desconectado: " + ex.Message);
                }
            });
        }

        private void SetStatus(string text)
        {
            if (IsDisposed) return;
            try { BeginInvoke((Action)delegate { lblStatus.Text = text; }); } catch { }
        }

        private Point MapToRemote(Point local)
        {
            if (picScreen.Width <= 0 || picScreen.Height <= 0) return Point.Empty;
            int rx = (int)((double)local.X / picScreen.Width * remoteWidth);
            int ry = (int)((double)local.Y / picScreen.Height * remoteHeight);
            return new Point(rx, ry);
        }

        private void SendMouse(byte action, Point local, int delta)
        {
            if (!active || stream == null) return;
            Point r = MapToRemote(local);
            byte[] buf = new byte[13];
            buf[0] = action;
            Buffer.BlockCopy(BitConverter.GetBytes(r.X), 0, buf, 1, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(r.Y), 0, buf, 5, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(delta), 0, buf, 9, 4);
            try { lock (sendLock) { RemoteProtocol.SendMessage(stream, RemoteMsgType.MouseEvent, buf); } } catch { }
        }

        private DateTime lastMoveSent = DateTime.MinValue;
        private void OnScreenMouseMove(object sender, MouseEventArgs e)
        {
            if ((DateTime.Now - lastMoveSent).TotalMilliseconds < 40) return;
            lastMoveSent = DateTime.Now;
            SendMouse(0, e.Location, 0);
        }

        private void OnScreenMouseDown(object sender, MouseEventArgs e)
        {
            byte act = e.Button == MouseButtons.Right ? (byte)3 : (e.Button == MouseButtons.Middle ? (byte)5 : (byte)1);
            SendMouse(act, e.Location, 0);
        }

        private void OnScreenMouseUp(object sender, MouseEventArgs e)
        {
            byte act = e.Button == MouseButtons.Right ? (byte)4 : (e.Button == MouseButtons.Middle ? (byte)6 : (byte)2);
            SendMouse(act, e.Location, 0);
        }

        private void OnScreenMouseWheel(object sender, MouseEventArgs e)
        {
            SendMouse(7, e.Location, e.Delta);
        }

        private void OnViewerKeyDown(object sender, KeyEventArgs e)
        {
            if (!active || stream == null) return;
            byte[] buf = new byte[] { 1, (byte)(e.KeyValue & 0xFF), 0 };
            try { lock (sendLock) { RemoteProtocol.SendMessage(stream, RemoteMsgType.KeyEvent, buf); } } catch { }
            e.SuppressKeyPress = true;
        }

        private void OnViewerKeyUp(object sender, KeyEventArgs e)
        {
            if (!active || stream == null) return;
            byte[] buf = new byte[] { 0, (byte)(e.KeyValue & 0xFF), 0 };
            try { lock (sendLock) { RemoteProtocol.SendMessage(stream, RemoteMsgType.KeyEvent, buf); } } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            active = false;
            try { if (client != null) client.Close(); } catch { }
            base.OnFormClosing(e);
        }
    }
}
