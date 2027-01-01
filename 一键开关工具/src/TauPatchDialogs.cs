using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace DS3BotVoiceToggle
{
    public enum TauPatchInstallChoice
    {
        Cancel,
        AutoInstall,
        ManualInstall
    }

    public enum TauPatchZipSourceChoice
    {
        Cancel,
        UseLocalZip,
        DownloadLatest
    }

    public enum TauPatchUninstallChoice
    {
        Cancel,
        UninstallBoth,
        UninstallPluginOnly
    }

    internal static class DpiHelper
    {
        public static float GetScale(Control ctrl)
        {
            try
            {
                using (Graphics g = ctrl != null ? ctrl.CreateGraphics() : Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g != null && g.DpiX > 0)
                    {
                        return g.DpiX / 96f;
                    }
                }
            }
            catch
            {
            }
            return 1.0f;
        }

        public static int Scale(float factor, int px)
        {
            return (int)Math.Round(px * factor);
        }
    }

    /// <summary>
    /// 无边框可点击文本链接，鼠标悬停时明显变色并显示下划线（用于“什么是 TauPatch？”）。
    /// </summary>
    public class HoverActionLink : LinkLabel
    {
        private static readonly Color NormalColor = Color.FromArgb(37, 99, 235);
        private static readonly Color HoverColor  = Color.FromArgb(2, 132, 199);
        private static readonly Color ActivePressColor = Color.FromArgb(29, 78, 216);

        public HoverActionLink(string text)
        {
            Text = text;
            AutoSize = true;
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            LinkColor = NormalColor;
            ActiveLinkColor = ActivePressColor;
            VisitedLinkColor = NormalColor;
            LinkBehavior = LinkBehavior.HoverUnderline;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            LinkColor = HoverColor;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            LinkColor = NormalColor;
            Invalidate();
        }
    }

    /// <summary>
    /// 带灰色小字副标题的原生风格双行按钮（完全按当前真实 DPI 动态测量宽高，绝不裁切灰字）。
    /// </summary>
    public class SubtitledButton : Button
    {
        private bool isHovered;
        private bool isPressed;
        private readonly float dpiScale;

        public string PrimaryText { get; set; }
        public string SubtitleText { get; set; }

        public SubtitledButton(string primaryText, string subtitleText, float scale)
        {
            PrimaryText = primaryText ?? string.Empty;
            SubtitleText = subtitleText ?? string.Empty;
            dpiScale = scale > 0.5f ? scale : 1.0f;
            base.Text = string.Empty;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UseVisualStyleBackColor = true;
            Size ideal = ComputeIdealSize();
            Width = ideal.Width;
            Height = ideal.Height;
        }

        public Size ComputeIdealSize()
        {
            using (Graphics g = CreateGraphics())
            using (Font fMain = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular))
            using (Font fSub  = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Regular))
            {
                Size s1 = TextRenderer.MeasureText(g, PrimaryText, fMain, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                Size s2 = TextRenderer.MeasureText(g, SubtitleText, fSub, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                int gap = DpiHelper.Scale(dpiScale, 2);
                int padX = DpiHelper.Scale(dpiScale, 28);
                int padY = DpiHelper.Scale(dpiScale, 14);
                int w = Math.Max(s1.Width, s2.Width) + padX;
                int h = Math.Max(DpiHelper.Scale(dpiScale, 44), s1.Height + s2.Height + gap + padY);
                return new Size(w, h);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            isHovered = false;
            isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            isPressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Width, Height);

            PushButtonState state;
            if (!Enabled) state = PushButtonState.Disabled;
            else if (isPressed) state = PushButtonState.Pressed;
            else if (isHovered) state = PushButtonState.Hot;
            else if (Focused) state = PushButtonState.Default;
            else state = PushButtonState.Normal;

            ButtonRenderer.DrawButton(g, rect, state);

            using (Font fMain = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular))
            using (Font fSub  = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Regular))
            {
                Color mainColor = Enabled ? Color.FromArgb(24, 30, 42) : Color.FromArgb(148, 163, 184);
                Color subColor  = Enabled ? Color.FromArgb(107, 114, 128) : Color.FromArgb(170, 178, 190);

                Size sMain = TextRenderer.MeasureText(g, PrimaryText, fMain, rect.Size, TextFormatFlags.NoPadding);
                Size sSub  = TextRenderer.MeasureText(g, SubtitleText, fSub, rect.Size, TextFormatFlags.NoPadding);
                int gap = DpiHelper.Scale(dpiScale, 2);
                int totalH = sMain.Height + sSub.Height + gap;
                int topY = Math.Max(DpiHelper.Scale(dpiScale, 3), (Height - totalH) / 2);

                Rectangle rMain = new Rectangle(4, topY, Width - 8, sMain.Height + 2);
                Rectangle rSub  = new Rectangle(4, topY + sMain.Height + gap, Width - 8, sSub.Height + 2);

                TextRenderer.DrawText(g, PrimaryText, fMain, rMain, mainColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, SubtitleText, fSub, rSub, subColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding);
            }

            if (Focused && ShowFocusCues)
            {
                int inset = DpiHelper.Scale(dpiScale, 4);
                Rectangle focusRect = Rectangle.Inflate(rect, -inset, -inset);
                ControlPaint.DrawFocusRectangle(g, focusRect);
            }
        }
    }

    internal static class DialogUiHelpers
    {
        public static void OpenUrlSafely(IWin32Window owner, string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "无法打开默认浏览器：" + ex.Message + "\r\n请手动访问：" + url, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static Button CreateStandardButton(string text, int height, int minWidthPx, float scale)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.UseVisualStyleBackColor = true;
            btn.Height = height;
            btn.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            using (Graphics g = btn.CreateGraphics())
            {
                Size s = TextRenderer.MeasureText(g, text, btn.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
                btn.Width = Math.Max(DpiHelper.Scale(scale, minWidthPx), s.Width + DpiHelper.Scale(scale, 26));
            }
            return btn;
        }

        public static HoverActionLink CreateAboutLink(IWin32Window owner)
        {
            HoverActionLink link = new HoverActionLink("什么是 TauPatch？");
            link.LinkClicked += delegate { ShowAboutTauPatch(owner); };
            return link;
        }

        public static void ShowAboutTauPatch(IWin32Window owner)
        {
            using (AboutTauPatchDialog dlg = new AboutTauPatchDialog())
            {
                dlg.ShowDialog(owner);
            }
        }
    }

    /// <summary>
    /// “什么是 TauPatch？”可复制文本与可点击 GitHub 链接小窗（全量高 DPI 自适应）。
    /// </summary>
    public class AboutTauPatchDialog : Form
    {
        private TextBox txtInfo;
        private Button btnCopyAll;
        private Button btnCopyUrl;

        private static readonly string InfoText =
            "TauPatch 是一款面向《死亡空间 3》（Dead Space 3，PC）的开源社区修复补丁（GPL-2.0，作者 MikuArt）。\r\n" +
            "\r\n" +
            "主要作用：\r\n" +
            "• 画面与高帧率修复：解除原版 30 帧垂直同步限制、高帧率物理与精准帧时间修复、字幕随屏幕分辨率自适应缩放、强制各向异性过滤与 FOV 调节；\r\n" +
            "• 操控与音频修复：原始鼠标输入（修复垂直灵敏度过慢）、消除部分门边持续蜂鸣杂音、跳过片头动画；\r\n" +
            "• 游戏内菜单：进游戏后按 F1 即可打开实时设置菜单，不修改游戏本体文件，删除 dinput8.dll 即可恢复原状；\r\n" +
            "• .asi 插件加载：自动加载游戏目录 plugins\\*.asi 插件，因此本工具的「asi插件模式」可挂载到 TauPatch 上运行，无需占用根目录的 version.dll / dsound.dll。\r\n" +
            "\r\n" +
            "提示：如果你不需要 TauPatch 的其他修复功能，也可以直接切换回本工具的「dll注入模式」独立禁用机器人语音。";

        public AboutTauPatchDialog()
        {
            this.AutoScaleMode = AutoScaleMode.None;
            float s = DpiHelper.GetScale(this);
            Func<int, int> S = delegate(int px) { return DpiHelper.Scale(s, px); };

            this.Text = "什么是 TauPatch？";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);

            int btnH = S(34);
            btnCopyAll = DialogUiHelpers.CreateStandardButton("已复制说明与作者仓库地址", btnH, 186, s);
            btnCopyAll.Text = "复制说明与作者仓库地址";
            btnCopyUrl = DialogUiHelpers.CreateStandardButton("仅复制作者仓库地址", btnH, 150, s);
            Button btnClose = DialogUiHelpers.CreateStandardButton("关闭", btnH, 80, s);

            int padX = S(18);
            int btnGap = S(8);
            int minWidthForButtons = padX + btnCopyAll.Width + btnGap + btnCopyUrl.Width + S(24) + btnClose.Width + padX;

            Label lblHeader = new Label();
            lblHeader.AutoSize = true;
            lblHeader.Font = new Font("Microsoft YaHei UI", 10.2f, FontStyle.Bold);
            lblHeader.ForeColor = Color.FromArgb(30, 36, 48);
            lblHeader.Text = "TauPatch 简介";

            Label lblLinkCaption = new Label();
            lblLinkCaption.AutoSize = true;
            lblLinkCaption.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            lblLinkCaption.ForeColor = Color.FromArgb(71, 85, 105);
            lblLinkCaption.Text = "GitHub 项目地址：";

            LinkLabel lnkRepo = new LinkLabel();
            lnkRepo.AutoSize = true;
            lnkRepo.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            lnkRepo.LinkColor = Color.FromArgb(37, 99, 235);
            lnkRepo.ActiveLinkColor = Color.FromArgb(29, 78, 216);
            lnkRepo.VisitedLinkColor = Color.FromArgb(37, 99, 235);
            lnkRepo.LinkBehavior = LinkBehavior.HoverUnderline;
            lnkRepo.Text = TauPatchManager.RepoUrl;
            lnkRepo.LinkClicked += delegate { DialogUiHelpers.OpenUrlSafely(this, TauPatchManager.RepoUrl); };

            int capW = lblLinkCaption.PreferredWidth;
            int urlW = lnkRepo.PreferredWidth;
            int minWidthForLink = padX + capW + S(4) + urlW + padX;

            int dialogW = Math.Max(S(560), Math.Max(minWidthForButtons, minWidthForLink));
            int contentW = dialogW - padX * 2;

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;

            int y = S(14);
            lblHeader.Location = new Point(padX, y);
            content.Controls.Add(lblHeader);
            y += lblHeader.PreferredHeight + S(10);

            txtInfo = new TextBox();
            txtInfo.Multiline = true;
            txtInfo.ReadOnly = true;
            txtInfo.BorderStyle = BorderStyle.FixedSingle;
            txtInfo.BackColor = Color.FromArgb(250, 251, 253);
            txtInfo.ForeColor = Color.FromArgb(45, 55, 72);
            txtInfo.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            txtInfo.Text = InfoText;
            txtInfo.SelectionStart = 0;
            txtInfo.SelectionLength = 0;

            int measuredTextH;
            using (Graphics g = txtInfo.CreateGraphics())
            {
                Size sz = TextRenderer.MeasureText(
                    g,
                    InfoText,
                    txtInfo.Font,
                    new Size(contentW - S(18), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                measuredTextH = sz.Height + S(24);
            }
            int maxBoxH = S(360);
            int boxH = Math.Min(maxBoxH, Math.Max(S(220), measuredTextH));
            txtInfo.ScrollBars = (measuredTextH > maxBoxH) ? ScrollBars.Vertical : ScrollBars.None;
            txtInfo.Location = new Point(padX, y);
            txtInfo.Size = new Size(contentW, boxH);
            content.Controls.Add(txtInfo);
            y += boxH + S(14);

            // GitHub 地址行：紧接 lblLinkCaption.Right 排布，任意 DPI 绝不重叠截断
            lblLinkCaption.Location = new Point(padX, y);
            lnkRepo.Location = new Point(padX + capW + S(2), y);
            content.Controls.Add(lblLinkCaption);
            content.Controls.Add(lnkRepo);
            y += Math.Max(lblLinkCaption.PreferredHeight, lnkRepo.PreferredHeight) + S(16);

            int footerH = btnH + S(22);
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = footerH;
            footer.BackColor = Color.FromArgb(241, 245, 249);
            footer.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    pe.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            int btnY = (footerH - btnH) / 2;
            btnCopyAll.Location = new Point(padX, btnY);
            btnCopyAll.Click += delegate
            {
                try
                {
                    Clipboard.SetText(InfoText + "\r\n\r\nGitHub: " + TauPatchManager.RepoUrl);
                    btnCopyAll.Text = "已复制说明与作者仓库地址";
                    btnCopyUrl.Text = "仅复制作者仓库地址";
                }
                catch
                {
                }
            };

            btnCopyUrl.Location = new Point(btnCopyAll.Right + btnGap, btnY);
            btnCopyUrl.Click += delegate
            {
                try
                {
                    Clipboard.SetText(TauPatchManager.RepoUrl);
                    btnCopyUrl.Text = "已复制作者仓库地址";
                    btnCopyAll.Text = "复制说明与作者仓库地址";
                }
                catch
                {
                }
            };

            btnClose.Location = new Point(dialogW - padX - btnClose.Width, btnY);
            btnClose.DialogResult = DialogResult.OK;

            footer.Controls.Add(btnCopyAll);
            footer.Controls.Add(btnCopyUrl);
            footer.Controls.Add(btnClose);

            this.ClientSize = new Size(dialogW, y + footerH);
            this.Controls.Add(content);
            this.Controls.Add(footer);
            this.AcceptButton = btnClose;
            this.CancelButton = btnClose;
            this.Shown += delegate { this.ActiveControl = btnClose; };
        }
    }

    /// <summary>
    /// 未检测到 TauPatch 时的安装选择弹窗（左下角为悬停变色文本链接，右侧 3 个操作按钮，全量高 DPI 自适应）。
    /// </summary>
    public class TauPatchInstallDialog : Form
    {
        public TauPatchInstallChoice Choice { get; private set; }

        public TauPatchInstallDialog(TauPatchInstallPrecheck precheck)
        {
            Choice = TauPatchInstallChoice.Cancel;
            this.AutoScaleMode = AutoScaleMode.None;
            float s = DpiHelper.GetScale(this);
            Func<int, int> S = delegate(int px) { return DpiHelper.Scale(s, px); };

            this.Text = "未检测到 TauPatch";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;
            this.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);

            HoverActionLink lnkAbout = DialogUiHelpers.CreateAboutLink(this);

            SubtitledButton btnAuto = new SubtitledButton("安装 TauPatch 和本插件", "国内用户需开启代理", s);
            int btnH = btnAuto.Height;
            btnAuto.Enabled = (precheck == null || !precheck.BlockedByDoubleChainConflict);
            btnAuto.Click += delegate
            {
                Choice = TauPatchInstallChoice.AutoInstall;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnManual = DialogUiHelpers.CreateStandardButton("手动安装 TauPatch", btnH, 136, s);
            btnManual.Click += delegate
            {
                Choice = TauPatchInstallChoice.ManualInstall;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = DialogUiHelpers.CreateStandardButton("取消", btnH, 74, s);
            btnCancel.Click += delegate
            {
                Choice = TauPatchInstallChoice.Cancel;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            int padX = S(18);
            int btnGap = S(8);
            int rightClusterW = btnAuto.Width + btnGap + btnManual.Width + btnGap + btnCancel.Width;
            int dialogW = Math.Max(S(600), padX + lnkAbout.PreferredWidth + S(26) + rightClusterW + padX);

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;

            int y = S(18);
            int textW = dialogW - padX * 2;

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.MaximumSize = new Size(textW, 0);
            lblTitle.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(24, 30, 42);
            lblTitle.Location = new Point(padX, y);
            lblTitle.Text = "当前游戏目录未检测到 TauPatch，请选择处理方式：";
            content.Controls.Add(lblTitle);
            y += lblTitle.GetPreferredSize(new Size(textW, 0)).Height + S(10);

            Label lblSub = new Label();
            lblSub.AutoSize = true;
            lblSub.MaximumSize = new Size(textW, 0);
            lblSub.ForeColor = Color.FromArgb(82, 92, 108);
            lblSub.Location = new Point(padX, y);
            lblSub.Text = "自动安装将从 GitHub 官方 Releases 获取 TauPatch 并保存压缩包至本工具同目录，随后释放 dinput8.dll 与 plugins\\DS3NoBotPersonality.asi。";
            content.Controls.Add(lblSub);
            y += lblSub.GetPreferredSize(new Size(textW, 0)).Height + S(14);

            if (precheck != null && precheck.HasThirdPartyDinput8 && !string.IsNullOrEmpty(precheck.WarningMessage))
            {
                Panel warnBox = new Panel();
                warnBox.BackColor = precheck.BlockedByDoubleChainConflict
                    ? Color.FromArgb(254, 242, 242)
                    : Color.FromArgb(255, 251, 235);
                warnBox.BorderStyle = BorderStyle.FixedSingle;
                warnBox.Location = new Point(padX, y);
                warnBox.Width = textW;

                int warnPad = S(12);
                int warnTextW = textW - warnPad * 2 - S(6);
                Label lblWarn = new Label();
                lblWarn.AutoSize = true;
                lblWarn.MaximumSize = new Size(warnTextW, 0);
                lblWarn.ForeColor = precheck.BlockedByDoubleChainConflict
                    ? Color.FromArgb(185, 28, 28)
                    : Color.FromArgb(146, 64, 14);
                lblWarn.Location = new Point(warnPad, S(10));
                lblWarn.Text = precheck.WarningMessage;
                warnBox.Controls.Add(lblWarn);
                int warnH;
                using (Graphics g = lblWarn.CreateGraphics())
                {
                    warnH = TextRenderer.MeasureText(g, lblWarn.Text, lblWarn.Font, new Size(warnTextW, int.MaxValue), TextFormatFlags.WordBreak).Height;
                }
                warnBox.Height = Math.Max(lblWarn.GetPreferredSize(new Size(warnTextW, 0)).Height, warnH) + S(22);
                content.Controls.Add(warnBox);
                y += warnBox.Height + S(14);
            }
            else
            {
                y += S(4);
            }

            int footerH = btnH + S(24);
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = footerH;
            footer.BackColor = Color.FromArgb(241, 245, 249);
            footer.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    pe.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            int btnY = (footerH - btnH) / 2;
            lnkAbout.Location  = new Point(padX, (footerH - lnkAbout.PreferredHeight) / 2);
            btnCancel.Location = new Point(dialogW - padX - btnCancel.Width, btnY);
            btnManual.Location = new Point(btnCancel.Left - btnGap - btnManual.Width, btnY);
            btnAuto.Location   = new Point(btnManual.Left - btnGap - btnAuto.Width, btnY);

            footer.Controls.Add(lnkAbout);
            footer.Controls.Add(btnAuto);
            footer.Controls.Add(btnManual);
            footer.Controls.Add(btnCancel);

            this.ClientSize = new Size(dialogW, Math.Max(S(112), y) + footerH);
            this.Controls.Add(content);
            this.Controls.Add(footer);
            this.CancelButton = btnCancel;
            this.Shown += delegate { this.ActiveControl = btnAuto.Enabled ? (Control)btnAuto : (Control)btnCancel; };
        }
    }

    /// <summary>
    /// 工具同目录已存在 TauPatch zip 时的来源选择弹窗（左下角悬停变色链接 + 右侧 3 按钮，全量高 DPI 自适应）。
    /// </summary>
    public class TauPatchZipSourceDialog : Form
    {
        public TauPatchZipSourceChoice Choice { get; private set; }

        public TauPatchZipSourceDialog(string localZipPath)
        {
            Choice = TauPatchZipSourceChoice.Cancel;
            this.AutoScaleMode = AutoScaleMode.None;
            float s = DpiHelper.GetScale(this);
            Func<int, int> S = delegate(int px) { return DpiHelper.Scale(s, px); };

            this.Text = "检测到本地 TauPatch 压缩包";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;
            this.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);

            HoverActionLink lnkAbout = DialogUiHelpers.CreateAboutLink(this);

            SubtitledButton btnOnline = new SubtitledButton("在线下载最新版安装", "国内用户需开启代理", s);
            int btnH = btnOnline.Height;
            btnOnline.Click += delegate
            {
                Choice = TauPatchZipSourceChoice.DownloadLatest;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnLocal = DialogUiHelpers.CreateStandardButton("使用同目录已有zip包安装", btnH, 174, s);
            btnLocal.Click += delegate
            {
                Choice = TauPatchZipSourceChoice.UseLocalZip;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = DialogUiHelpers.CreateStandardButton("取消", btnH, 74, s);
            btnCancel.Click += delegate
            {
                Choice = TauPatchZipSourceChoice.Cancel;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            int padX = S(18);
            int btnGap = S(8);
            int rightClusterW = btnLocal.Width + btnGap + btnOnline.Width + btnGap + btnCancel.Width;
            int dialogW = Math.Max(S(630), padX + lnkAbout.PreferredWidth + S(26) + rightClusterW + padX);

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;

            int y = S(18);
            int textW = dialogW - padX * 2;

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.MaximumSize = new Size(textW, 0);
            lblTitle.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(24, 30, 42);
            lblTitle.Location = new Point(padX, y);
            lblTitle.Text = "在工具同目录检测到已有 TauPatch 压缩包，请选择安装方式：";
            content.Controls.Add(lblTitle);
            y += lblTitle.GetPreferredSize(new Size(textW, 0)).Height + S(10);

            string fileName = Path.GetFileName(localZipPath);
            string detailText = "本地文件：" + fileName;
            try
            {
                FileInfo fi = new FileInfo(localZipPath);
                detailText += string.Format("（{0:N0} KB，更新于 {1}）", Math.Max(1, fi.Length / 1024), fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
            }
            catch
            {
            }

            Label lblFile = new Label();
            lblFile.AutoSize = true;
            lblFile.MaximumSize = new Size(textW, 0);
            lblFile.ForeColor = Color.FromArgb(71, 85, 105);
            lblFile.Location = new Point(padX, y);
            lblFile.Text = detailText;
            content.Controls.Add(lblFile);
            y += lblFile.GetPreferredSize(new Size(textW, 0)).Height + S(16);

            int footerH = btnH + S(24);
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = footerH;
            footer.BackColor = Color.FromArgb(241, 245, 249);
            footer.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    pe.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            int btnY = (footerH - btnH) / 2;
            lnkAbout.Location  = new Point(padX, (footerH - lnkAbout.PreferredHeight) / 2);
            btnCancel.Location = new Point(dialogW - padX - btnCancel.Width, btnY);
            btnOnline.Location = new Point(btnCancel.Left - btnGap - btnOnline.Width, btnY);
            btnLocal.Location  = new Point(btnOnline.Left - btnGap - btnLocal.Width, btnY);

            footer.Controls.Add(lnkAbout);
            footer.Controls.Add(btnLocal);
            footer.Controls.Add(btnOnline);
            footer.Controls.Add(btnCancel);

            this.ClientSize = new Size(dialogW, Math.Max(S(102), y) + footerH);
            this.Controls.Add(content);
            this.Controls.Add(footer);
            this.CancelButton = btnCancel;
            this.Shown += delegate { this.ActiveControl = btnLocal; };
        }
    }

    /// <summary>
    /// 卸载 .asi 插件且 TauPatch 为本工具安装时的二次确认弹窗（左下角悬停变色链接 + 默认不勾选删配置 + 全量高 DPI 自适应）。
    /// </summary>
    public class TauPatchUninstallDialog : Form
    {
        private CheckBox chkDeleteIni;

        public TauPatchUninstallChoice Choice { get; private set; }
        public bool DeleteTauPatchIni { get { return chkDeleteIni != null && chkDeleteIni.Checked; } }

        public TauPatchUninstallDialog(TauPatchUninstallPrecheck precheck)
        {
            Choice = TauPatchUninstallChoice.Cancel;
            this.AutoScaleMode = AutoScaleMode.None;
            float s = DpiHelper.GetScale(this);
            Func<int, int> S = delegate(int px) { return DpiHelper.Scale(s, px); };

            this.Text = "卸载确认";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;
            this.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);

            HoverActionLink lnkAbout = DialogUiHelpers.CreateAboutLink(this);

            int btnH = S(34);
            Button btnBoth = DialogUiHelpers.CreateStandardButton("卸载 TauPatch 和本插件", btnH, 166, s);
            btnBoth.Click += delegate
            {
                Choice = TauPatchUninstallChoice.UninstallBoth;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnPluginOnly = DialogUiHelpers.CreateStandardButton("仅卸载本插件", btnH, 112, s);
            btnPluginOnly.Click += delegate
            {
                Choice = TauPatchUninstallChoice.UninstallPluginOnly;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            Button btnCancel = DialogUiHelpers.CreateStandardButton("取消", btnH, 74, s);
            btnCancel.Click += delegate
            {
                Choice = TauPatchUninstallChoice.Cancel;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            int padX = S(18);
            int btnGap = S(8);
            int rightClusterW = btnBoth.Width + btnGap + btnPluginOnly.Width + btnGap + btnCancel.Width;
            int dialogW = Math.Max(S(590), padX + lnkAbout.PreferredWidth + S(26) + rightClusterW + padX);

            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Color.White;

            int y = S(18);
            int textW = dialogW - padX * 2;

            Label lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.MaximumSize = new Size(textW, 0);
            lblTitle.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(24, 30, 42);
            lblTitle.Location = new Point(padX, y);
            lblTitle.Text = "检测到 TauPatch 是通过本工具安装的，是否同时卸载 TauPatch？";
            content.Controls.Add(lblTitle);
            y += lblTitle.GetPreferredSize(new Size(textW, 0)).Height + S(10);

            if (precheck != null && precheck.WillRestoreChainedDinput8)
            {
                Panel infoBox = new Panel();
                infoBox.BackColor = Color.FromArgb(239, 246, 255);
                infoBox.BorderStyle = BorderStyle.FixedSingle;
                infoBox.Location = new Point(padX, y);
                infoBox.Width = textW;

                int boxPad = S(12);
                int boxTextW = textW - boxPad * 2 - S(6);
                Label lblInfo = new Label();
                lblInfo.AutoSize = true;
                lblInfo.MaximumSize = new Size(boxTextW, 0);
                lblInfo.ForeColor = Color.FromArgb(30, 64, 175);
                lblInfo.Location = new Point(boxPad, S(10));
                lblInfo.Text = "链式还原提示：卸载 TauPatch 后，将自动把之前重命名的 dinput8_chain.dll 还原回原来的 dinput8.dll。";
                infoBox.Controls.Add(lblInfo);
                int infoH;
                using (Graphics g = lblInfo.CreateGraphics())
                {
                    infoH = TextRenderer.MeasureText(g, lblInfo.Text, lblInfo.Font, new Size(boxTextW, int.MaxValue), TextFormatFlags.WordBreak).Height;
                }
                infoBox.Height = Math.Max(lblInfo.GetPreferredSize(new Size(boxTextW, 0)).Height, infoH) + S(22);
                content.Controls.Add(infoBox);
                y += infoBox.Height + S(10);
            }

            if (precheck != null && precheck.OtherAsiPlugins != null && precheck.OtherAsiPlugins.Count > 0)
            {
                Panel warnBox = new Panel();
                warnBox.BackColor = Color.FromArgb(255, 251, 235);
                warnBox.BorderStyle = BorderStyle.FixedSingle;
                warnBox.Location = new Point(padX, y);
                warnBox.Width = textW;

                int boxPad = S(12);
                int boxTextW = textW - boxPad * 2 - S(6);
                Label lblWarn = new Label();
                lblWarn.AutoSize = true;
                lblWarn.MaximumSize = new Size(boxTextW, 0);
                lblWarn.ForeColor = Color.FromArgb(146, 64, 14);
                lblWarn.Location = new Point(boxPad, S(10));
                lblWarn.Text = "注意：plugins 目录中还存在其他 .asi 插件（" + string.Join("、", precheck.OtherAsiPlugins.ToArray()) + "），卸载 TauPatch 会导致这些插件失效，建议选「仅卸载本插件」。";
                warnBox.Controls.Add(lblWarn);
                int warnH;
                using (Graphics g = lblWarn.CreateGraphics())
                {
                    warnH = TextRenderer.MeasureText(g, lblWarn.Text, lblWarn.Font, new Size(boxTextW, int.MaxValue), TextFormatFlags.WordBreak).Height;
                }
                warnBox.Height = Math.Max(lblWarn.GetPreferredSize(new Size(boxTextW, 0)).Height, warnH) + S(22);
                content.Controls.Add(warnBox);
                y += warnBox.Height + S(10);
            }

            chkDeleteIni = new CheckBox();
            chkDeleteIni.AutoSize = true;
            chkDeleteIni.Checked = false; // 默认不勾选
            chkDeleteIni.Location = new Point(padX, y + S(2));
            bool hasIni = (precheck == null || precheck.HasTauPatchIni);
            chkDeleteIni.Enabled = hasIni;
            chkDeleteIni.Text = hasIni
                ? "同时删除 TauPatch.ini 配置文件（选择“卸载 TauPatch 和本插件”时生效）"
                : "同时删除 TauPatch.ini 配置文件（当前目录尚未生成该文件）";
            content.Controls.Add(chkDeleteIni);
            y += chkDeleteIni.PreferredSize.Height + S(8);

            Label lblNote = new Label();
            lblNote.AutoSize = true;
            lblNote.MaximumSize = new Size(textW - S(18), 0);
            lblNote.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            lblNote.ForeColor = Color.FromArgb(100, 116, 139);
            lblNote.Location = new Point(padX + S(18), y);
            lblNote.Text = "说明：卸载 TauPatch 时会自动清理 TauPatch.log 日志，绝不会改动 4GB 补丁备份（deadspace3.exe.bak）。";
            content.Controls.Add(lblNote);
            y += lblNote.GetPreferredSize(new Size(textW - S(18), 0)).Height + S(16);

            int footerH = btnH + S(22);
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = footerH;
            footer.BackColor = Color.FromArgb(241, 245, 249);
            footer.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    pe.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            int btnY = (footerH - btnH) / 2;
            lnkAbout.Location      = new Point(padX, (footerH - lnkAbout.PreferredHeight) / 2);
            btnCancel.Location     = new Point(dialogW - padX - btnCancel.Width, btnY);
            btnPluginOnly.Location = new Point(btnCancel.Left - btnGap - btnPluginOnly.Width, btnY);
            btnBoth.Location       = new Point(btnPluginOnly.Left - btnGap - btnBoth.Width, btnY);

            footer.Controls.Add(lnkAbout);
            footer.Controls.Add(btnBoth);
            footer.Controls.Add(btnPluginOnly);
            footer.Controls.Add(btnCancel);

            this.ClientSize = new Size(dialogW, Math.Max(S(124), y) + footerH);
            this.Controls.Add(content);
            this.Controls.Add(footer);
            this.CancelButton = btnCancel;
            this.Shown += delegate { this.ActiveControl = btnPluginOnly; };
        }
    }

    /// <summary>
    /// 异步在线下载 TauPatch 压缩包的进度窗（不卡主线程，全量高 DPI 自适应）。
    /// </summary>
    public class TauPatchDownloadProgressDialog : Form
    {
        private Label lblStatus;
        private ProgressBar progressBar;
        private Button btnCancel;
        private volatile bool cancelRequested;

        public string DownloadedZipPath { get; private set; }
        public string ReleaseTag { get; private set; }
        public string ErrorMessage { get; private set; }

        public TauPatchDownloadProgressDialog()
        {
            this.AutoScaleMode = AutoScaleMode.None;
            float s = DpiHelper.GetScale(this);
            Func<int, int> S = delegate(int px) { return DpiHelper.Scale(s, px); };

            this.Text = "正在下载 TauPatch";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ControlBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.White;
            this.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);

            int dialogW = S(460);
            int padX = S(20);

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.Location = new Point(padX, S(18));
            lblStatus.Size = new Size(dialogW - padX * 2, S(24));
            lblStatus.ForeColor = Color.FromArgb(30, 36, 48);
            lblStatus.Text = "正在连接 GitHub（自动使用系统代理）...";

            progressBar = new ProgressBar();
            progressBar.Location = new Point(padX, S(50));
            progressBar.Size = new Size(dialogW - padX * 2, S(22));
            progressBar.Style = ProgressBarStyle.Marquee;
            progressBar.MarqueeAnimationSpeed = 28;

            btnCancel = DialogUiHelpers.CreateStandardButton("取消", S(32), 82, s);
            btnCancel.Location = new Point(dialogW - padX - btnCancel.Width, S(90));
            btnCancel.Click += delegate
            {
                cancelRequested = true;
                btnCancel.Enabled = false;
                lblStatus.Text = "正在取消...";
            };

            this.ClientSize = new Size(dialogW, S(138));
            this.Controls.Add(lblStatus);
            this.Controls.Add(progressBar);
            this.Controls.Add(btnCancel);

            this.Shown += OnDialogShown;
        }

        private void OnDialogShown(object sender, EventArgs e)
        {
            Thread worker = new Thread(RunDownload);
            worker.IsBackground = true;
            worker.Start();
        }

        private void SafeUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(action);
            }
            catch
            {
            }
        }

        private void RunDownload()
        {
            try
            {
                string tag;
                string zipPath = TauPatchManager.DownloadLatestReleaseZip(
                    delegate(string status)
                    {
                        SafeUi(delegate { lblStatus.Text = status; });
                    },
                    delegate(long done, long total)
                    {
                        SafeUi(delegate
                        {
                            if (total > 0)
                            {
                                if (progressBar.Style != ProgressBarStyle.Continuous)
                                {
                                    progressBar.Style = ProgressBarStyle.Continuous;
                                    progressBar.Maximum = 100;
                                }
                                int pct = (int)Math.Min(100, Math.Max(0, (done * 100L) / total));
                                progressBar.Value = pct;
                                lblStatus.Text = string.Format("正在下载 TauPatch（{0:N0} KB / {1:N0} KB，{2}%）", done / 1024, total / 1024, pct);
                            }
                            else
                            {
                                lblStatus.Text = string.Format("正在下载 TauPatch（已接收 {0:N0} KB）", done / 1024);
                            }
                        });
                    },
                    delegate { return cancelRequested; },
                    out tag);

                DownloadedZipPath = zipPath;
                ReleaseTag = tag;
                SafeUi(delegate
                {
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                });
            }
            catch (OperationCanceledException)
            {
                SafeUi(delegate
                {
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                });
            }
            catch (Exception ex)
            {
                string msg = ex.Message;
                if (ex is WebException)
                {
                    msg += "\r\n\r\n提示：国内网络直连 GitHub 易超时，请确认代理工具已开启「系统代理」，或点击「手动安装 TauPatch」自行下载 zip 放入本工具同目录。";
                }
                ErrorMessage = msg;
                SafeUi(delegate
                {
                    this.DialogResult = DialogResult.Abort;
                    this.Close();
                });
            }
        }
    }
}
