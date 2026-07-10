using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PubgOptimizer
{
    public sealed class MainForm : Form
    {
        private static readonly Color Background = Color.FromArgb(18, 20, 24);
        private static readonly Color Surface = Color.FromArgb(28, 31, 37);
        private static readonly Color SurfaceLight = Color.FromArgb(38, 42, 49);
        private static readonly Color TextPrimary = Color.FromArgb(242, 244, 247);
        private static readonly Color TextSecondary = Color.FromArgb(164, 171, 184);
        private static readonly Color Accent = Color.FromArgb(242, 173, 45);
        private static readonly Color Success = Color.FromArgb(67, 196, 122);
        private static readonly Color Danger = Color.FromArgb(235, 92, 92);

        private readonly AppConfig config;
        private readonly AppLogger logger;
        private readonly bool autoRun;
        private ComboBox resolutionCombo;
        private ComboBox profileCombo;
        private CheckBox closeBackgroundCheck;
        private CheckBox sysMainCheck;
        private CheckBox windowsUpdateCheck;
        private CheckBox powerPlanCheck;
        private CheckBox priorityCheck;
        private CheckBox aggressiveProcessesCheck;
        private CheckBox trayCheck;
        private Button startButton;
        private Button cancelButton;
        private Label statusLabel;
        private Label warningLabel;
        private RichTextBox logBox;
        private NotifyIcon trayIcon;
        private CancellationTokenSource cancellation;
        private bool running;
        private bool closeRequested;
        private bool syncingControls;
        private IList<DisplayMode> modes;

        public MainForm(AppConfig config, AppLogger logger, bool autoRun)
        {
            this.config = config;
            this.logger = logger;
            this.autoRun = autoRun;
            logger.Write("Inicializando interface.");
            InitializeWindow();
            logger.Write("Janela base criada.");
            BuildInterface();
            logger.Write("Controles da interface criados.");
            LoadDisplayModes();
            logger.Write("Modos de vídeo carregados na interface.");
            SyncConfigToControls();
            ConfigureTray();
            logger.Write("Interface pronta.");
            logger.MessageWritten += OnLogMessage;
            FormClosing += OnFormClosing;
            Resize += OnResize;
            Shown += OnShown;
        }

        private void InitializeWindow()
        {
            Text = "PUBG Optimizer";
            ClientSize = new Size(860, 810);
            MinimumSize = new Size(876, 849);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Background;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9F);
            Icon = SystemIcons.Application;
        }

        private void BuildInterface()
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = Color.FromArgb(22, 24, 29), Padding = new Padding(28, 20, 28, 12) };
            Label title = new Label { Text = "PUBG  OPTIMIZER", ForeColor = Accent, Font = new Font("Segoe UI Semibold", 20F, FontStyle.Bold), AutoSize = true, Location = new Point(27, 18) };
            Label subtitle = new Label { Text = "Otimizações temporárias. Restauração automática.", ForeColor = TextSecondary, Font = new Font("Segoe UI", 10F), AutoSize = true, Location = new Point(30, 61) };
            statusLabel = new Label { Text = "●  Pronto", ForeColor = Success, Font = new Font("Segoe UI Semibold", 10F), AutoSize = false, TextAlign = ContentAlignment.MiddleRight, Location = new Point(540, 31), Size = new Size(285, 32) };
            header.Controls.AddRange(new Control[] { title, subtitle, statusLabel });
            Controls.Add(header);

            Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 88, BackColor = Color.FromArgb(22, 24, 29), Padding = new Padding(28, 18, 28, 18) };
            cancelButton = CreateButton("Cancelar sessão", SurfaceLight, TextPrimary);
            cancelButton.Enabled = false;
            cancelButton.Location = new Point(28, 20);
            cancelButton.Size = new Size(190, 46);
            cancelButton.Click += delegate { if (cancellation != null) cancellation.Cancel(); };
            startButton = CreateButton("OTIMIZAR E JOGAR", Accent, Color.FromArgb(24, 25, 28));
            startButton.Location = new Point(584, 20);
            startButton.Size = new Size(240, 46);
            startButton.Click += async delegate { await StartSessionAsync(); };
            footer.Controls.AddRange(new Control[] { cancelButton, startButton });
            Controls.Add(footer);

            Panel body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(28, 22, 28, 20) };
            Controls.Add(body);
            body.BringToFront();

            GroupBox videoGroup = CreateGroup("VÍDEO", "Resolução temporária do monitor principal");
            videoGroup.Location = new Point(28, 18);
            videoGroup.Size = new Size(392, 140);
            Label resolutionLabel = CreateSmallLabel("RESOLUÇÃO E FREQUÊNCIA", 20, 55, 280);
            resolutionCombo = CreateCombo();
            resolutionCombo.Location = new Point(20, 82);
            resolutionCombo.Size = new Size(350, 30);
            videoGroup.Controls.AddRange(new Control[] { resolutionLabel, resolutionCombo });
            body.Controls.Add(videoGroup);

            GroupBox profileGroup = CreateGroup("PERFIL", "Escolha a intensidade das otimizações");
            profileGroup.Location = new Point(440, 18);
            profileGroup.Size = new Size(392, 140);
            Label profileLabel = CreateSmallLabel("PERFIL DE DESEMPENHO", 20, 55, 250);
            profileCombo = CreateCombo();
            profileCombo.Location = new Point(20, 82);
            profileCombo.Size = new Size(350, 30);
            profileCombo.Items.AddRange(new object[] { "Seguro", "Equilibrado (recomendado)", "Agressivo", "Personalizado" });
            profileCombo.SelectedIndexChanged += OnProfileChanged;
            profileGroup.Controls.AddRange(new Control[] { profileLabel, profileCombo });
            body.Controls.Add(profileGroup);

            GroupBox optionsGroup = CreateGroup("OTIMIZAÇÕES", "Todas as alterações de sistema são revertidas ao final");
            optionsGroup.Location = new Point(28, 176);
            optionsGroup.Size = new Size(804, 236);
            closeBackgroundCheck = CreateCheck("Fechar processos de fundo", "OneDrive, Game Bar, Edge, Teams e outros", 20, 54);
            sysMainCheck = CreateCheck("Pausar SysMain", "Reduz atividades de pré-carregamento durante o jogo", 20, 110);
            windowsUpdateCheck = CreateCheck("Pausar Windows Update", "Evita downloads e instalações durante a sessão", 20, 166);
            powerPlanCheck = CreateCheck("Plano Alto Desempenho", "Ativado somente enquanto o PUBG estiver aberto", 412, 54);
            priorityCheck = CreateCheck("Prioridade Alta para o PUBG", "Prioriza o processo principal do jogo", 412, 110);
            aggressiveProcessesCheck = CreateCheck("Fechar subprocessos TslGame", "Modo agressivo: pode causar instabilidade", 412, 166);
            CheckBox[] optionChecks = { closeBackgroundCheck, sysMainCheck, windowsUpdateCheck, powerPlanCheck, priorityCheck, aggressiveProcessesCheck };
            foreach (CheckBox check in optionChecks) check.CheckedChanged += OnOptionChanged;
            optionsGroup.Controls.AddRange(optionChecks.Cast<Control>().ToArray());
            body.Controls.Add(optionsGroup);

            warningLabel = new Label
            {
                Text = "⚠  O modo agressivo fecha até dois processos TslGame menores. Se houver crash ou conflito com o BattlEye, desative essa opção.",
                ForeColor = Color.FromArgb(247, 194, 79),
                BackColor = Color.FromArgb(48, 40, 24),
                Location = new Point(28, 426),
                Size = new Size(804, 46),
                Padding = new Padding(12, 8, 12, 6),
                Visible = false
            };
            body.Controls.Add(warningLabel);

            Panel toolsPanel = new Panel { Location = new Point(28, 486), Size = new Size(804, 40), BackColor = Background };
            trayCheck = new CheckBox { Text = "Minimizar para a bandeja durante o jogo", ForeColor = TextSecondary, AutoSize = true, Location = new Point(0, 10), FlatStyle = FlatStyle.Flat };
            Button openLogButton = CreateLinkButton("Abrir pasta de logs");
            openLogButton.Location = new Point(642, 4);
            openLogButton.Size = new Size(162, 30);
            openLogButton.Click += delegate { OpenLogs(); };
            toolsPanel.Controls.AddRange(new Control[] { trayCheck, openLogButton });
            body.Controls.Add(toolsPanel);

            logBox = new RichTextBox
            {
                Location = new Point(28, 536),
                Size = new Size(804, 76),
                BackColor = Color.FromArgb(13, 15, 18),
                ForeColor = Color.FromArgb(151, 160, 174),
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true,
                Font = new Font("Consolas", 8.5F),
                ScrollBars = RichTextBoxScrollBars.Vertical,
                DetectUrls = false
            };
            body.Controls.Add(logBox);
        }

        private static GroupBox CreateGroup(string title, string description)
        {
            GroupBox group = new GroupBox { Text = "  " + title + "  ", ForeColor = Accent, BackColor = Surface, Font = new Font("Segoe UI Semibold", 9F), Padding = new Padding(16) };
            Label descriptionLabel = new Label { Text = description, ForeColor = TextSecondary, Font = new Font("Segoe UI", 8.5F), Location = new Point(20, 28), Size = new Size(740, 20) };
            group.Controls.Add(descriptionLabel);
            return group;
        }

        private static Label CreateSmallLabel(string text, int x, int y, int width)
        {
            return new Label { Text = text, ForeColor = TextSecondary, Font = new Font("Segoe UI Semibold", 7.5F), Location = new Point(x, y), Size = new Size(width, 20) };
        }

        private static ComboBox CreateCombo()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = SurfaceLight, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9.5F) };
        }

        private static CheckBox CreateCheck(string title, string description, int x, int y)
        {
            CheckBox check = new CheckBox
            {
                Text = title + Environment.NewLine + description,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI Semibold", 9F),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(x, y),
                Size = new Size(365, 48),
                TextAlign = ContentAlignment.MiddleLeft,
                CheckAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(3, 0, 0, 0)
            };
            return check;
        }

        private static Button CreateButton(string text, Color backColor, Color foreColor)
        {
            return new Button { Text = text, BackColor = backColor, ForeColor = foreColor, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI Semibold", 9.5F), Cursor = Cursors.Hand };
        }

        private static Button CreateLinkButton(string text)
        {
            Button button = CreateButton(text, SurfaceLight, TextSecondary);
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private void LoadDisplayModes()
        {
            try { modes = NativeDisplay.GetAvailableModes(); }
            catch (Exception ex)
            {
                modes = new List<DisplayMode>();
                logger.Write("Falha ao listar modos do monitor: " + ex.Message);
            }

            DisplayMode configured = modes.FirstOrDefault(delegate(DisplayMode mode)
            {
                return mode.Width == config.Width && mode.Height == config.Height && mode.FrequencyHz == config.FrequencyHz;
            });
            if (configured == null)
            {
                configured = new DisplayMode(config.Width, config.Height, config.FrequencyHz);
                modes.Add(configured);
            }

            resolutionCombo.DataSource = modes.ToList();
            resolutionCombo.SelectedItem = configured;
        }

        private void SyncConfigToControls()
        {
            syncingControls = true;
            profileCombo.SelectedIndex = ProfileToIndex(config.Profile);
            closeBackgroundCheck.Checked = config.CloseBackgroundProcesses;
            sysMainCheck.Checked = config.PauseSysMain;
            windowsUpdateCheck.Checked = config.PauseWindowsUpdate;
            powerPlanCheck.Checked = config.UseHighPerformancePlan;
            priorityCheck.Checked = config.SetHighPriority;
            aggressiveProcessesCheck.Checked = config.CloseSmallTslGameProcesses;
            trayCheck.Checked = config.MinimizeToTray;
            warningLabel.Visible = aggressiveProcessesCheck.Checked;
            syncingControls = false;
        }

        private void OnProfileChanged(object sender, EventArgs e)
        {
            if (syncingControls) return;
            OptimizationProfile profile = IndexToProfile(profileCombo.SelectedIndex);
            if (profile != OptimizationProfile.Custom)
            {
                config.ApplyProfile(profile);
                SyncConfigToControls();
            }
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (syncingControls) return;
            syncingControls = true;
            profileCombo.SelectedIndex = 3;
            syncingControls = false;
            warningLabel.Visible = aggressiveProcessesCheck.Checked;
        }

        private void SaveControlsToConfig()
        {
            DisplayMode mode = resolutionCombo.SelectedItem as DisplayMode;
            if (mode == null) throw new InvalidOperationException("Selecione uma resolução válida.");
            config.Width = mode.Width;
            config.Height = mode.Height;
            config.FrequencyHz = mode.FrequencyHz;
            config.Profile = IndexToProfile(profileCombo.SelectedIndex);
            config.CloseBackgroundProcesses = closeBackgroundCheck.Checked;
            config.PauseSysMain = sysMainCheck.Checked;
            config.PauseWindowsUpdate = windowsUpdateCheck.Checked;
            config.UseHighPerformancePlan = powerPlanCheck.Checked;
            config.SetHighPriority = priorityCheck.Checked;
            config.CloseSmallTslGameProcesses = aggressiveProcessesCheck.Checked;
            config.MinimizeToTray = trayCheck.Checked;
            JsonStorage.SaveConfig(config);
        }

        private async Task StartSessionAsync()
        {
            if (running) return;
            try { SaveControlsToConfig(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Configuração inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            bool requiresAdmin = config.PauseSysMain || config.PauseWindowsUpdate;
            if (requiresAdmin && !SystemOperations.IsAdministrator())
            {
                try
                {
                    ProcessStartInfo info = new ProcessStartInfo(Application.ExecutablePath, "--run")
                    {
                        UseShellExecute = true,
                        Verb = "runas",
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                    };
                    Process.Start(info);
                    closeRequested = true;
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "A permissão de administrador não foi concedida.\n\n" + ex.Message, "PUBG Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            running = true;
            SetControlsEnabled(false);
            cancellation = new CancellationTokenSource();
            OptimizationSession session = new OptimizationSession(config, logger);
            session.StatusChanged += SetStatus;
            session.NotificationRequested += ShowTrayNotification;

            if (config.MinimizeToTray)
            {
                WindowState = FormWindowState.Minimized;
                Hide();
                trayIcon.Visible = true;
                ShowTrayNotification("PUBG Optimizer", "O otimizador continuará ativo na bandeja.");
            }

            try { await session.RunAsync(cancellation.Token); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Falha na sessão", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                running = false;
                cancellation.Dispose();
                cancellation = null;
                SetControlsEnabled(true);
                trayIcon.Visible = false;
                if (!closeRequested) { Show(); WindowState = FormWindowState.Normal; Activate(); }
                else BeginInvoke(new Action(Close));
            }
        }

        private void SetControlsEnabled(bool enabled)
        {
            resolutionCombo.Enabled = enabled;
            profileCombo.Enabled = enabled;
            closeBackgroundCheck.Enabled = enabled;
            sysMainCheck.Enabled = enabled;
            windowsUpdateCheck.Enabled = enabled;
            powerPlanCheck.Enabled = enabled;
            priorityCheck.Enabled = enabled;
            aggressiveProcessesCheck.Enabled = enabled;
            trayCheck.Enabled = enabled;
            startButton.Enabled = enabled;
            cancelButton.Enabled = !enabled;
        }

        private void ConfigureTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Abrir PUBG Optimizer", null, delegate { RestoreFromTray(); });
            menu.Items.Add("Cancelar e restaurar", null, delegate { if (cancellation != null) cancellation.Cancel(); });
            trayIcon = new NotifyIcon { Text = "PUBG Optimizer", Icon = SystemIcons.Application, ContextMenuStrip = menu, Visible = false };
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ShowTrayNotification(string title, string text)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, string>(ShowTrayNotification), title, text); return; }
            trayIcon.Visible = true;
            trayIcon.ShowBalloonTip(4000, title, text, ToolTipIcon.Info);
        }

        private void SetStatus(string status)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(SetStatus), status); return; }
            statusLabel.Text = "●  " + status;
            statusLabel.ForeColor = status.IndexOf("Pronto", StringComparison.OrdinalIgnoreCase) >= 0 ? Success : Accent;
        }

        private void OnLogMessage(string line)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(OnLogMessage), line); return; }
            logBox.AppendText(line + Environment.NewLine);
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }

        private void OpenLogs()
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.DataDirectory) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Não foi possível abrir a pasta", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void OnResize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized && running && config.MinimizeToTray)
            {
                Hide();
                trayIcon.Visible = true;
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (running)
            {
                e.Cancel = true;
                closeRequested = true;
                if (cancellation != null) cancellation.Cancel();
                SetStatus("Cancelando e restaurando...");
                return;
            }
            logger.MessageWritten -= OnLogMessage;
            trayIcon.Visible = false;
            trayIcon.Dispose();
        }

        private async void OnShown(object sender, EventArgs e)
        {
            if (autoRun) await StartSessionAsync();
        }

        private static int ProfileToIndex(OptimizationProfile profile)
        {
            if (profile == OptimizationProfile.Safe) return 0;
            if (profile == OptimizationProfile.Balanced) return 1;
            if (profile == OptimizationProfile.Aggressive) return 2;
            return 3;
        }

        private static OptimizationProfile IndexToProfile(int index)
        {
            if (index == 0) return OptimizationProfile.Safe;
            if (index == 1) return OptimizationProfile.Balanced;
            if (index == 2) return OptimizationProfile.Aggressive;
            return OptimizationProfile.Custom;
        }
    }
}
