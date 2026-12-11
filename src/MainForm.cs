using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace OtimizadorWindows
{
    public class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // Paleta Fluent Dark
        private static readonly Color BgWindow = Color.FromArgb(15, 17, 25);
        private static readonly Color BgSidebar = Color.FromArgb(20, 23, 34);
        private static readonly Color BgCard = Color.FromArgb(26, 30, 44);
        private static readonly Color BgGrid = Color.FromArgb(22, 25, 37);
        private static readonly Color BgGridAlt = Color.FromArgb(26, 30, 44);
        private static readonly Color BgGridHeader = Color.FromArgb(32, 37, 54);
        private static readonly Color BorderSubtle = Color.FromArgb(44, 50, 72);
        private static readonly Color TextPrimary = Color.FromArgb(242, 245, 252);
        private static readonly Color TextMuted = Color.FromArgb(148, 158, 182);
        private static readonly Color Accent = Color.FromArgb(56, 189, 248);       // Sky
        private static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);   // Emerald
        private static readonly Color AccentOrange = Color.FromArgb(245, 158, 11); // Amber
        private static readonly Color AccentRed = Color.FromArgb(239, 68, 68);     // Rose

        // Navegacao
        private Panel contentHost;
        private ModernNavButton[] navButtons;
        private Panel[] pages;

        // Page 0: Raio-X
        private Label kpiCpuVal, kpiCpuSub;
        private Label kpiRamVal, kpiRamSub;
        private Label kpiDiskVal, kpiDiskSub;
        private Label kpiPowerVal, kpiPowerSub;
        private Label lblModel, lblOs, lblBoot, lblGpu;
        private DataGridView dgvDisks;
        private DataGridView dgvErrors;
        private ModernButton btnRefreshXray;

        // Page 1: Inicializacao & Servicos
        private DataGridView dgvStartup;
        private DataGridView dgvServices;
        private TextBox txtServiceFilter;
        private bool filterPlaceholder = true;
        private List<StartupEntry> currentStartups = new List<StartupEntry>();
        private List<ServiceEntry> allServices = new List<ServiceEntry>();

        // Page 2: Bloqueios & Otimizacoes
        private ModernToggleRow tgHighPerf, tgBlockOneDrive, tgBlockCopilot, tgDisableEdge, tgCleanTemp, tgTrimSsd, tgFlushDns;
        private TextBox txtOptLog;
        private ModernButton btnApplyOpt;

        // Page 3: Manutencao Completa
        private ModernToggleRow tgMaintWinget, tgMaintDismHealth, tgMaintDismClean, tgMaintSfc, tgMaintTempTrim, tgMaintChkdsk;
        private ModernProgressBar pbMaint;
        private TextBox txtMaintLog;
        private ModernButton btnRunMaint;
        private Label lblMaintStatus;

        // Page 4: Temperatura e Estresse
        private Label kpiTempCpuVal, kpiTempCpuSub;
        private Label kpiTempGpuVal, kpiTempGpuSub;
        private Label kpiTempDiskVal, kpiTempDiskSub;
        private Label kpiTempPeakVal, kpiTempPeakSub;
        private ModernToggleRow tgCpuStress;
        private ModernButton btnStartTemp, btnStopTemp;
        private TextBox txtTempLog;
        private volatile bool tempTestRunning = false;
        private volatile bool cpuStressActive = false;
        private CrashSafeLogger tempLogger = null;
        private HardwareThermalMonitor tempMonitor = null;
        private double peakTempRecorded = 0;

        // Page 5: Acesso Remoto (Agente)
        private RemoteAgentServer remoteAgent = null;
        private ModernBadge badgeAgentStatus;
        private Label lblAgentIps;
        private ModernTextBox txtAgentPort, txtAgentToken;
        private TextBox txtAgentLog;
        private ModernButton btnToggleAgent;

        // Tray / Segundo Plano
        private NotifyIcon trayIcon;
        private bool startInBackground = false;
        private bool forceExit = false;

        public MainForm(bool backgroundMode = false)
        {
            startInBackground = backgroundMode;
            Text = "WinCare";
            Size = new Size(1120, 760);
            MinimumSize = new Size(980, 660);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            try { Icon = UiDraw.CreateAppIcon(); } catch { }
            ApplyWindows11Chrome();
            BuildLayout();
            SetupTrayIcon();

            if (startInBackground)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
            }

            Load += delegate { RefreshXrayAsync(); RefreshStartupAndServicesAsync(); StartRemoteAgentAuto(); AutoUpdater.CheckForUpdatesAsync(this, true); };
            Shown += delegate
            {
                if (startInBackground)
                {
                    Hide();
                }
            };
        }

        private void SetupTrayIcon()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Abrir WinCare", null, delegate
            {
                ShowInTaskbar = true;
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            });
            menu.Items.Add("Sair completamente", null, delegate
            {
                forceExit = true;
                Close();
            });

            trayIcon = new NotifyIcon
            {
                Icon = Icon,
                Text = "WinCare (Agente Remoto Ativo)",
                ContextMenuStrip = menu,
                Visible = true
            };
            trayIcon.DoubleClick += delegate
            {
                ShowInTaskbar = true;
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            };
        }

        private void ApplyWindows11Chrome()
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

        private void BuildLayout()
        {
            // Sidebar moderna
            var sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 284,
                BackColor = BgSidebar,
                Padding = new Padding(14, 20, 14, 14)
            };

            var lblLogo = new Label
            {
                Text = "WINCARE",
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                ForeColor = Accent,
                Location = new Point(20, 18),
                AutoSize = true
            };
            var lblVer = new Label
            {
                Text = "Windows 10 / 11  •  v" + AutoUpdater.CurrentVersion,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                Location = new Point(22, 52),
                AutoSize = true
            };
            sidebar.Controls.Add(lblLogo);
            sidebar.Controls.Add(lblVer);

            string[] navTitles = new string[]
            {
                "Raio-X do PC",
                "Inicializacao e Servicos",
                "Bloqueios e Otimizacoes",
                "Manutencao Completa",
                "Temperatura e Estresse",
                "Acesso Remoto"
            };
            string[] navGlyphs = new string[]
            {
                "\uE9D9", // Diagnostic / Pulse
                "\uE7E8", // Power / Startup
                "\uE72E", // Lock / Shield
                "\uE90F", // Repair / Wrench
                "\uE9CA", // Temperature / Sensor
                "\uE8AF"  // Remote / Share
            };

            navButtons = new ModernNavButton[6];
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var btn = new ModernNavButton
                {
                    Text = navTitles[i],
                    Glyph = navGlyphs[i],
                    Location = new Point(14, 96 + (i * 48)),
                    Size = new Size(256, 42)
                };
                btn.Click += delegate { SelectPage(idx); };
                navButtons[i] = btn;
                sidebar.Controls.Add(btn);
            }

            var badgeCard = new RoundedPanel
            {
                Dock = DockStyle.Bottom,
                Height = 68,
                CornerRadius = 10,
                FillColor = Color.FromArgb(26, 30, 44),
                BorderColor = BorderSubtle,
                Padding = new Padding(12, 8, 10, 8),
                Cursor = Cursors.Hand
            };
            var lblFooter = new Label
            {
                Text = "Modo Administrador (UAC)\nv" + AutoUpdater.CurrentVersion + " • Clique p/ atualizar",
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            lblFooter.Click += delegate { AutoUpdater.CheckForUpdatesAsync(this, false); };
            badgeCard.Click += delegate { AutoUpdater.CheckForUpdatesAsync(this, false); };
            badgeCard.Controls.Add(lblFooter);
            sidebar.Controls.Add(badgeCard);

            var sidebarDivider = new Panel
            {
                Dock = DockStyle.Left,
                Width = 1,
                BackColor = BorderSubtle
            };

            // Area principal
            contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgWindow,
                Padding = new Padding(24, 16, 24, 18)
            };

            pages = new Panel[6];
            for (int i = 0; i < 6; i++)
            {
                pages[i] = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = BgWindow,
                    Visible = false
                };
                contentHost.Controls.Add(pages[i]);
            }

            BuildPage0Xray(pages[0]);
            BuildPage1StartupServices(pages[1]);
            BuildPage2Optimizations(pages[2]);
            BuildPage3Maintenance(pages[3]);
            BuildPage4Temperature(pages[4]);
            BuildPage5RemoteAgent(pages[5]);

            Controls.Add(contentHost);
            Controls.Add(sidebarDivider);
            Controls.Add(sidebar);

            SelectPage(0);
        }

        private void SelectPage(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                bool active = (i == index);
                pages[i].Visible = active;
                navButtons[i].Active = active;
                navButtons[i].Invalidate();
            }
        }

        private Panel MakePageHeader(string title, string subtitle, Control rightControl)
        {
            var p = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = BgWindow };
            var lt = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Location = new Point(0, 0),
                AutoSize = true
            };
            var ls = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = TextMuted,
                Location = new Point(2, 34),
                AutoSize = true
            };
            p.Controls.Add(lt);
            p.Controls.Add(ls);
            if (rightControl != null)
            {
                rightControl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                rightControl.Location = new Point(p.Width - rightControl.Width - 2, 10);
                p.Controls.Add(rightControl);
            }
            return p;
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

        private DataGridView MakeDarkGrid()
        {
            var dgv = new DataGridView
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

            dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgGridHeader,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                SelectionBackColor = BgGridHeader,
                SelectionForeColor = TextMuted,
                Padding = new Padding(8, 0, 8, 0)
            };

            dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgGrid,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9f),
                SelectionBackColor = Color.FromArgb(42, 54, 80),
                SelectionForeColor = Color.White,
                Padding = new Padding(8, 0, 8, 0)
            };

            dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgGridAlt,
                ForeColor = TextPrimary,
                SelectionBackColor = Color.FromArgb(42, 54, 80),
                SelectionForeColor = Color.White
            };

            UiDraw.ApplyDarkScrollbars(dgv);
            return dgv;
        }

        private RoundedPanel WrapInCard(Control inner, int height, DockStyle dock)
        {
            var card = new RoundedPanel
            {
                Dock = dock,
                Height = height,
                CornerRadius = 12,
                FillColor = BgGrid,
                BorderColor = BorderSubtle,
                Padding = new Padding(8)
            };
            inner.Dock = DockStyle.Fill;
            card.Controls.Add(inner);
            return card;
        }

        private Label MakeSectionTitle(string text, Color color)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                ForeColor = color,
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(2, 12, 0, 0)
            };
        }

        private Panel MakeSpacer(int height)
        {
            return new Panel { Dock = DockStyle.Top, Height = height, BackColor = BgWindow };
        }

        // ================= PAGE 0: RAIO-X =================
        private void BuildPage0Xray(Panel page)
        {
            btnRefreshXray = MakeBtn("Atualizar Raio-X", Accent, 175, "\uE72C");
            btnRefreshXray.Click += delegate { RefreshXrayAsync(); };
            var header = MakePageHeader("Raio-X do Computador", "Visao geral de hardware, armazenamento e saude do boot", btnRefreshXray);

            // 4 KPI Cards
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = BgWindow,
                Padding = new Padding(0, 2, 0, 2)
            };
            for (int i = 0; i < 4; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            kpiGrid.Controls.Add(BuildKpiCard("PROCESSADOR", "...", "Carregando...", Accent, out kpiCpuVal, out kpiCpuSub, true), 0, 0);
            kpiGrid.Controls.Add(BuildKpiCard("MEMORIA RAM", "...", "Carregando...", AccentGreen, out kpiRamVal, out kpiRamSub, true), 1, 0);
            kpiGrid.Controls.Add(BuildKpiCard("DISCO C:", "...", "Carregando...", AccentOrange, out kpiDiskVal, out kpiDiskSub, true), 2, 0);
            kpiGrid.Controls.Add(BuildKpiCard("ENERGIA", "...", "Plano ativo", Accent, out kpiPowerVal, out kpiPowerSub, false), 3, 0);

            var spacer1 = MakeSpacer(10);

            // Card compacto de detalhes do sistema
            var infoCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 94,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(16, 10, 16, 10)
            };
            lblModel = AddCompactInfo(infoCard, "Modelo:", "Carregando...", 14, 12);
            lblOs = AddCompactInfo(infoCard, "Sistema:", "Carregando...", 14, 38);
            lblGpu = AddCompactInfo(infoCard, "Video:", "Carregando...", 14, 64);
            lblBoot = AddCompactInfo(infoCard, "Ultimo Boot:", "Carregando...", 560, 12);

            var lblDiskTitle = MakeSectionTitle("Discos e Armazenamento", Accent);

            dgvDisks = MakeDarkGrid();
            dgvDisks.Columns.Add("Drive", "Unidade");
            dgvDisks.Columns.Add("Label", "Rotulo");
            dgvDisks.Columns.Add("Format", "Formato");
            dgvDisks.Columns.Add("Free", "Livre (GB)");
            dgvDisks.Columns.Add("Total", "Total (GB)");
            dgvDisks.Columns.Add("Pct", "% Livre");
            dgvDisks.Columns.Add("Status", "Status");
            dgvDisks.Columns[0].FillWeight = 60;
            dgvDisks.Columns[1].FillWeight = 110;
            dgvDisks.Columns[2].FillWeight = 60;
            dgvDisks.Columns[3].FillWeight = 75;
            dgvDisks.Columns[4].FillWeight = 75;
            dgvDisks.Columns[5].FillWeight = 65;
            dgvDisks.Columns[6].FillWeight = 110;
            var diskCard = WrapInCard(dgvDisks, 140, DockStyle.Top);

            var lblErrTitle = MakeSectionTitle("Erros de Servico / Timeout no Boot (ultimos 7 dias)", AccentOrange);

            dgvErrors = MakeDarkGrid();
            dgvErrors.Columns.Add("Time", "Data/Hora");
            dgvErrors.Columns.Add("Id", "ID");
            dgvErrors.Columns.Add("Msg", "Descricao do Evento");
            dgvErrors.Columns[0].FillWeight = 22;
            dgvErrors.Columns[1].FillWeight = 12;
            dgvErrors.Columns[2].FillWeight = 110;
            var errCard = WrapInCard(dgvErrors, 160, DockStyle.Fill);

            page.Controls.Add(errCard);
            page.Controls.Add(lblErrTitle);
            page.Controls.Add(diskCard);
            page.Controls.Add(lblDiskTitle);
            page.Controls.Add(infoCard);
            page.Controls.Add(spacer1);
            page.Controls.Add(kpiGrid);
            page.Controls.Add(header);
        }

        private RoundedPanel BuildKpiCard(string title, string val, string sub, Color accent, out Label lblVal, out Label lblSub, bool rightMargin)
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, rightMargin ? 10 : 0, 0),
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                AccentTopColor = accent,
                Padding = new Padding(14, 10, 12, 8)
            };
            var lt = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = TextMuted,
                Location = new Point(14, 10),
                Size = new Size(card.Width - 26, 16),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            lblVal = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = accent,
                Location = new Point(13, 30),
                Size = new Size(card.Width - 24, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            lblSub = new Label
            {
                Text = sub,
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextMuted,
                Location = new Point(14, 62),
                Size = new Size(card.Width - 26, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            card.Controls.Add(lt);
            card.Controls.Add(lblVal);
            card.Controls.Add(lblSub);
            return card;
        }

        private Label AddCompactInfo(Panel parent, string key, string val, int x, int y)
        {
            var k = new Label
            {
                Text = key,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = TextMuted,
                Location = new Point(x, y),
                Size = new Size(102, 20),
                BackColor = Color.Transparent
            };
            var v = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextPrimary,
                Location = new Point(x + 104, y),
                Size = new Size(430, 20),
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            parent.Controls.Add(k);
            parent.Controls.Add(v);
            return v;
        }

        private void RefreshXrayAsync()
        {
            btnRefreshXray.Enabled = false;
            btnRefreshXray.Text = "Lendo...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                SystemSummary s = SystemHelper.CollectSummary();
                BeginInvoke((Action)delegate
                {
                    lblModel.Text = s.Model;
                    lblOs.Text = s.Os;
                    lblBoot.Text = s.LastBoot;
                    lblGpu.Text = s.Gpu;

                    int usoIdx = (s.Cpu ?? "").IndexOf("Uso:");
                    kpiCpuVal.Text = usoIdx >= 0 ? s.Cpu.Substring(usoIdx + 4).Trim() : "OK";
                    kpiCpuSub.Text = usoIdx > 0 ? s.Cpu.Substring(0, usoIdx).Trim(' ', '-') : s.Cpu;

                    string[] ramParts = (s.Ram ?? "").Split('|');
                    kpiRamVal.Text = ramParts.Length > 1 ? ramParts[1].Replace("livre", "").Trim() : "OK";
                    kpiRamSub.Text = ramParts.Length > 0 ? "Livres de " + ramParts[0].Trim() : s.Ram;

                    kpiPowerVal.Text = s.PowerPlan;
                    kpiPowerVal.Font = new Font("Segoe UI", (s.PowerPlan ?? "").Length > 12 ? 11.2f : 13.5f, FontStyle.Bold);
                    kpiPowerVal.ForeColor = (s.PowerPlan ?? "").IndexOf("Alto", StringComparison.OrdinalIgnoreCase) >= 0 ? AccentGreen : AccentOrange;
                    kpiPowerSub.Text = "Plano de energia ativo";

                    dgvDisks.Rows.Clear();
                    foreach (DiskItem d in s.Disks)
                    {
                        int r = dgvDisks.Rows.Add(
                            d.Drive, d.Label, d.Format,
                            string.Format("{0:N1}", d.FreeGb),
                            string.Format("{0:N1}", d.TotalGb),
                            string.Format("{0:N1}%", d.FreePct),
                            d.Status);
                        Color c = d.FreePct < 15.0 ? AccentRed : (d.FreePct < 25.0 ? AccentOrange : AccentGreen);
                        dgvDisks.Rows[r].Cells[6].Style.ForeColor = c;
                        dgvDisks.Rows[r].Cells[5].Style.ForeColor = c;

                        if (d.Drive.StartsWith("C", StringComparison.OrdinalIgnoreCase))
                        {
                            kpiDiskVal.Text = string.Format("{0:N1}%", d.FreePct);
                            kpiDiskVal.ForeColor = c;
                            kpiDiskSub.Text = string.Format("{0:N1} GB livres de {1:N0} GB", d.FreeGb, d.TotalGb);
                        }
                    }

                    dgvErrors.Rows.Clear();
                    if (s.BootErrors.Count == 0)
                    {
                        int r = dgvErrors.Rows.Add("-", "OK", "Nenhum erro de servico ou timeout registrado nos ultimos 7 dias.");
                        dgvErrors.Rows[r].DefaultCellStyle.ForeColor = AccentGreen;
                    }
                    else
                    {
                        foreach (EventAlert e in s.BootErrors)
                        {
                            int r = dgvErrors.Rows.Add(e.Time, e.EventId.ToString(), e.Message);
                            dgvErrors.Rows[r].DefaultCellStyle.ForeColor = e.EventId == 7009 ? AccentOrange : AccentRed;
                        }
                    }

                    btnRefreshXray.Enabled = true;
                    btnRefreshXray.Text = "Atualizar Raio-X";
                });
            });
        }

        // ================= PAGE 1: INICIALIZACAO E SERVICOS =================
        private void BuildPage1StartupServices(Panel page)
        {
            var header = MakePageHeader("Inicializacao e Servicos", "Gerencie o que sobe com o Windows e atrase servicos pesados (servicos criticos protegidos)", null);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 215,
                BackColor = BgWindow,
                SplitterWidth = 10
            };

            // Top: Startup
            var pTopBar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = BgWindow };
            var lblStart = new Label
            {
                Text = "Programas na Inicializacao",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Accent,
                Location = new Point(0, 10),
                AutoSize = true
            };
            var btnRemoveStart = MakeBtn("Remover Selecionado", AccentRed, 212, "\uE74D");
            btnRemoveStart.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRemoveStart.Location = new Point(pTopBar.Width - 214, 3);
            btnRemoveStart.Click += OnRemoveStartupClick;
            pTopBar.Controls.Add(lblStart);
            pTopBar.Controls.Add(btnRemoveStart);

            dgvStartup = MakeDarkGrid();
            dgvStartup.Columns.Add("Name", "Nome");
            dgvStartup.Columns.Add("Scope", "Escopo");
            dgvStartup.Columns.Add("Cmd", "Comando");
            dgvStartup.Columns[0].FillWeight = 35;
            dgvStartup.Columns[1].FillWeight = 25;
            dgvStartup.Columns[2].FillWeight = 100;
            var startCard = WrapInCard(dgvStartup, 160, DockStyle.Fill);

            split.Panel1.Controls.Add(startCard);
            split.Panel1.Controls.Add(pTopBar);

            // Bottom: Services
            var pBotBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = BgWindow };
            var lblSvc = new Label
            {
                Text = "Servicos:",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Accent,
                Location = new Point(0, 13),
                AutoSize = true
            };

            var searchWrap = new RoundedPanel
            {
                Location = new Point(78, 7),
                Size = new Size(270, 32),
                CornerRadius = 8,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(10, 6, 10, 4)
            };
            txtServiceFilter = new TextBox
            {
                BackColor = BgCard,
                ForeColor = TextMuted,
                Text = "Buscar servico...",
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.2f),
                Dock = DockStyle.Fill
            };
            txtServiceFilter.GotFocus += delegate
            {
                if (filterPlaceholder)
                {
                    filterPlaceholder = false;
                    txtServiceFilter.Text = "";
                    txtServiceFilter.ForeColor = TextPrimary;
                }
            };
            txtServiceFilter.LostFocus += delegate
            {
                if (string.IsNullOrWhiteSpace(txtServiceFilter.Text))
                {
                    filterPlaceholder = true;
                    txtServiceFilter.Text = "Buscar servico...";
                    txtServiceFilter.ForeColor = TextMuted;
                }
            };
            txtServiceFilter.TextChanged += delegate
            {
                if (!filterPlaceholder) PopulateServicesList(txtServiceFilter.Text);
            };
            searchWrap.Controls.Add(txtServiceFilter);

            var btnDelayed = MakeBtn("Inicio Atrasado", AccentOrange, 165, "\uE823");
            btnDelayed.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDelayed.Location = new Point(pBotBar.Width - 360, 5);
            btnDelayed.Click += delegate { ChangeSelectedService("delayed-auto"); };

            var btnDisableSvc = MakeBtn("Desativar Servico", AccentRed, 182, "\uE711");
            btnDisableSvc.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDisableSvc.Location = new Point(pBotBar.Width - 184, 5);
            btnDisableSvc.Click += delegate { ChangeSelectedService("disabled"); };

            pBotBar.Controls.Add(lblSvc);
            pBotBar.Controls.Add(searchWrap);
            pBotBar.Controls.Add(btnDelayed);
            pBotBar.Controls.Add(btnDisableSvc);

            dgvServices = MakeDarkGrid();
            dgvServices.Columns.Add("Disp", "Nome de Exibicao");
            dgvServices.Columns.Add("Name", "Servico (ID)");
            dgvServices.Columns.Add("State", "Estado");
            dgvServices.Columns.Add("Mode", "Tipo Inicio");
            dgvServices.Columns[0].FillWeight = 80;
            dgvServices.Columns[1].FillWeight = 55;
            dgvServices.Columns[2].FillWeight = 30;
            dgvServices.Columns[3].FillWeight = 30;
            var svcCard = WrapInCard(dgvServices, 220, DockStyle.Fill);

            split.Panel2.Controls.Add(svcCard);
            split.Panel2.Controls.Add(pBotBar);

            page.Controls.Add(split);
            page.Controls.Add(header);
        }

        private void RefreshStartupAndServicesAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                var startups = SystemHelper.GetStartupEntries();
                var services = SystemHelper.GetAutomaticServices();
                BeginInvoke((Action)delegate
                {
                    currentStartups = startups;
                    dgvStartup.Rows.Clear();
                    foreach (StartupEntry s in startups)
                    {
                        int r = dgvStartup.Rows.Add(s.Name, s.Scope, s.Command);
                        dgvStartup.Rows[r].Tag = s;
                    }

                    allServices = services;
                    PopulateServicesList(filterPlaceholder ? "" : txtServiceFilter.Text);
                });
            });
        }

        private void PopulateServicesList(string filter)
        {
            dgvServices.SuspendLayout();
            dgvServices.Rows.Clear();
            string q = (filter ?? "").Trim();
            foreach (ServiceEntry s in allServices)
            {
                if (!string.IsNullOrEmpty(q) &&
                    s.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    s.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                int r = dgvServices.Rows.Add(s.DisplayName, s.Name, s.Status, s.StartMode);
                dgvServices.Rows[r].Tag = s;
            }
            dgvServices.ResumeLayout();
        }

        private void OnRemoveStartupClick(object sender, EventArgs e)
        {
            if (dgvStartup.SelectedRows.Count == 0)
            {
                MessageBox.Show("Selecione um programa na lista de inicializacao.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StartupEntry entry = dgvStartup.SelectedRows[0].Tag as StartupEntry;
            if (entry == null) return;

            var res = MessageBox.Show(
                string.Format("Remover '{0}' da inicializacao do Windows?\n\n(Isso nao desinstala o programa, apenas evita que ele abra sozinho.)", entry.Name),
                "Confirmar remocao", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (res == DialogResult.Yes)
            {
                if (SystemHelper.RemoveStartupEntry(entry))
                {
                    RefreshStartupAndServicesAsync();
                    MessageBox.Show("Removido da inicializacao com sucesso!", "Concluido", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show("Nao foi possivel remover esta entrada.", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void ChangeSelectedService(string scMode)
        {
            if (dgvServices.SelectedRows.Count == 0)
            {
                MessageBox.Show("Selecione um servico na lista.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ServiceEntry svc = dgvServices.SelectedRows[0].Tag as ServiceEntry;
            if (svc == null) return;

            if (SystemHelper.IsCriticalService(svc.Name))
            {
                MessageBox.Show(
                    string.Format("O servico '{0}' ({1}) e essencial para o funcionamento do Windows e esta protegido contra alteracao.", svc.DisplayName, svc.Name),
                    "Protecao Ativa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var res = MessageBox.Show(
                string.Format("Alterar servico '{0}' ({1}) para '{2}'?", svc.DisplayName, svc.Name, scMode),
                "Confirmar alteracao", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (res == DialogResult.Yes)
            {
                string output = SystemHelper.SetServiceStartMode(svc.Name, scMode);
                MessageBox.Show(output, "Resultado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshStartupAndServicesAsync();
            }
        }

        // ================= PAGE 2: BLOQUEIOS E OTIMIZACOES =================
        private void BuildPage2Optimizations(Panel page)
        {
            var header = MakePageHeader("Bloqueios e Otimizacoes", "Ative os ajustes seguros desejados e aplique em um clique", null);

            var card = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 310,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(12, 10, 12, 10)
            };

            tgHighPerf = AddToggle(card, "Plano de Energia: Alto Desempenho", "Mantem o processador com resposta rapida em desktops", true, 0);
            tgBlockOneDrive = AddToggle(card, "Bloquear OneDrive permanentemente", "Aplica politica oficial no Registro e remove da inicializacao", true, 1);
            tgBlockCopilot = AddToggle(card, "Bloquear Copilot permanentemente", "Desativa via politica do Windows e oculta o botao da barra de tarefas", true, 2);
            tgDisableEdge = AddToggle(card, "Desativar Microsoft Edge AutoLaunch", "Impede o Edge de carregar em segundo plano no login", true, 3);
            tgCleanTemp = AddToggle(card, "Limpar arquivos temporarios", "Limpa %TEMP% e Windows\\Temp preservando o Prefetch do Windows", true, 4);
            tgTrimSsd = AddToggle(card, "Otimizar SSD C: (TRIM)", "Executa defrag C: /L para recuperar velocidade de escrita do SSD", true, 5);
            tgFlushDns = AddToggle(card, "Limpar cache DNS", "Renova o cache de resolucao de nomes de rede (ipconfig /flushdns)", true, 6);

            var bar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = BgWindow };
            btnApplyOpt = MakeBtn("Aplicar Selecionados", AccentGreen, 215, "\uE73E");
            btnApplyOpt.Location = new Point(0, 11);
            btnApplyOpt.Click += OnApplyOptimizationsClick;

            var btnRestorePt = MakeBtn("Criar Ponto de Restauracao", Accent, 275, "\uE777");
            btnRestorePt.Location = new Point(228, 11);
            btnRestorePt.Click += delegate
            {
                btnRestorePt.Enabled = false;
                AppendLog(txtOptLog, "[Seguranca] Criando Ponto de Restauracao do Windows...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string res = SystemHelper.CreateRestorePoint();
                    AppendLog(txtOptLog, "[Seguranca] " + res);
                    BeginInvoke((Action)delegate { btnRestorePt.Enabled = true; });
                });
            };

            bar.Controls.Add(btnApplyOpt);
            bar.Controls.Add(btnRestorePt);

            txtOptLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = BgGrid,
                ForeColor = Color.FromArgb(160, 240, 190),
                Font = new Font("Consolas", 9.5f),
                BorderStyle = BorderStyle.None
            };
            UiDraw.ApplyDarkScrollbars(txtOptLog);
            var logCard = WrapInCard(txtOptLog, 200, DockStyle.Fill);

            page.Controls.Add(logCard);
            page.Controls.Add(bar);
            page.Controls.Add(card);
            page.Controls.Add(header);
        }

        private ModernToggleRow AddToggle(Panel parent, string title, string sub, bool isChecked, int rowIndex)
        {
            var t = new ModernToggleRow
            {
                Title = title,
                Subtitle = sub,
                Checked = isChecked,
                AccentColor = Accent,
                Location = new Point(12, 10 + (rowIndex * 41)),
                Size = new Size(parent.Width - 28, 39),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            parent.Controls.Add(t);
            return t;
        }

        private void OnApplyOptimizationsClick(object sender, EventArgs e)
        {
            btnApplyOpt.Enabled = false;
            txtOptLog.Clear();
            AppendLog(txtOptLog, "Iniciando otimizacoes selecionadas...");

            bool doHighPerf = tgHighPerf.Checked;
            bool doOneDrive = tgBlockOneDrive.Checked;
            bool doCopilot = tgBlockCopilot.Checked;
            bool doEdge = tgDisableEdge.Checked;
            bool doTemp = tgCleanTemp.Checked;
            bool doTrim = tgTrimSsd.Checked;
            bool doDns = tgFlushDns.Checked;

            ThreadPool.QueueUserWorkItem(delegate
            {
                CrashSafeLogger logger = null;
                try
                {
                    logger = new CrashSafeLogger("otimizacoes");
                    AppendLog(txtOptLog, "[Log persistente] " + logger.FilePath, logger);

                    if (doHighPerf) AppendLog(txtOptLog, "[Energia] " + SystemHelper.SetHighPerformancePowerPlan(), logger);
                    if (doOneDrive) AppendLog(txtOptLog, "[OneDrive] " + SystemHelper.BlockOneDrive(), logger);
                    if (doCopilot) AppendLog(txtOptLog, "[Copilot] " + SystemHelper.BlockCopilot(), logger);
                    if (doEdge) AppendLog(txtOptLog, "[Edge] " + SystemHelper.DisableEdgeAutoLaunch(), logger);
                    if (doTemp) AppendLog(txtOptLog, "[Temp] " + SystemHelper.CleanTempFolders(), logger);
                    if (doTrim)
                    {
                        AppendLog(txtOptLog, "[SSD TRIM] Executando defrag C: /L ...", logger);
                        AppendLog(txtOptLog, SystemHelper.RunCommandCapture("defrag.exe", "C: /L"), logger);
                    }
                    if (doDns)
                    {
                        SystemHelper.RunCommandCapture("ipconfig.exe", "/flushdns");
                        AppendLog(txtOptLog, "[DNS] Cache DNS limpo com sucesso.", logger);
                    }

                    AppendLog(txtOptLog, "\r\n=== Concluido! Reinicie o PC se aplicou bloqueios de politica. ===", logger);
                }
                finally
                {
                    if (logger != null) logger.Dispose();
                    BeginInvoke((Action)delegate
                    {
                        btnApplyOpt.Enabled = true;
                        RefreshXrayAsync();
                        RefreshStartupAndServicesAsync();
                    });
                }
            });
        }

        // ================= PAGE 3: MANUTENCAO COMPLETA =================
        private void BuildPage3Maintenance(Panel page)
        {
            var header = MakePageHeader("Manutencao Completa", "Rotina preventiva oficial do Windows com acompanhamento em tempo real", null);

            var card = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 270,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(12, 10, 12, 10)
            };

            tgMaintWinget = AddToggle(card, "[1] Atualizar aplicativos conhecidos (Winget)", "Desmarcado por seguranca — feche navegadores e editores antes de executar", false, 0);
            tgMaintDismHealth = AddToggle(card, "[2] Reparar imagem do Windows (DISM /RestoreHealth)", "Corrige arquivos corrompidos da imagem base do sistema", true, 1);
            tgMaintDismClean = AddToggle(card, "[3] Limpar sobras do Windows Update (DISM /StartComponentCleanup)", "Remove componentes antigos de atualizacoes e libera espaco no SSD", true, 2);
            tgMaintSfc = AddToggle(card, "[4] Verificar integridade do sistema (SFC /scannow)", "Escaneia e restaura arquivos protegidos do Windows", true, 3);
            tgMaintTempTrim = AddToggle(card, "[5] Limpar Temp + Otimizar SSD (TRIM) + Limpar DNS", "Limpeza segura preservando o Prefetch + TRIM no disco C:", true, 4);
            tgMaintChkdsk = AddToggle(card, "[6] Verificacao rapida de disco online (CHKDSK C: /scan)", "Verifica erros no sistema de arquivos sem precisar reiniciar", true, 5);

            var bar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = BgWindow };
            btnRunMaint = MakeBtn("Iniciar Manutencao Completa", Accent, 290, "\uE768");
            btnRunMaint.Location = new Point(0, 11);
            btnRunMaint.Click += OnRunMaintenanceClick;

            pbMaint = new ModernProgressBar
            {
                Location = new Point(308, 23),
                Size = new Size(280, 12)
            };

            lblMaintStatus = new Label
            {
                Text = "Pronto para iniciar.",
                ForeColor = TextMuted,
                Location = new Point(604, 20),
                AutoSize = true
            };

            bar.Controls.Add(btnRunMaint);
            bar.Controls.Add(pbMaint);
            bar.Controls.Add(lblMaintStatus);

            txtMaintLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = BgGrid,
                ForeColor = Color.FromArgb(220, 226, 240),
                Font = new Font("Consolas", 9.2f),
                BorderStyle = BorderStyle.None
            };
            UiDraw.ApplyDarkScrollbars(txtMaintLog);
            var logCard = WrapInCard(txtMaintLog, 200, DockStyle.Fill);

            page.Controls.Add(logCard);
            page.Controls.Add(bar);
            page.Controls.Add(card);
            page.Controls.Add(header);
        }

        private void OnRunMaintenanceClick(object sender, EventArgs e)
        {
            if (tgMaintWinget.Checked)
            {
                List<string> running = SystemHelper.DetectRunningSensitiveApps();
                if (running.Count > 0)
                {
                    var warn = MessageBox.Show(
                        "Os seguintes aplicativos estao abertos agora:\n\n- " + string.Join("\n- ", running.ToArray()) +
                        "\n\nAtualizar via Winget com eles abertos pode corromper ou fechar o programa durante o uso.\n\nDeseja continuar mesmo assim?",
                        "Aviso de Seguranca (Winget)", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (warn != DialogResult.Yes) return;
                }
            }

            CrashSafeLogger logger = null;
            try { logger = new CrashSafeLogger("manutencao"); } catch { }

            var steps = new List<KeyValuePair<string, Func<int>>>();

            if (tgMaintWinget.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Atualizando aplicativos (Winget)...", delegate {
                    return SystemHelper.RunCommandStreaming("winget.exe", "upgrade --all --silent --disable-interactivity --accept-package-agreements --accept-source-agreements", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                }));

            if (tgMaintDismHealth.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Reparando imagem do Windows (DISM)...", delegate {
                    return SystemHelper.RunCommandStreaming("dism.exe", "/online /cleanup-image /restorehealth", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                }));

            if (tgMaintDismClean.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Limpando sobras do Windows Update...", delegate {
                    int code = SystemHelper.RunCommandStreaming("dism.exe", "/online /cleanup-image /startcomponentcleanup", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                    if (code != 0)
                        AppendLog(txtMaintLog, "[AVISO] Se apareceu erro 0x800f0806, reinicie o Windows para concluir atualizacoes pendentes e rode esta etapa novamente.", logger);
                    return code;
                }));

            if (tgMaintSfc.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Verificando arquivos do sistema (SFC)...", delegate {
                    return SystemHelper.RunCommandStreaming("sfc.exe", "/scannow", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                }));

            if (tgMaintTempTrim.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Limpando Temp, TRIM no SSD e DNS...", delegate {
                    AppendLog(txtMaintLog, SystemHelper.CleanTempFolders(), logger);
                    int code = SystemHelper.RunCommandStreaming("defrag.exe", "C: /L", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                    SystemHelper.RunCommandCapture("ipconfig.exe", "/flushdns");
                    AppendLog(txtMaintLog, "Cache DNS limpo.", logger);
                    return code;
                }));

            if (tgMaintChkdsk.Checked)
                steps.Add(new KeyValuePair<string, Func<int>>("Verificando integridade do disco (CHKDSK /scan)...", delegate {
                    return SystemHelper.RunCommandStreaming("chkdsk.exe", "C: /scan", delegate(string line) { AppendLog(txtMaintLog, line, logger); });
                }));

            if (steps.Count == 0)
            {
                if (logger != null) logger.Dispose();
                MessageBox.Show("Ative pelo menos uma etapa.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnRunMaint.Enabled = false;
            txtMaintLog.Clear();
            if (logger != null)
                AppendLog(txtMaintLog, "[Log salvo em tempo real no disco]: " + logger.FilePath, logger);
            pbMaint.Maximum = steps.Count;
            pbMaint.Value = 0;

            ThreadPool.QueueUserWorkItem(delegate
            {
                int done = 0;
                int warnings = 0;
                try
                {
                    foreach (var step in steps)
                    {
                        string title = step.Key;
                        BeginInvoke((Action)delegate { lblMaintStatus.Text = title; });
                        AppendLog(txtMaintLog, "\r\n>>> " + title, logger);
                        int exitCode = step.Value();
                        AppendLog(txtMaintLog, string.Format("<<< Fim da etapa (codigo de saida: {0})", exitCode), logger);
                        if (exitCode != 0) warnings++;
                        done++;
                        int progress = done;
                        BeginInvoke((Action)delegate { pbMaint.Value = progress; });
                    }

                    AppendLog(txtMaintLog, "\r\n====================================================", logger);
                    if (warnings == 0)
                        AppendLog(txtMaintLog, "  MANUTENCAO CONCLUIDA COM SUCESSO!", logger);
                    else
                        AppendLog(txtMaintLog, string.Format("  MANUTENCAO CONCLUIDA COM {0} AVISO(S). Verifique o log acima.", warnings), logger);
                    AppendLog(txtMaintLog, "====================================================", logger);
                }
                finally
                {
                    if (logger != null) logger.Dispose();
                    BeginInvoke((Action)delegate
                    {
                        lblMaintStatus.Text = warnings == 0 ? "Manutencao concluida!" : "Concluida com avisos.";
                        btnRunMaint.Enabled = true;
                        RefreshXrayAsync();
                    });
                }
            });
        }

        // ================= PAGE 4: TEMPERATURA E ESTRESSE =================
        private void BuildPage4Temperature(Panel page)
        {
            var header = MakePageHeader("Temperatura e Estresse", "Monitore sensores em tempo real com gravacao imediata em disco (a prova de desligamento)", null);

            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = BgWindow,
                Padding = new Padding(0, 2, 0, 2)
            };
            for (int i = 0; i < 4; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            kpiGrid.Controls.Add(BuildKpiCard("CPU PACKAGE", "--", "Aguardando teste...", Accent, out kpiTempCpuVal, out kpiTempCpuSub, true), 0, 0);
            kpiGrid.Controls.Add(BuildKpiCard("GPU", "--", "Aguardando teste...", AccentGreen, out kpiTempGpuVal, out kpiTempGpuSub, true), 1, 0);
            kpiGrid.Controls.Add(BuildKpiCard("DISCO (SSD/HD)", "--", "Sensor SMART/WMI", AccentOrange, out kpiTempDiskVal, out kpiTempDiskSub, true), 2, 0);
            kpiGrid.Controls.Add(BuildKpiCard("PICO REGISTRADO", "--", "Status termico", Accent, out kpiTempPeakVal, out kpiTempPeakSub, false), 3, 0);

            var spacer1 = MakeSpacer(10);

            var optCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 62,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(12, 10, 12, 10)
            };
            tgCpuStress = AddToggle(optCard, "Ativar Estresse de CPU (100% de carga)", "Aquece o processador para testar cooler e estabilidade; desmarque para apenas monitorar", false, 0);

            var bar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = BgWindow };
            btnStartTemp = MakeBtn("Iniciar Teste + Log", AccentGreen, 205, "\uE768");
            btnStartTemp.Location = new Point(0, 11);
            btnStartTemp.Click += OnStartTempTestClick;

            btnStopTemp = MakeBtn("Parar Teste", AccentRed, 150, "\uE71A");
            btnStopTemp.Location = new Point(214, 11);
            btnStopTemp.Enabled = false;
            btnStopTemp.Click += delegate { StopTempTest(); };

            bar.Controls.Add(btnStartTemp);
            bar.Controls.Add(btnStopTemp);

            txtTempLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = BgGrid,
                ForeColor = Color.FromArgb(220, 226, 240),
                Font = new Font("Consolas", 9.2f),
                BorderStyle = BorderStyle.None
            };
            UiDraw.ApplyDarkScrollbars(txtTempLog);
            var logCard = WrapInCard(txtTempLog, 200, DockStyle.Fill);

            page.Controls.Add(logCard);
            page.Controls.Add(bar);
            page.Controls.Add(optCard);
            page.Controls.Add(spacer1);
            page.Controls.Add(kpiGrid);
            page.Controls.Add(header);
        }

        private void OnStartTempTestClick(object sender, EventArgs e)
        {
            if (tempTestRunning) return;
            tempTestRunning = true;
            cpuStressActive = tgCpuStress.Checked;
            peakTempRecorded = 0;

            btnStartTemp.Enabled = false;
            btnStopTemp.Enabled = true;
            txtTempLog.Clear();

            try { tempLogger = new CrashSafeLogger("temperatura"); } catch { tempLogger = null; }

            string mode = cpuStressActive ? "ESTRESSE DE CPU (100%) + MONITORAMENTO" : "MONITORAMENTO PASSIVO";
            if (tempLogger != null)
                AppendLog(txtTempLog, "[Log salvo em tempo real no disco]: " + tempLogger.FilePath, tempLogger);
            AppendLog(txtTempLog, "=== Iniciando teste de temperatura: " + mode + " ===", tempLogger);

            if (cpuStressActive)
            {
                int threads = Math.Max(1, Environment.ProcessorCount);
                AppendLog(txtTempLog, string.Format("Disparando {0} threads de carga na CPU...", threads), tempLogger);
                for (int i = 0; i < threads; i++)
                {
                    var t = new Thread((ThreadStart)delegate
                    {
                        double x = 1.0001;
                        while (tempTestRunning && cpuStressActive)
                        {
                            x = Math.Sqrt(x * 1.000001 + 0.5);
                            if (x > 1e10) x = 1.0001;
                        }
                    });
                    t.IsBackground = true;
                    t.Priority = ThreadPriority.BelowNormal;
                    t.Start();
                }
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                tempMonitor = new HardwareThermalMonitor();
                try
                {
                    while (tempTestRunning)
                    {
                        ThermalSnapshot s = tempMonitor.ReadSnapshot();

                        double curMax = 0;
                        if (s.CpuTempC.HasValue && s.CpuTempC.Value > curMax) curMax = s.CpuTempC.Value;
                        if (s.GpuTempC.HasValue && s.GpuTempC.Value > curMax) curMax = s.GpuTempC.Value;
                        if (s.DiskTempC.HasValue && s.DiskTempC.Value > curMax) curMax = s.DiskTempC.Value;
                        foreach (var kv in s.CpuCoreTemps)
                            if (kv.Value > curMax) curMax = kv.Value;
                        if (curMax > peakTempRecorded) peakTempRecorded = curMax;

                        string coresStr = "";
                        if (s.CpuCoreTemps.Count > 0)
                        {
                            var parts = new List<string>();
                            foreach (var kv in s.CpuCoreTemps)
                            {
                                string shortName = kv.Key.Replace("CPU ", "").Replace("Core #", "C").Replace(" ", "");
                                parts.Add(string.Format("{0}:{1:N0}C", shortName, kv.Value));
                            }
                            coresStr = " | Cores[" + string.Join(" ", parts.ToArray()) + "]";
                        }

                        string line = string.Format(
                            "CPU Pkg: {0} (Uso: {1}%, Clock: {2} MHz){3} | GPU: {4} | Disco: {5}",
                            s.CpuTempC.HasValue ? string.Format("{0:N1} C", s.CpuTempC.Value) : "N/D",
                            s.CpuLoadPct,
                            s.CpuClockMhz,
                            coresStr,
                            s.GpuTempC.HasValue ? string.Format("{0:N0} C", s.GpuTempC.Value) : "N/D",
                            s.DiskTempC.HasValue ? string.Format("{0:N0} C", s.DiskTempC.Value) : "N/D");

                        AppendLog(txtTempLog, line, tempLogger);

                        try
                        {
                            BeginInvoke((Action)delegate
                            {
                                kpiTempCpuVal.Text = s.CpuTempC.HasValue ? string.Format("{0:N1} °C", s.CpuTempC.Value) : "N/D";
                                kpiTempCpuVal.ForeColor = GetTempColor(s.CpuTempC);
                                kpiTempCpuSub.Text = string.Format("Uso: {0}% | {1} MHz ({2} sensores)", s.CpuLoadPct, s.CpuClockMhz, s.CpuCoreTemps.Count);

                                kpiTempGpuVal.Text = s.GpuTempC.HasValue ? string.Format("{0:N0} °C", s.GpuTempC.Value) : "N/D";
                                kpiTempGpuVal.ForeColor = GetTempColor(s.GpuTempC);
                                kpiTempGpuSub.Text = string.IsNullOrEmpty(s.GpuInfo) ? "Sensor GPU indisponivel" : s.GpuInfo;

                                kpiTempDiskVal.Text = s.DiskTempC.HasValue ? string.Format("{0:N0} °C", s.DiskTempC.Value) : "N/D";
                                kpiTempDiskVal.ForeColor = s.DiskTempC.HasValue ? (s.DiskTempC.Value >= 60 ? AccentRed : (s.DiskTempC.Value >= 50 ? AccentOrange : AccentGreen)) : TextMuted;
                                kpiTempDiskSub.Text = "Temperatura SSD/HD";

                                if (peakTempRecorded > 0)
                                {
                                    kpiTempPeakVal.Text = string.Format("{0:N1} °C", peakTempRecorded);
                                    kpiTempPeakVal.ForeColor = GetTempColor(peakTempRecorded);
                                    kpiTempPeakSub.Text = peakTempRecorded >= 90 ? "CRITICO (>=90 C)" : (peakTempRecorded >= 80 ? "ATENCAO (>=80 C)" : "Normal");
                                }
                            });
                        }
                        catch { }

                        for (int w = 0; w < 20 && tempTestRunning; w++)
                            Thread.Sleep(100);
                    }
                }
                finally
                {
                    if (tempMonitor != null) { tempMonitor.Dispose(); tempMonitor = null; }
                }
            });
        }

        private Color GetTempColor(double? temp)
        {
            if (!temp.HasValue) return TextMuted;
            if (temp.Value >= 90.0) return AccentRed;
            if (temp.Value >= 80.0) return AccentOrange;
            return AccentGreen;
        }

        private void StopTempTest()
        {
            if (!tempTestRunning) return;
            tempTestRunning = false;
            cpuStressActive = false;
            AppendLog(txtTempLog, "=== Teste de temperatura encerrado pelo usuario. ===", tempLogger);
            if (tempLogger != null)
            {
                tempLogger.Dispose();
                tempLogger = null;
            }
            btnStartTemp.Enabled = true;
            btnStopTemp.Enabled = false;
        }

        // ================= PAGE 5: ACESSO REMOTO (AGENTE) =================
        private void BuildPage5RemoteAgent(Panel page)
        {
            var header = MakePageHeader("Acesso Remoto (Versao Usuario)", "Aceita automaticamente conexoes do Otimizador Suporte via VPN (Tailscale / WireGuard)", null);

            int cfgPort;
            string cfgToken;
            RemoteConfig.Load(out cfgPort, out cfgToken);

            var statusCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 188,
                CornerRadius = 12,
                FillColor = BgCard,
                BorderColor = BorderSubtle,
                Padding = new Padding(16, 12, 16, 12)
            };

            badgeAgentStatus = new ModernBadge
            {
                Text = "● INICIANDO AGENTE...",
                FillColor = Color.FromArgb(48, 36, 18),
                BorderColor = AccentOrange,
                ForeColor = AccentOrange,
                Location = new Point(16, 12),
                Size = new Size(380, 28)
            };

            lblAgentIps = new Label
            {
                Text = "IPs desta maquina: carregando...",
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextPrimary,
                Location = new Point(16, 46),
                Size = new Size(760, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };

            var lblPort = new Label { Text = "Porta TCP", Font = new Font("Segoe UI", 8.2f), ForeColor = TextMuted, Location = new Point(16, 72), AutoSize = true, BackColor = Color.Transparent };
            txtAgentPort = new ModernTextBox
            {
                Text = cfgPort.ToString(),
                Location = new Point(16, 91),
                Size = new Size(105, 32)
            };

            var lblTok = new Label { Text = "Token de Seguranca", Font = new Font("Segoe UI", 8.2f), ForeColor = TextMuted, Location = new Point(138, 72), AutoSize = true, BackColor = Color.Transparent };
            txtAgentToken = new ModernTextBox
            {
                Text = cfgToken,
                Location = new Point(138, 91),
                Size = new Size(260, 32)
            };

            var btnCopyToken = MakeBtn("Copiar Token", Color.FromArgb(50, 58, 82), 165, "\uE8C8");
            btnCopyToken.Location = new Point(408, 89);
            btnCopyToken.Size = new Size(165, 34);
            btnCopyToken.Click += delegate
            {
                try
                {
                    Clipboard.SetText(txtAgentToken.Text);
                    btnCopyToken.Text = "Copiado!";
                    var t = new System.Windows.Forms.Timer { Interval = 1600 };
                    t.Tick += delegate { btnCopyToken.Text = "Copiar Token"; t.Stop(); t.Dispose(); };
                    t.Start();
                }
                catch { }
            };

            var btnCopyPair = MakeBtn("QR Code Celular", Color.FromArgb(99, 102, 241), 185, "\uED14");
            btnCopyPair.Location = new Point(583, 89);
            btnCopyPair.Size = new Size(185, 34);
            btnCopyPair.Click += delegate
            {
                try
                {
                    string ip = "";
                    foreach (string item in RemoteAgentServer.GetLocalAndVpnIps())
                    {
                        if (item.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0 || item.StartsWith("100."))
                        {
                            ip = item.Split(' ')[0];
                            break;
                        }
                    }
                    if (string.IsNullOrEmpty(ip))
                    {
                        var all = RemoteAgentServer.GetLocalAndVpnIps();
                        if (all.Count > 0) ip = all[0].Split(' ')[0];
                    }
                    int p;
                    if (!int.TryParse(txtAgentPort.Text.Trim(), out p)) p = RemoteProtocol.DefaultPort;
                    string json = string.Format(
                        "{{\"name\":\"{0}\",\"group\":\"Geral\",\"host\":\"{1}\",\"port\":{2},\"token\":\"{3}\"}}",
                        Environment.MachineName.Replace("\"", ""), ip, p, txtAgentToken.Text.Trim().Replace("\"", ""));
                    QrHelper.ShowQrDialog(this, "Parear com WinCare Mobile", "Escaneie este QR Code no app WinCare Suporte (Celular)", json);
                }
                catch { }
            };

            btnToggleAgent = MakeBtn("Reiniciar / Aplicar", Accent, 198, "\uE72C");
            btnToggleAgent.Location = new Point(16, 136);
            btnToggleAgent.Click += delegate { RestartRemoteAgentFromUi(); };

            var btnAllowFw = MakeBtn("Liberar Firewall", AccentGreen, 180, "\uEA18");
            btnAllowFw.Location = new Point(226, 136);
            btnAllowFw.Click += delegate
            {
                int p;
                if (!int.TryParse(txtAgentPort.Text.Trim(), out p)) p = RemoteProtocol.DefaultPort;
                string res = SystemHelper.RunCommandCapture("netsh",
                    string.Format("advfirewall firewall add rule name=\"WinCare_Remoto\" dir=in action=allow protocol=TCP localport={0}", p));
                AppendLog(txtAgentLog, "[Firewall] " + (string.IsNullOrWhiteSpace(res) ? "Regra adicionada." : res));
            };

            statusCard.Controls.Add(badgeAgentStatus);
            statusCard.Controls.Add(lblAgentIps);
            statusCard.Controls.Add(lblPort);
            statusCard.Controls.Add(txtAgentPort);
            statusCard.Controls.Add(lblTok);
            statusCard.Controls.Add(txtAgentToken);
            statusCard.Controls.Add(btnCopyToken);
            statusCard.Controls.Add(btnCopyPair);
            statusCard.Controls.Add(btnToggleAgent);
            statusCard.Controls.Add(btnAllowFw);

            var spacer = MakeSpacer(10);

            txtAgentLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = BgGrid,
                ForeColor = Color.FromArgb(180, 230, 255),
                Font = new Font("Consolas", 9.2f),
                BorderStyle = BorderStyle.None
            };
            UiDraw.ApplyDarkScrollbars(txtAgentLog);
            var logCard = WrapInCard(txtAgentLog, 200, DockStyle.Fill);

            page.Controls.Add(logCard);
            page.Controls.Add(spacer);
            page.Controls.Add(statusCard);
            page.Controls.Add(header);
        }

        private bool IsWinCareServiceRunning()
        {
            try
            {
                using (var sc = new System.ServiceProcess.ServiceController("WinCareService"))
                {
                    return sc.Status == System.ServiceProcess.ServiceControllerStatus.Running;
                }
            }
            catch { return false; }
        }

        private void StartRemoteAgentAuto()
        {
            int port;
            string token;
            RemoteConfig.Load(out port, out token);

            var ips = RemoteAgentServer.GetLocalAndVpnIps();
            lblAgentIps.Text = "IPs desta maquina: " + (ips.Count > 0 ? string.Join("  |  ", ips.ToArray()) : "Nenhum IP encontrado");

            if (IsWinCareServiceRunning())
            {
                SetAgentBadge(true, port, true);
                AppendLog(txtAgentLog, string.Format("[Servico SYSTEM] WinCareService ativo na porta {0} (suporte a Tela de Bloqueio e UAC).", port));
                return;
            }

            remoteAgent = new RemoteAgentServer();
            remoteAgent.OnLog = delegate(string msg) { AppendLog(txtAgentLog, msg); };

            if (remoteAgent.Start(port, token))
            {
                SetAgentBadge(true, port, false);
            }
            else
            {
                SetAgentBadge(false, port, false);
            }
        }

        private void SetAgentBadge(bool online, int port, bool viaService)
        {
            if (online)
            {
                badgeAgentStatus.Text = viaService
                    ? string.Format("● ONLINE (SYSTEM) • PORTA {0}", port)
                    : string.Format("● ONLINE • PORTA {0} (ACEITE AUTO)", port);
                badgeAgentStatus.FillColor = Color.FromArgb(20, 48, 38);
                badgeAgentStatus.BorderColor = AccentGreen;
                badgeAgentStatus.ForeColor = Color.FromArgb(74, 222, 128);
            }
            else
            {
                badgeAgentStatus.Text = string.Format("● ERRO AO ABRIR PORTA {0}", port);
                badgeAgentStatus.FillColor = Color.FromArgb(55, 22, 26);
                badgeAgentStatus.BorderColor = AccentRed;
                badgeAgentStatus.ForeColor = Color.FromArgb(248, 113, 113);
            }
            badgeAgentStatus.Invalidate();
        }

        private void RestartRemoteAgentFromUi()
        {
            int port;
            if (!int.TryParse(txtAgentPort.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show("Porta invalida.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string token = txtAgentToken.Text.Trim();
            if (string.IsNullOrEmpty(token))
            {
                token = RemoteProtocol.GenerateSecureToken(16);
                txtAgentToken.Text = token;
            }

            RemoteConfig.Save(port, token);

            if (IsWinCareServiceRunning())
            {
                AppendLog(txtAgentLog, "[Servico SYSTEM] Reiniciando WinCareService com as novas configuracoes...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SystemHelper.RunCommandCapture("net.exe", "stop WinCareService");
                    SystemHelper.RunCommandCapture("net.exe", "start WinCareService");
                    BeginInvoke((Action)delegate
                    {
                        SetAgentBadge(IsWinCareServiceRunning(), port, true);
                        AppendLog(txtAgentLog, "[Servico SYSTEM] WinCareService reiniciado na porta " + port + ".");
                    });
                });
                return;
            }

            if (remoteAgent == null)
            {
                remoteAgent = new RemoteAgentServer();
                remoteAgent.OnLog = delegate(string msg) { AppendLog(txtAgentLog, msg); };
            }

            if (remoteAgent.Start(port, token))
            {
                SetAgentBadge(true, port, false);
            }
            else
            {
                SetAgentBadge(false, port, false);
            }
        }

        private void ConfigureAutoStartAndTailscale()
        {
            AppendLog(txtAgentLog, "[Auto-Inicio] Configurando OtimizadorWindows em segundo plano e Tailscale...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                // 1. Tarefa agendada via PowerShell (funciona com conta Microsoft/PIN sem erro de Acesso negado)
                string exePath = Application.ExecutablePath.Replace("'", "''");
                string psCmd = string.Format(
                    "-NoProfile -Command \"$a = New-ScheduledTaskAction -Execute '{0}' -Argument '--background'; " +
                    "$t = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME; " +
                    "$p = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest; " +
                    "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Seconds 0); " +
                    "Register-ScheduledTask -TaskName 'OtimizadorWindows_Agente' -Action $a -Trigger $t -Principal $p -Settings $s -Force | Out-Null; " +
                    "Write-Output 'Tarefa OtimizadorWindows_Agente criada com sucesso.'\"",
                    exePath);
                string schRes = SystemHelper.RunCommandCapture("powershell.exe", psCmd);
                AppendLog(txtAgentLog, "[Agendador] " + (string.IsNullOrWhiteSpace(schRes) ? "Tarefa criada com sucesso." : schRes));

                // 2. Servico Tailscale em modo automatico + Unattended (conecta sem abrir janela)
                string scRes = SystemHelper.RunCommandCapture("sc.exe", "config Tailscale start= auto");
                AppendLog(txtAgentLog, "[Tailscale Servico] " + scRes);
                SystemHelper.RunCommandCapture("sc.exe", "start Tailscale");

                string tsExe = @"C:\Program Files\Tailscale\tailscale.exe";
                if (!System.IO.File.Exists(tsExe)) tsExe = "tailscale.exe";
                string tsRes = SystemHelper.RunCommandCapture(tsExe, "set --unattended");
                AppendLog(txtAgentLog, "[Tailscale Unattended] " + (string.IsNullOrWhiteSpace(tsRes) ? "Modo segundo plano (unattended) ativado!" : tsRes));

                AppendLog(txtAgentLog, "=== Pronto! Ao reiniciar o PC, o Tailscale e o Agente Remoto vao subir sozinhos em segundo plano. ===");
            });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                ShowInTaskbar = false;
                Hide();
                return;
            }
            StopTempTest();
            if (remoteAgent != null) { remoteAgent.Dispose(); remoteAgent = null; }
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); trayIcon = null; }
            base.OnFormClosing(e);
        }

        private void AppendLog(TextBox box, string text, CrashSafeLogger logger = null)
        {
            if (logger != null) logger.WriteLine(text);
            if (box.InvokeRequired)
            {
                box.BeginInvoke((Action)delegate { AppendLog(box, text, null); });
                return;
            }
            box.AppendText(text + "\r\n");
        }
    }
}
