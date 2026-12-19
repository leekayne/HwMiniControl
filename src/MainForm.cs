using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BatteryChargeLimit
{
    internal sealed class MainForm : Form
    {
        private readonly EventWaitHandle _showEvent;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _trayStatusItem;
        private readonly ToolStripMenuItem _trayPreset50Item;
        private readonly ToolStripMenuItem _trayPresetCustomItem;
        private readonly ToolStripMenuItem _trayPreset100Item;
        private readonly ToolStripMenuItem _trayTurboItem;
        private readonly ToolStripMenuItem _trayFnLockItem;
        private readonly int[] _kbdTimeoutValues = new int[] { 15, 30, 60, 300, 0 };

        private readonly Label _batteryLabel;
        private readonly Label _powerBadgeLabel;
        private readonly Label _limitLabel;
        private readonly Label _telemetryLabel;
        private readonly Label _statusNoteLabel;
        private readonly Button _preset50Btn;
        private readonly Button _presetCustomBtn;
        private readonly Button _preset100Btn;
        private byte _customLower = 75;
        private byte _customUpper = 80;
        private readonly NumericUpDown _upperInput;
        private readonly NumericUpDown _lowerInput;
        private readonly CheckBox _autoLowerCheck;
        private readonly Button _applyButton;
        private readonly Button _refreshButton;

        // Hardware control widgets
        private readonly Button _balancedBtn;
        private readonly Button _turboBtn;
        private readonly Button _fnHotkeysBtn;
        private readonly Button _fnStandardBtn;
        private readonly ComboBox _kbdTimeoutCombo;
        private readonly Button _kbdApplyBtn;

        private readonly CheckBox _autoStartCheck;
        private readonly CheckBox _reapplySleepCheck;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private bool _allowClose;
        private bool _suppressEvents;
        private bool _startHidden;
        private bool _currentTurboOn;
        private bool _currentFnStandard;
        private Icon _currentTrayIcon;
        private readonly float _dpiScale;

        public MainForm(bool startHidden, EventWaitHandle showEvent)
        {
            _startHidden = startHidden;
            _showEvent = showEvent;

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                _dpiScale = Math.Max(1f, screen.DpiX / 96f);
            }

            Text = "荣耀/华为极简硬件控制";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = Color.FromArgb(248, 250, 252);
            ClientSize = SZ(452, 486);

            // --- 顶部状态与散热监控卡片 ---
            Panel card = new Panel();
            card.Location = P(14, 14);
            card.Size = SZ(424, 96);
            card.BackColor = Color.White;
            card.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(card);

            _batteryLabel = new Label();
            _batteryLabel.Location = P(12, 10);
            _batteryLabel.Size = SZ(274, 22);
            _batteryLabel.ForeColor = Color.FromArgb(71, 85, 105);
            _batteryLabel.Text = "电池状态：读取中...";
            card.Controls.Add(_batteryLabel);

            _powerBadgeLabel = new Label();
            _powerBadgeLabel.Location = P(290, 12);
            _powerBadgeLabel.Size = SZ(122, 48);
            _powerBadgeLabel.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold, GraphicsUnit.Point);
            _powerBadgeLabel.TextAlign = ContentAlignment.MiddleCenter;
            _powerBadgeLabel.BackColor = Color.FromArgb(241, 245, 249);
            _powerBadgeLabel.ForeColor = Color.FromArgb(71, 85, 105);
            _powerBadgeLabel.Text = "-- W";
            card.Controls.Add(_powerBadgeLabel);

            _limitLabel = new Label();
            _limitLabel.Location = P(12, 36);
            _limitLabel.Size = SZ(274, 24);
            _limitLabel.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
            _limitLabel.ForeColor = Color.FromArgb(15, 23, 42);
            _limitLabel.Text = "当前阈值：--";
            card.Controls.Add(_limitLabel);

            _telemetryLabel = new Label();
            _telemetryLabel.Location = P(12, 66);
            _telemetryLabel.Size = SZ(400, 22);
            _telemetryLabel.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _telemetryLabel.ForeColor = Color.FromArgb(71, 85, 105);
            _telemetryLabel.Text = "散热监控：风扇读取中... | CPU --°C  电池 --°C";
            card.Controls.Add(_telemetryLabel);

            // --- 充电快捷档位（50% / 自定义 / 100%） ---
            SettingsStore.GetCustomLimit(out _customLower, out _customUpper);

            Label presetsTitle = new Label();
            presetsTitle.Location = P(14, 122);
            presetsTitle.Size = SZ(200, 20);
            presetsTitle.ForeColor = Color.FromArgb(51, 65, 85);
            presetsTitle.Text = "充电阈值快捷档位";
            Controls.Add(presetsTitle);

            _preset50Btn = CreateFlatButton("50% 护电", P(14, 146), SZ(136, 32));
            _preset50Btn.Click += delegate { ApplyThreshold(45, 50); };
            Controls.Add(_preset50Btn);

            _presetCustomBtn = CreateFlatButton(FormatCustomLabel(), P(158, 146), SZ(136, 32));
            _presetCustomBtn.Click += delegate { ApplyThreshold(_customLower, _customUpper); };
            Controls.Add(_presetCustomBtn);

            _preset100Btn = CreateFlatButton("100% 充满", P(302, 146), SZ(136, 32));
            _preset100Btn.Click += delegate { ApplyThreshold(95, 100); };
            Controls.Add(_preset100Btn);

            // --- 自定义充电阈值 ---
            Label lowerLbl = new Label();
            lowerLbl.Location = P(14, 192);
            lowerLbl.Size = SZ(44, 22);
            lowerLbl.Text = "开始:";
            Controls.Add(lowerLbl);

            _lowerInput = new NumericUpDown();
            _lowerInput.Location = P(58, 189);
            _lowerInput.Size = SZ(62, 24);
            _lowerInput.Minimum = 40;
            _lowerInput.Maximum = 99;
            _lowerInput.Value = 75;
            _lowerInput.Enabled = false;
            Controls.Add(_lowerInput);

            Label upperLbl = new Label();
            upperLbl.Location = P(134, 192);
            upperLbl.Size = SZ(44, 22);
            upperLbl.Text = "停止:";
            Controls.Add(upperLbl);

            _upperInput = new NumericUpDown();
            _upperInput.Location = P(178, 189);
            _upperInput.Size = SZ(62, 24);
            _upperInput.Minimum = 45;
            _upperInput.Maximum = 100;
            _upperInput.Value = 80;
            _upperInput.ValueChanged += OnUpperChanged;
            Controls.Add(_upperInput);

            _autoLowerCheck = new CheckBox();
            _autoLowerCheck.Location = P(252, 190);
            _autoLowerCheck.Size = SZ(130, 24);
            _autoLowerCheck.Text = "自动下限(-5%)";
            _autoLowerCheck.Checked = true;
            _autoLowerCheck.CheckedChanged += OnAutoLowerChanged;
            Controls.Add(_autoLowerCheck);

            _applyButton = new Button();
            _applyButton.Location = P(14, 224);
            _applyButton.Size = SZ(206, 32);
            _applyButton.Text = "应用充电阈值";
            _applyButton.FlatStyle = FlatStyle.Flat;
            _applyButton.FlatAppearance.BorderSize = 0;
            _applyButton.BackColor = Color.FromArgb(37, 99, 235);
            _applyButton.ForeColor = Color.White;
            _applyButton.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            _applyButton.Cursor = Cursors.Hand;
            _applyButton.Click += OnApplyClicked;
            Controls.Add(_applyButton);

            _refreshButton = CreateFlatButton("刷新全部状态", P(232, 224), SZ(206, 32));
            _refreshButton.Click += delegate { RefreshState(); };
            Controls.Add(_refreshButton);

            // --- 硬件快捷控制面板（纯 WMI） ---
            Panel hwPanel = new Panel();
            hwPanel.Location = P(14, 270);
            hwPanel.Size = SZ(424, 136);
            hwPanel.BackColor = Color.White;
            hwPanel.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(hwPanel);

            Label hwTitle = new Label();
            hwTitle.Location = P(12, 8);
            hwTitle.Size = SZ(260, 20);
            hwTitle.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            hwTitle.ForeColor = Color.FromArgb(30, 41, 59);
            hwTitle.Text = "主板硬件快捷控制（纯 WMI 零驱动）";
            hwPanel.Controls.Add(hwTitle);

            // 行1：性能模式
            Label perfLbl = new Label();
            perfLbl.Location = P(12, 39);
            perfLbl.Size = SZ(96, 22);
            perfLbl.ForeColor = Color.FromArgb(51, 65, 85);
            perfLbl.Text = "性能模式：";
            hwPanel.Controls.Add(perfLbl);

            _balancedBtn = CreateFlatButton("平衡模式", P(112, 34), SZ(142, 28));
            _balancedBtn.Click += delegate { ApplyTurboMode(false); };
            hwPanel.Controls.Add(_balancedBtn);

            _turboBtn = CreateFlatButton("高能模式 (需插电)", P(264, 34), SZ(146, 28));
            _turboBtn.Click += delegate { ApplyTurboMode(true); };
            hwPanel.Controls.Add(_turboBtn);

            // 行2：Fn 锁
            Label fnLbl = new Label();
            fnLbl.Location = P(12, 73);
            fnLbl.Size = SZ(96, 22);
            fnLbl.ForeColor = Color.FromArgb(51, 65, 85);
            fnLbl.Text = "Fn 键模式：";
            hwPanel.Controls.Add(fnLbl);

            _fnHotkeysBtn = CreateFlatButton("热键优先 (亮度/音量)", P(112, 68), SZ(142, 28));
            _fnHotkeysBtn.Click += delegate { ApplyFnLock(false); };
            hwPanel.Controls.Add(_fnHotkeysBtn);

            _fnStandardBtn = CreateFlatButton("F1-F12 优先", P(264, 68), SZ(146, 28));
            _fnStandardBtn.Click += delegate { ApplyFnLock(true); };
            hwPanel.Controls.Add(_fnStandardBtn);

            // 行3：键盘背光自动熄灭时长
            Label kbdLbl = new Label();
            kbdLbl.Location = P(12, 106);
            kbdLbl.Size = SZ(96, 22);
            kbdLbl.ForeColor = Color.FromArgb(51, 65, 85);
            kbdLbl.Text = "背光自动熄灭：";
            hwPanel.Controls.Add(kbdLbl);

            _kbdTimeoutCombo = new ComboBox();
            _kbdTimeoutCombo.Location = P(112, 102);
            _kbdTimeoutCombo.Size = SZ(186, 24);
            _kbdTimeoutCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _kbdTimeoutCombo.Items.AddRange(new object[]
            {
                "15 秒",
                "30 秒",
                "1 分钟 (60秒)",
                "5 分钟 (300秒)",
                "不自动熄灭 (常亮)"
            });
            _kbdTimeoutCombo.SelectedIndex = 0;
            hwPanel.Controls.Add(_kbdTimeoutCombo);

            _kbdApplyBtn = CreateFlatButton("设置背光", P(308, 100), SZ(102, 26));
            _kbdApplyBtn.Click += OnKbdApplyClicked;
            hwPanel.Controls.Add(_kbdApplyBtn);

            // --- 底部自启与睡眠补写 ---
            _autoStartCheck = new CheckBox();
            _autoStartCheck.Location = P(14, 420);
            _autoStartCheck.Size = SZ(206, 22);
            _autoStartCheck.Text = "开机自启（托盘无弹窗）";
            _autoStartCheck.CheckedChanged += OnAutoStartChanged;
            Controls.Add(_autoStartCheck);

            _reapplySleepCheck = new CheckBox();
            _reapplySleepCheck.Location = P(232, 420);
            _reapplySleepCheck.Size = SZ(206, 22);
            _reapplySleepCheck.Text = "睡眠唤醒后自动补写阈值";
            _reapplySleepCheck.CheckedChanged += OnReapplySleepChanged;
            Controls.Add(_reapplySleepCheck);

            _statusNoteLabel = new Label();
            _statusNoteLabel.Location = P(14, 452);
            _statusNoteLabel.Size = SZ(424, 22);
            _statusNoteLabel.Font = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular, GraphicsUnit.Point);
            _statusNoteLabel.ForeColor = Color.FromArgb(100, 116, 139);
            _statusNoteLabel.Text = "直连主板 ACPI-WMI，零后台服务、零额外驱动。";
            Controls.Add(_statusNoteLabel);

            // --- 系统托盘菜单 ---
            _trayMenu = new ContextMenuStrip();
            _trayStatusItem = new ToolStripMenuItem("当前阈值: --");
            _trayStatusItem.Enabled = false;
            _trayMenu.Items.Add(_trayStatusItem);
            _trayMenu.Items.Add(new ToolStripSeparator());

            _trayPreset50Item = new ToolStripMenuItem("50% 护电");
            _trayPreset50Item.Click += delegate { ApplyThreshold(45, 50); };
            _trayMenu.Items.Add(_trayPreset50Item);

            _trayPresetCustomItem = new ToolStripMenuItem(FormatCustomLabel());
            _trayPresetCustomItem.Click += delegate { ApplyThreshold(_customLower, _customUpper); };
            _trayMenu.Items.Add(_trayPresetCustomItem);

            _trayPreset100Item = new ToolStripMenuItem("100% 充满");
            _trayPreset100Item.Click += delegate { ApplyThreshold(95, 100); };
            _trayMenu.Items.Add(_trayPreset100Item);

            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayTurboItem = new ToolStripMenuItem("高能模式 (需插电)");
            _trayTurboItem.Click += delegate { ApplyTurboMode(!_currentTurboOn); };
            _trayMenu.Items.Add(_trayTurboItem);

            _trayFnLockItem = new ToolStripMenuItem("Fn 锁：F1-F12 优先");
            _trayFnLockItem.Click += delegate { ApplyFnLock(!_currentFnStandard); };
            _trayMenu.Items.Add(_trayFnLockItem);

            _trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem openItem = new ToolStripMenuItem("打开控制面板");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowFromTray(); };
            _trayMenu.Items.Add(openItem);

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出程序");
            exitItem.Click += delegate
            {
                _allowClose = true;
                Close();
            };
            _trayMenu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "荣耀/华为硬件控制";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += OnTrayMouseClick;
            _trayIcon.DoubleClick += delegate { ShowFromTray(); };

            UpdateIcon(80, false);

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = 1500;
            _pollTimer.Tick += delegate { RefreshLiveMetrics(); };
            if (!startHidden) _pollTimer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            StartShowListenerThread();

            LoadInitialOptions();
            RefreshState();
        }

        private Button CreateFlatButton(string text, Point loc, Size sz)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = loc;
            btn.Size = sz;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btn.BackColor = Color.White;
            btn.ForeColor = Color.FromArgb(15, 23, 42);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void SetToggleHighlight(Button btn, bool active)
        {
            btn.BackColor = active ? Color.FromArgb(219, 234, 254) : Color.White;
            btn.ForeColor = active ? Color.FromArgb(29, 78, 216) : Color.FromArgb(15, 23, 42);
            btn.FlatAppearance.BorderColor = active ? Color.FromArgb(147, 197, 253) : Color.FromArgb(203, 213, 225);
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && value)
            {
                _startHidden = false;
                if (!IsHandleCreated) CreateHandle();
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_pollTimer != null)
            {
                // 窗口可见时 1.5 秒实时刷新；缩到托盘后彻底停表，0 轮询零占用
                if (Visible)
                {
                    _pollTimer.Start();
                }
                else
                {
                    _pollTimer.Stop();
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _pollTimer.Stop();
            _pollTimer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentTrayIcon != null)
            {
                _currentTrayIcon.Dispose();
                _currentTrayIcon = null;
            }

            base.OnFormClosing(e);
        }

        private void StartShowListenerThread()
        {
            if (_showEvent == null) return;
            Thread listener = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        _showEvent.WaitOne();
                        if (IsDisposed) break;
                        BeginInvoke((Action)ShowFromTray);
                    }
                    catch
                    {
                        break;
                    }
                }
            });
            listener.IsBackground = true;
            listener.Start();
        }

        private void LoadInitialOptions()
        {
            _suppressEvents = true;
            try
            {
                _reapplySleepCheck.Checked = SettingsStore.GetReapplyAfterSleep();
                try
                {
                    _autoStartCheck.Checked = TaskSchedulerHelper.IsAutoStartEnabled();
                }
                catch
                {
                    _autoStartCheck.Checked = false;
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void ShowFromTray()
        {
            _startHidden = false;
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            RefreshState();
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (Visible && WindowState != FormWindowState.Minimized)
                {
                    Hide();
                }
                else
                {
                    ShowFromTray();
                }
            }
        }

        private void OnUpperChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            if (_autoLowerCheck.Checked)
            {
                _lowerInput.Value = Math.Max(40, (int)_upperInput.Value - 5);
            }
        }

        private void OnAutoLowerChanged(object sender, EventArgs e)
        {
            _lowerInput.Enabled = !_autoLowerCheck.Checked;
            if (_autoLowerCheck.Checked)
            {
                _lowerInput.Value = Math.Max(40, (int)_upperInput.Value - 5);
            }
        }

        private string FormatCustomLabel()
        {
            return string.Format("自定义 ({0}%)", _customUpper);
        }

        private void OnApplyClicked(object sender, EventArgs e)
        {
            int lower = (int)_lowerInput.Value;
            int upper = (int)_upperInput.Value;

            string err;
            if (!WmiBatteryClient.ValidateThresholds(lower, upper, out err))
            {
                SetStatusNote(err, true);
                return;
            }

            if (upper != 50 && upper != 100)
            {
                _customLower = (byte)lower;
                _customUpper = (byte)upper;
                SettingsStore.SaveCustomLimit(_customLower, _customUpper);
                string lbl = FormatCustomLabel();
                _presetCustomBtn.Text = lbl;
                _trayPresetCustomItem.Text = lbl;
            }

            ApplyThreshold((byte)lower, (byte)upper);
        }

        private void ApplyTurboMode(bool enable)
        {
            try
            {
                WmiBatteryClient.SetTurboMode(enable);
                RefreshHardwareControls();
                SetStatusNote(enable ? "已切换为高能模式（若未插电主板会自动保持平衡）。" : "已切换为平衡模式。", false);
            }
            catch (Exception ex)
            {
                SetStatusNote(WmiBatteryClient.FormatFriendlyError(ex), true);
            }
        }

        private void ApplyFnLock(bool standardFKeysFirst)
        {
            try
            {
                WmiBatteryClient.SetFnLock(standardFKeysFirst);
                RefreshHardwareControls();
                SetStatusNote(standardFKeysFirst ? "Fn 键已切换为：F1-F12 优先。" : "Fn 键已切换为：热键优先（亮度/音量）。", false);
            }
            catch (Exception ex)
            {
                SetStatusNote(WmiBatteryClient.FormatFriendlyError(ex), true);
            }
        }

        private void OnKbdApplyClicked(object sender, EventArgs e)
        {
            int idx = _kbdTimeoutCombo.SelectedIndex;
            if (idx < 0 || idx >= _kbdTimeoutValues.Length) return;
            int sec = _kbdTimeoutValues[idx];

            try
            {
                WmiBatteryClient.SetKeyboardBacklightTimeout(sec);
                RefreshHardwareControls();
                SetStatusNote(sec == 0 ? "键盘背光已设为：不自动熄灭。" : string.Format("键盘背光自动熄灭已设为：{0} 秒。", sec), false);
            }
            catch (Exception ex)
            {
                SetStatusNote(WmiBatteryClient.FormatFriendlyError(ex), true);
            }
        }

        private void OnAutoStartChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            try
            {
                TaskSchedulerHelper.SetAutoStart(_autoStartCheck.Checked, Application.ExecutablePath);
                SetStatusNote(
                    _autoStartCheck.Checked
                        ? "已添加到任务计划程序（开机自动静默到托盘）。"
                        : "已取消开机自启。",
                    false);
            }
            catch (Exception ex)
            {
                _suppressEvents = true;
                _autoStartCheck.Checked = !_autoStartCheck.Checked;
                _suppressEvents = false;
                SetStatusNote(ex.Message, true);
            }
        }

        private void OnReapplySleepChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            SettingsStore.SetReapplyAfterSleep(_reapplySleepCheck.Checked);
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume || !_reapplySleepCheck.Checked) return;

            BeginInvoke((Action)delegate
            {
                byte lower;
                byte upper;
                if (SettingsStore.TryGetLastLimit(out lower, out upper))
                {
                    try
                    {
                        ChargeLimit current = WmiBatteryClient.GetLimit();
                        if (current.Lower != lower || current.Upper != upper)
                        {
                            WmiBatteryClient.SetLimit(lower, upper);
                        }
                    }
                    catch
                    {
                    }
                }
                RefreshState();
            });
        }

        private void ApplyThreshold(byte lower, byte upper)
        {
            try
            {
                ChargeLimit updated = WmiBatteryClient.SetLimit(lower, upper);
                SettingsStore.SaveLastLimit(updated.Lower, updated.Upper);
                UpdateLimitDisplay(updated);
                string protoName = updated.Protocol == WmiProtocol.Classic ? "经典 EC(0x10)" : "双协议同步(0x10+0x15)";
                SetStatusNote(string.Format("已生效：充至 {1}% 停止，低于 {0}% 补电 [{2}]", updated.Lower, updated.Upper, protoName), false);
                RefreshLiveMetrics();
            }
            catch (Exception ex)
            {
                UpdateIcon(-1, true);
                SetStatusNote(WmiBatteryClient.FormatFriendlyError(ex), true);
            }
        }

        private void RefreshLiveMetrics()
        {
            BatteryPowerStatus power = WmiBatteryClient.GetBatteryPowerStatus();
            if (power.Available && power.Percent >= 0)
            {
                string state;
                if (power.OnAc)
                {
                    if (power.IsCharging)
                    {
                        state = "已接电源，充电中";
                        _powerBadgeLabel.Text = power.HasRate ? string.Format("+{0:0.0} W", power.RateWatts) : "充电中";
                        _powerBadgeLabel.BackColor = Color.FromArgb(220, 252, 231);
                        _powerBadgeLabel.ForeColor = Color.FromArgb(21, 128, 61);
                    }
                    else
                    {
                        state = "已接电源，已停充";
                        _powerBadgeLabel.Text = "0.0 W";
                        _powerBadgeLabel.BackColor = Color.FromArgb(241, 245, 249);
                        _powerBadgeLabel.ForeColor = Color.FromArgb(71, 85, 105);
                    }
                }
                else
                {
                    state = "使用电池";
                    _powerBadgeLabel.Text = power.HasRate ? string.Format("{0:0.0} W", power.RateWatts) : "放电中";
                    _powerBadgeLabel.BackColor = Color.FromArgb(254, 243, 199);
                    _powerBadgeLabel.ForeColor = Color.FromArgb(180, 83, 9);
                }
                _batteryLabel.Text = string.Format("电池状态：{0}%（{1}）", power.Percent, state);
            }
            else
            {
                _batteryLabel.Text = "电池状态：无法获取";
                _powerBadgeLabel.Text = "-- W";
                _powerBadgeLabel.BackColor = Color.FromArgb(241, 245, 249);
                _powerBadgeLabel.ForeColor = Color.FromArgb(100, 116, 139);
            }

            // 仅在窗口可见时轮询风扇转速与传感器温度
            if (Visible)
            {
                HardwareTelemetry t = WmiBatteryClient.GetTelemetry();
                string f1 = t.HasFan1 ? (t.Fan1Rpm + " RPM") : "--";
                string f2 = t.HasFan2 ? (t.Fan2Rpm + " RPM") : "--";
                string ct = t.HasCpuTemp ? (t.CpuTemp + "°C") : "--";
                string bt = t.HasBatTemp ? (t.BatTemp + "°C") : "--";
                _telemetryLabel.Text = string.Format("散热监控：主扇 {0} / 副扇 {1}  |  CPU {2}  电池 {3}", f1, f2, ct, bt);
            }
        }

        private void RefreshHardwareControls()
        {
            HardwareControlState s = WmiBatteryClient.GetHardwareControls();

            _balancedBtn.Enabled = s.HasTurbo;
            _turboBtn.Enabled = s.HasTurbo;
            _trayTurboItem.Enabled = s.HasTurbo;
            if (s.HasTurbo)
            {
                _currentTurboOn = s.TurboOn;
                SetToggleHighlight(_balancedBtn, !s.TurboOn);
                SetToggleHighlight(_turboBtn, s.TurboOn);
                _trayTurboItem.Checked = s.TurboOn;
            }

            _fnHotkeysBtn.Enabled = s.HasFnLock;
            _fnStandardBtn.Enabled = s.HasFnLock;
            _trayFnLockItem.Enabled = s.HasFnLock;
            if (s.HasFnLock)
            {
                _currentFnStandard = s.FnIsStandardFKeys;
                SetToggleHighlight(_fnHotkeysBtn, !s.FnIsStandardFKeys);
                SetToggleHighlight(_fnStandardBtn, s.FnIsStandardFKeys);
                _trayFnLockItem.Checked = s.FnIsStandardFKeys;
            }

            _kbdTimeoutCombo.Enabled = s.HasKbdTimeout;
            _kbdApplyBtn.Enabled = s.HasKbdTimeout;
            if (s.HasKbdTimeout)
            {
                int bestIdx = 0;
                for (int i = 0; i < _kbdTimeoutValues.Length; i++)
                {
                    if (_kbdTimeoutValues[i] == s.KbdTimeoutSeconds)
                    {
                        bestIdx = i;
                        break;
                    }
                }
                _kbdTimeoutCombo.SelectedIndex = bestIdx;
            }
        }

        private void RefreshState()
        {
            RefreshLiveMetrics();
            RefreshHardwareControls();
            try
            {
                ChargeLimit limit = WmiBatteryClient.GetLimit();
                SettingsStore.SaveLastLimit(limit.Lower, limit.Upper);
                UpdateLimitDisplay(limit);
                string protoName = limit.Protocol == WmiProtocol.Classic ? "经典 EC(0x11)" : "智能模式(0x16)";
                SetStatusNote("BIOS WMI 就绪 [" + protoName + "]。", false);
            }
            catch (Exception ex)
            {
                _limitLabel.Text = "当前阈值：读取失败";
                _trayStatusItem.Text = "当前阈值: 读取失败";
                UpdateIcon(-1, true);
                SetStatusNote(WmiBatteryClient.FormatFriendlyError(ex), true);
            }
        }

        private void UpdateLimitDisplay(ChargeLimit limit)
        {
            _limitLabel.Text = string.Format("当前阈值：{0}% 开始  /  {1}% 停止", limit.Lower, limit.Upper);
            _trayStatusItem.Text = string.Format("当前阈值: {0}% ~ {1}%", limit.Lower, limit.Upper);
            _trayIcon.Tag = limit;

            _suppressEvents = true;
            try
            {
                int clampedUpper = Math.Max(45, Math.Min(100, (int)limit.Upper));
                int clampedLower = Math.Max(40, Math.Min(99, (int)limit.Lower));
                _upperInput.Value = clampedUpper;
                _lowerInput.Value = clampedLower;
                _autoLowerCheck.Checked = (clampedLower == Math.Max(40, clampedUpper - 5));
                _lowerInput.Enabled = !_autoLowerCheck.Checked;
            }
            finally
            {
                _suppressEvents = false;
            }

            bool is50 = (limit.Upper == 50);
            bool is100 = (limit.Upper == 100);
            bool isCustom = (!is50 && !is100);
            if (isCustom && (_customUpper != limit.Upper || _customLower != limit.Lower))
            {
                _customLower = limit.Lower;
                _customUpper = limit.Upper;
                SettingsStore.SaveCustomLimit(_customLower, _customUpper);
                string lbl = FormatCustomLabel();
                _presetCustomBtn.Text = lbl;
                _trayPresetCustomItem.Text = lbl;
            }

            SetToggleHighlight(_preset50Btn, is50);
            SetToggleHighlight(_presetCustomBtn, isCustom);
            SetToggleHighlight(_preset100Btn, is100);
            _trayPreset50Item.Checked = is50;
            _trayPresetCustomItem.Checked = isCustom;
            _trayPreset100Item.Checked = is100;

            UpdateIcon(limit.Upper, false);
            UpdateTrayTooltip(limit);
        }

        private void UpdateTrayTooltip(ChargeLimit limit)
        {
            string tip = string.Format("充电上限 {1}% (下限 {0}%)", limit.Lower, limit.Upper);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;
        }

        private void UpdateIcon(int upperPercent, bool hasError)
        {
            Icon nextIcon = TrayIconRenderer.CreateBadgeIcon(upperPercent, hasError);
            Icon prevIcon = _currentTrayIcon;
            _currentTrayIcon = nextIcon;
            _trayIcon.Icon = nextIcon;
            Icon = nextIcon;
            if (prevIcon != null) prevIcon.Dispose();
        }

        private void SetStatusNote(string message, bool isError)
        {
            _statusNoteLabel.ForeColor = isError ? Color.FromArgb(185, 28, 28) : Color.FromArgb(100, 116, 139);
            _statusNoteLabel.Text = message;
        }

        private Point P(int x, int y)
        {
            return new Point((int)Math.Round(x * _dpiScale), (int)Math.Round(y * _dpiScale));
        }

        private Size SZ(int w, int h)
        {
            return new Size((int)Math.Round(w * _dpiScale), (int)Math.Round(h * _dpiScale));
        }
    }
}
