using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DS3BotVoiceToggle
{
    public class PillSwitch : Control
    {
        private bool isChecked;
        private bool isHovered;

        public event EventHandler ToggleRequested;

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked != value)
                {
                    isChecked = value;
                    Invalidate();
                }
            }
        }

        public PillSwitch()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.Selectable,
                true);
            Size = new Size(56, 30);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                isHovered = false;
            }
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (Enabled)
            {
                isHovered = true;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            isHovered = false;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Enabled && ToggleRequested != null)
            {
                ToggleRequested(this, EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                if (ToggleRequested != null)
                {
                    ToggleRequested(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int pad = Math.Max(2, h / 10);
            int trackH = h - 2;
            int trackW = w - 2;
            int r = trackH;

            Color trackColor;
            Color knobColor;
            if (!Enabled)
            {
                trackColor = Color.FromArgb(218, 224, 232);
                knobColor = Color.FromArgb(245, 247, 250);
            }
            else if (isChecked)
            {
                trackColor = isHovered ? Color.FromArgb(20, 136, 86) : Color.FromArgb(24, 152, 96);
                knobColor = Color.White;
            }
            else
            {
                trackColor = isHovered ? Color.FromArgb(148, 163, 184) : Color.FromArgb(176, 186, 198);
                knobColor = Color.White;
            }

            using (GraphicsPath path = CreateRoundedRect(new Rectangle(1, 1, trackW, trackH), r))
            using (SolidBrush brush = new SolidBrush(trackColor))
            {
                g.FillPath(brush, path);
            }

            int knobD = trackH - pad * 2;
            int knobX = isChecked ? (1 + trackW - pad - knobD) : (1 + pad);
            int knobY = 1 + pad;

            using (SolidBrush knobBrush = new SolidBrush(knobColor))
            {
                g.FillEllipse(knobBrush, knobX, knobY, knobD, knobD);
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int diameter)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Min(diameter, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal class ModeCardWidgets
    {
        public TabPage Page;
        public TableLayoutPanel CardLayout;
        public Label Badge;
        public Label Title;
        public Label FixedHint;
        public Label Desc;
        public PillSwitch Switch;
    }

    public class MainForm : Form
    {
        private TabControl tabModes;
        private ModeCardWidgets dllWidgets;
        private ModeCardWidgets asiWidgets;

        private TextBox txtGameDir;
        private Button btnBrowse;
        private Button btnRefresh;

        private Label lblFeedback;
        private HoverActionLink lnkAboutTauPatch;
        private Button btnOpenGameDir;

        public MainForm()
        {
            InitializeUi();
            txtGameDir.Text = ToggleCore.AutoDetectGameDir();
            RefreshUiState(null, true);
            this.Shown += OnFormShown;
            this.SizeChanged += OnFormSizeChanged;
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            UpdateWrapAndTabHeight();
            txtGameDir.SelectionStart = 0;
            txtGameDir.SelectionLength = 0;
            this.ActiveControl = null;
        }

        private void OnFormSizeChanged(object sender, EventArgs e)
        {
            UpdateWrapAndTabHeight();
        }

        private void UpdateWrapAndTabHeight()
        {
            if (tabModes == null || dllWidgets == null || asiWidgets == null)
            {
                return;
            }

            int pageWidth = tabModes.DisplayRectangle.Width;
            if (pageWidth <= 100)
            {
                pageWidth = tabModes.ClientSize.Width - 8;
            }
            int availTextWidth = pageWidth - dllWidgets.Page.Padding.Horizontal - 8;
            if (availTextWidth <= 120)
            {
                return;
            }

            dllWidgets.Desc.MaximumSize = new Size(availTextWidth, 0);
            asiWidgets.Desc.MaximumSize = new Size(availTextWidth, 0);
            if (asiWidgets.FixedHint != null)
            {
                asiWidgets.FixedHint.MaximumSize = new Size(availTextWidth, 0);
            }

            dllWidgets.CardLayout.PerformLayout();
            asiWidgets.CardLayout.PerformLayout();

            int dllH = dllWidgets.CardLayout.GetPreferredSize(new Size(pageWidth - dllWidgets.Page.Padding.Horizontal, 0)).Height;
            int asiH = asiWidgets.CardLayout.GetPreferredSize(new Size(pageWidth - asiWidgets.Page.Padding.Horizontal, 0)).Height;
            int maxCardH = Math.Max(dllH, asiH);

            int chromeH = tabModes.Height - tabModes.DisplayRectangle.Height;
            if (chromeH < 24 || chromeH > 64)
            {
                chromeH = 30;
            }
            int padV = dllWidgets.Page.Padding.Vertical;
            int neededTabH = Math.Max(132, chromeH + padV + maxCardH + 6);

            if (tabModes.Height != neededTabH)
            {
                tabModes.Height = neededTabH;
            }

            dllWidgets.Page.PerformLayout();
            asiWidgets.Page.PerformLayout();
            if (tabModes.Parent != null)
            {
                tabModes.Parent.PerformLayout();
                int reqClientH = tabModes.Parent.GetPreferredSize(new Size(this.ClientSize.Width, 0)).Height + 8;
                if (this.ClientSize.Height < reqClientH)
                {
                    this.ClientSize = new Size(this.ClientSize.Width, reqClientH);
                }
            }
        }

        private ModeCardWidgets CreateModeTabPage(string tabTitle, PatchMode mode, string fixedHintText)
        {
            ModeCardWidgets w = new ModeCardWidgets();

            w.Page = new TabPage(tabTitle);
            w.Page.BackColor = Color.White;
            w.Page.Padding = new Padding(16, 14, 16, 14);
            w.Page.UseVisualStyleBackColor = false;

            bool hasFixedHint = !string.IsNullOrEmpty(fixedHintText);

            w.CardLayout = new TableLayoutPanel();
            w.CardLayout.Dock = DockStyle.Top;
            w.CardLayout.AutoSize = true;
            w.CardLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            w.CardLayout.BackColor = Color.White;
            w.CardLayout.Margin = new Padding(0);
            w.CardLayout.Padding = new Padding(0);
            w.CardLayout.ColumnCount = 2;
            w.CardLayout.RowCount = hasFixedHint ? 3 : 2;
            w.CardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            w.CardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            w.CardLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            w.CardLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (hasFixedHint)
            {
                w.CardLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            FlowLayoutPanel titleRow = new FlowLayoutPanel();
            titleRow.Dock = DockStyle.Fill;
            titleRow.AutoSize = true;
            titleRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            titleRow.FlowDirection = FlowDirection.LeftToRight;
            titleRow.WrapContents = false;
            titleRow.Margin = new Padding(0, 0, 12, hasFixedHint ? 6 : 8);

            w.Badge = new Label();
            w.Badge.AutoSize = true;
            w.Badge.Padding = new Padding(8, 3, 8, 3);
            w.Badge.Margin = new Padding(0, 0, 10, 0);
            w.Badge.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            w.Badge.ForeColor = Color.White;
            w.Badge.BackColor = Color.Gray;
            w.Badge.Text = "检测中";

            w.Title = new Label();
            w.Title.AutoSize = true;
            w.Title.Margin = new Padding(0, 2, 0, 0);
            w.Title.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            w.Title.ForeColor = Color.FromArgb(30, 36, 48);
            w.Title.Text = "禁用机器人个性包（关闭回收机器人语音）";

            titleRow.Controls.Add(w.Badge);
            titleRow.Controls.Add(w.Title);

            w.Switch = new PillSwitch();
            w.Switch.Anchor = AnchorStyles.Right;
            w.Switch.Margin = new Padding(8, 1, 0, 4);
            w.Switch.ToggleRequested += delegate { OnModeToggleRequested(mode, w.Switch); };

            w.Desc = new Label();
            w.Desc.AutoSize = true;
            w.Desc.Margin = new Padding(0, 2, 0, 2);
            w.Desc.ForeColor = Color.FromArgb(90, 99, 114);
            w.Desc.Text = "";

            w.CardLayout.Controls.Add(titleRow, 0, 0);
            w.CardLayout.Controls.Add(w.Switch, 1, 0);

            if (hasFixedHint)
            {
                w.FixedHint = new Label();
                w.FixedHint.AutoSize = true;
                w.FixedHint.Margin = new Padding(0, 4, 0, 8);
                w.FixedHint.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
                w.FixedHint.ForeColor = Color.FromArgb(71, 85, 105);
                w.FixedHint.Text = fixedHintText;

                w.CardLayout.Controls.Add(w.FixedHint, 0, 1);
                w.CardLayout.SetColumnSpan(w.FixedHint, 2);

                w.CardLayout.Controls.Add(w.Desc, 0, 2);
                w.CardLayout.SetColumnSpan(w.Desc, 2);
            }
            else
            {
                w.CardLayout.Controls.Add(w.Desc, 0, 1);
                w.CardLayout.SetColumnSpan(w.Desc, 2);
            }

            w.Page.Controls.Add(w.CardLayout);
            return w;
        }

        private void InitializeUi()
        {
            this.SuspendLayout();

            this.Text = "死亡空间3 机器人个性包禁用开关";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            this.ClientSize = new Size(620, 316);
            this.MinimumSize = new Size(580, 316);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.Padding = new Padding(18, 14, 18, 14);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 0: Mode Tabs
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 1: Game dir row
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // 2: Footer feedback & link

            // ================= 1. Dual Mode TabControl =================
            tabModes = new TabControl();
            tabModes.Dock = DockStyle.Top;
            tabModes.Height = 136;
            tabModes.Padding = new Point(12, 5);
            tabModes.Margin = new Padding(0, 0, 0, 14);
            tabModes.SelectedIndexChanged += delegate { UpdateWrapAndTabHeight(); };

            dllWidgets = CreateModeTabPage("dll注入模式", PatchMode.DllInjection, null);
            asiWidgets = CreateModeTabPage("asi插件模式", PatchMode.AsiPlugin, "本模式需依赖 TauPatch 运行");

            tabModes.TabPages.Add(dllWidgets.Page);
            tabModes.TabPages.Add(asiWidgets.Page);

            // ================= 2. Game Directory Section =================
            TableLayoutPanel dirSection = new TableLayoutPanel();
            dirSection.Dock = DockStyle.Top;
            dirSection.AutoSize = true;
            dirSection.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            dirSection.ColumnCount = 1;
            dirSection.RowCount = 2;
            dirSection.Margin = new Padding(0, 0, 0, 12);
            dirSection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            dirSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dirSection.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label lblDirTitle = new Label();
            lblDirTitle.AutoSize = true;
            lblDirTitle.Margin = new Padding(0, 0, 0, 6);
            lblDirTitle.ForeColor = Color.FromArgb(60, 68, 82);
            lblDirTitle.Text = "游戏安装目录（自动识别）：";

            TableLayoutPanel dirRow = new TableLayoutPanel();
            dirRow.Dock = DockStyle.Top;
            dirRow.AutoSize = true;
            dirRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            dirRow.ColumnCount = 3;
            dirRow.RowCount = 1;
            dirRow.Margin = new Padding(0);
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            dirRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            txtGameDir = new TextBox();
            txtGameDir.Dock = DockStyle.Fill;
            txtGameDir.ReadOnly = true;
            txtGameDir.TabStop = false;
            txtGameDir.BackColor = Color.White;
            txtGameDir.Margin = new Padding(0, 2, 8, 2);

            btnBrowse = new Button();
            btnBrowse.AutoSize = true;
            btnBrowse.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnBrowse.Padding = new Padding(10, 3, 10, 3);
            btnBrowse.Margin = new Padding(0, 0, 6, 0);
            btnBrowse.Text = "浏览...";
            btnBrowse.UseVisualStyleBackColor = true;
            btnBrowse.Click += OnBrowseClick;

            btnRefresh = new Button();
            btnRefresh.AutoSize = true;
            btnRefresh.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnRefresh.Padding = new Padding(10, 3, 10, 3);
            btnRefresh.Margin = new Padding(0);
            btnRefresh.Text = "刷新";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += OnRefreshClick;

            dirRow.Controls.Add(txtGameDir, 0, 0);
            dirRow.Controls.Add(btnBrowse, 1, 0);
            dirRow.Controls.Add(btnRefresh, 2, 0);

            dirSection.Controls.Add(lblDirTitle, 0, 0);
            dirSection.Controls.Add(dirRow, 0, 1);

            // ================= 3. Footer Bar =================
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.Dock = DockStyle.Bottom;
            footer.AutoSize = true;
            footer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            footer.ColumnCount = 2;
            footer.RowCount = 1;
            footer.Margin = new Padding(0);
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblFeedback = new Label();
            lblFeedback.AutoSize = true;
            lblFeedback.Anchor = AnchorStyles.Left;
            lblFeedback.Margin = new Padding(0, 0, 8, 0);
            lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
            lblFeedback.Text = "独立静默补丁";

            FlowLayoutPanel footerRight = new FlowLayoutPanel();
            footerRight.AutoSize = true;
            footerRight.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            footerRight.Anchor = AnchorStyles.Right;
            footerRight.FlowDirection = FlowDirection.LeftToRight;
            footerRight.WrapContents = false;
            footerRight.Margin = new Padding(0);
            footerRight.Padding = new Padding(0);

            lnkAboutTauPatch = DialogUiHelpers.CreateAboutLink(this);
            lnkAboutTauPatch.Anchor = AnchorStyles.None;
            lnkAboutTauPatch.Margin = new Padding(0, 0, 12, 0);
            lnkAboutTauPatch.Visible = false;

            btnOpenGameDir = new Button();
            btnOpenGameDir.AutoSize = true;
            btnOpenGameDir.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnOpenGameDir.Padding = new Padding(10, 3, 10, 3);
            btnOpenGameDir.Margin = new Padding(0);
            btnOpenGameDir.Text = "打开游戏目录";
            btnOpenGameDir.UseVisualStyleBackColor = true;
            btnOpenGameDir.Click += OnOpenGameDirClick;

            footerRight.Controls.Add(lnkAboutTauPatch);
            footerRight.Controls.Add(btnOpenGameDir);

            footer.Controls.Add(lblFeedback, 0, 0);
            footer.Controls.Add(footerRight, 1, 0);

            root.Controls.Add(tabModes, 0, 0);
            root.Controls.Add(dirSection, 0, 1);
            root.Controls.Add(footer, 0, 2);

            this.Controls.Add(root);

            this.AutoScaleDimensions = new SizeF(96f, 96f);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private static Color GetBadgeColor(ModeState state)
        {
            switch (state)
            {
                case ModeState.Enabled:
                    return Color.FromArgb(24, 152, 96);
                case ModeState.ReadyToEnable:
                case ModeState.ReadyNeedTauPatch:
                    return Color.FromArgb(100, 116, 139);
                case ModeState.BlockedByOtherMode:
                    return Color.FromArgb(148, 163, 184);
                case ModeState.BlockedByConflict:
                case ModeState.EnabledMissingLoader:
                    return Color.FromArgb(217, 119, 6);
                default:
                    return Color.FromArgb(200, 55, 55);
            }
        }

        private static void ApplyModeWidgets(ModeCardWidgets widgets, ModeInspectInfo info)
        {
            widgets.Badge.Text = info.BadgeText;
            widgets.Badge.BackColor = GetBadgeColor(info.State);
            widgets.Desc.Text = info.Description;
            widgets.Switch.Checked = info.SwitchChecked;
            widgets.Switch.Enabled = info.SwitchEnabled;
            widgets.Title.ForeColor = info.SwitchEnabled
                ? Color.FromArgb(30, 36, 48)
                : Color.FromArgb(120, 130, 145);
        }

        private void RefreshUiState(string feedbackText, bool autoSelectActiveTab)
        {
            string dir = txtGameDir.Text.Trim();
            DualInspectReport report = ToggleCore.InspectDualState(dir);

            ApplyModeWidgets(dllWidgets, report.DllMode);
            ApplyModeWidgets(asiWidgets, report.AsiMode);

            // 若当前有效目录未安装 TauPatch，在“打开游戏目录”左侧显示“什么是 TauPatch？”链接；已安装则隐藏
            if (lnkAboutTauPatch != null)
            {
                lnkAboutTauPatch.Visible = report.IsValidDir && !report.HasTauPatchInstalled;
            }

            if (autoSelectActiveTab && report.IsValidDir)
            {
                bool dllActive = report.DllMode.ActiveSlots.Count > 0;
                bool asiActive = report.AsiMode.ActiveSlots.Count > 0;
                if (asiActive && !dllActive)
                {
                    tabModes.SelectedIndex = 1;
                }
                else
                {
                    tabModes.SelectedIndex = 0;
                }
            }

            UpdateWrapAndTabHeight();

            if (!string.IsNullOrEmpty(feedbackText))
            {
                lblFeedback.Text = feedbackText;
            }
        }

        private void ShowToggleOutcome(ToggleResult result)
        {
            if (result.Success)
            {
                lblFeedback.ForeColor = Color.FromArgb(20, 130, 82);
                RefreshUiState("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + result.Message, false);
            }
            else if (result.CancelledByUser)
            {
                lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
                RefreshUiState(result.Message, false);
            }
            else
            {
                lblFeedback.ForeColor = Color.FromArgb(185, 45, 45);
                RefreshUiState(result.Message, false);
                MessageBox.Show(this, result.Message, "未能切换", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnModeToggleRequested(PatchMode mode, PillSwitch sw)
        {
            string dir = txtGameDir.Text.Trim();
            bool targetEnable = !sw.Checked;

            if (!ToggleCore.IsValidGameDir(dir))
            {
                MessageBox.Show(this, "游戏目录无效，请先选择包含 deadspace3.exe 的目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (ToggleCore.IsGameRunning())
            {
                string msg = "检测到《死亡空间3》（deadspace3.exe）正在运行，请先退出游戏后再切换开关。";
                lblFeedback.ForeColor = Color.FromArgb(185, 45, 45);
                RefreshUiState(msg, false);
                MessageBox.Show(this, msg, "未能切换", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 特殊流程 1：开启 .asi插件模式 且未检测到 TauPatch -> 引导弹窗
            if (mode == PatchMode.AsiPlugin && targetEnable)
            {
                DualInspectReport report = ToggleCore.InspectDualState(dir);
                if (report.AsiMode.State == ModeState.ReadyNeedTauPatch)
                {
                    HandleAsiInstallWithoutTauPatch(dir);
                    return;
                }
            }

            // 特殊流程 2：关闭 .asi插件模式 且 TauPatch 是由本工具安装的 -> 卸载确认弹窗
            if (mode == PatchMode.AsiPlugin && !targetEnable)
            {
                TauPatchUninstallPrecheck uPre = TauPatchManager.InspectUninstallPrecheck(dir);
                if (uPre.InstalledByTool && uPre.TauPatchStillPresent)
                {
                    HandleAsiUninstallWithManagedTauPatch(dir, uPre);
                    return;
                }
            }

            ToggleResult result = ToggleCore.SetModeEnabled(dir, mode, targetEnable, true);
            ShowToggleOutcome(result);
        }

        private void HandleAsiInstallWithoutTauPatch(string gameDir)
        {
            TauPatchInstallPrecheck pre = TauPatchManager.InspectInstallPrecheck(gameDir);

            TauPatchInstallChoice choice;
            using (TauPatchInstallDialog dlg = new TauPatchInstallDialog(pre))
            {
                dlg.ShowDialog(this);
                choice = dlg.Choice;
            }

            if (choice == TauPatchInstallChoice.Cancel)
            {
                return;
            }

            if (choice == TauPatchInstallChoice.ManualInstall)
            {
                DialogUiHelpers.OpenUrlSafely(this, TauPatchManager.ReleasesUrl);
                lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
                RefreshUiState("已打开 TauPatch 下载页，手动安装后点击「刷新」即可开启。", false);
                return;
            }

            // 用户选择“安装 TauPatch 和本插件”
            string zipPath = null;
            string sourceLabel = null;

            string existingZip = TauPatchManager.FindExistingLocalTauPatchZip();
            bool needOnlineDownload = true;

            if (!string.IsNullOrEmpty(existingZip))
            {
                TauPatchZipSourceChoice srcChoice;
                using (TauPatchZipSourceDialog srcDlg = new TauPatchZipSourceDialog(existingZip))
                {
                    srcDlg.ShowDialog(this);
                    srcChoice = srcDlg.Choice;
                }

                if (srcChoice == TauPatchZipSourceChoice.Cancel)
                {
                    return;
                }
                if (srcChoice == TauPatchZipSourceChoice.UseLocalZip)
                {
                    zipPath = existingZip;
                    sourceLabel = Path.GetFileName(existingZip);
                    needOnlineDownload = false;
                }
            }

            if (needOnlineDownload)
            {
                using (TauPatchDownloadProgressDialog dlDlg = new TauPatchDownloadProgressDialog())
                {
                    DialogResult dlRes = dlDlg.ShowDialog(this);
                    if (dlRes == DialogResult.Cancel)
                    {
                        lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
                        RefreshUiState("已取消在线下载，未做任何改动。", false);
                        return;
                    }
                    if (dlRes != DialogResult.OK || string.IsNullOrEmpty(dlDlg.DownloadedZipPath))
                    {
                        string err = string.IsNullOrEmpty(dlDlg.ErrorMessage) ? "下载 TauPatch 失败。" : dlDlg.ErrorMessage;
                        lblFeedback.ForeColor = Color.FromArgb(185, 45, 45);
                        RefreshUiState("在线下载 TauPatch 失败。", false);
                        MessageBox.Show(this, err, "下载失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    zipPath = dlDlg.DownloadedZipPath;
                    sourceLabel = dlDlg.ReleaseTag;
                }
            }

            ToggleResult installRes = TauPatchManager.InstallTauPatchAndAsiFromZip(gameDir, zipPath, sourceLabel, true);
            ShowToggleOutcome(installRes);
        }

        private void HandleAsiUninstallWithManagedTauPatch(string gameDir, TauPatchUninstallPrecheck uPre)
        {
            TauPatchUninstallChoice choice;
            bool deleteIni = false;
            using (TauPatchUninstallDialog dlg = new TauPatchUninstallDialog(uPre))
            {
                dlg.ShowDialog(this);
                choice = dlg.Choice;
                deleteIni = dlg.DeleteTauPatchIni;
            }

            if (choice == TauPatchUninstallChoice.Cancel)
            {
                return;
            }

            if (choice == TauPatchUninstallChoice.UninstallPluginOnly)
            {
                ToggleResult res = ToggleCore.SetModeEnabled(gameDir, PatchMode.AsiPlugin, false, true);
                ShowToggleOutcome(res);
                return;
            }

            ToggleResult uninstallRes = TauPatchManager.UninstallTauPatchAndAsi(gameDir, deleteIni, true);
            ShowToggleOutcome(uninstallRes);
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "请选择《死亡空间3》安装目录（包含 deadspace3.exe）";
                if (!string.IsNullOrEmpty(txtGameDir.Text) && Directory.Exists(txtGameDir.Text))
                {
                    dlg.SelectedPath = txtGameDir.Text;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtGameDir.Text = dlg.SelectedPath;
                    txtGameDir.SelectionStart = 0;
                    txtGameDir.SelectionLength = 0;
                    lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
                    RefreshUiState("已切换目录并刷新状态。", true);
                }
            }
        }

        private void OnRefreshClick(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtGameDir.Text) || !ToggleCore.IsValidGameDir(txtGameDir.Text.Trim()))
            {
                string detected = ToggleCore.AutoDetectGameDir();
                if (!string.IsNullOrEmpty(detected))
                {
                    txtGameDir.Text = detected;
                }
            }
            lblFeedback.ForeColor = Color.FromArgb(100, 116, 139);
            RefreshUiState("[" + DateTime.Now.ToString("HH:mm:ss") + "] 状态已刷新。", false);
        }

        private void OnOpenGameDirClick(object sender, EventArgs e)
        {
            string dir = txtGameDir.Text.Trim();
            if (Directory.Exists(dir))
            {
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            else
            {
                MessageBox.Show(this, "游戏目录不存在，请先选择有效目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
