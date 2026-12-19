using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CctvTiler
{
    internal sealed class PresetItem
    {
        public readonly string Id;
        public readonly string Name;

        public PresetItem(string id, string name) { Id = id; Name = name; }
        public override string ToString() { return Name; }
    }

    internal sealed class KindItem
    {
        public readonly string Code;
        public readonly string Label;

        public KindItem(string code, string label) { Code = code; Label = label; }
        public override string ToString() { return Label; }
    }

    internal sealed class MainForm : Form
    {
        private const int HeaderHeight = 64;

        private readonly string _settingsPath;
        private TilerSettings _settings;
        private string _loadError;
        private bool _corrupt;
        private bool _loading;
        private bool _inLayout;
        private bool _inTick;
        private bool _engineErrorShown;
        private bool _balloonShown;
        private bool _corruptDialogShown;
        private bool _reallyExit;
        private readonly TilingEngine _engine = new TilingEngine();
        private readonly Timer _timer = new Timer();
        private Icon _appIcon;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayOpen, _trayFit, _trayAuto, _trayExit;

        private Panel _header, _content, _fitCard, _powerCard, _presetCard, _exclusionCard;
        private Label _lblTitle, _lblSubtitle;
        private Label _lblFitTitle, _lblFitState, _lblFit;
        private Button _btnFit;
        private Label _lblPowerTitle, _lblPower;
        private Button _btnPower;
        private Label _lblPresetTitle, _lblPresetDesc, _lblPresetHint;
        private ComboBox _comboPreset;
        private Button _btnNewPreset;
        private Label _lblExclTitle, _lblExclHint;
        private ComboBox _comboKind;
        private TextBox _txtExclusion;
        private Button _btnAdd;
        private Panel _exclList;
        private Label _lblStatus;

        public MainForm(string settingsPath)
        {
            _settingsPath = settingsPath;
            Text = L.T("CCTV Window Manager");
            ClientSize = new Size(600, 740);
            MinimumSize = new Size(540, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            _appIcon = Ui.LoadAppIcon();
            Icon = _appIcon;

            LoadInitialSettings();
            BuildUi();
            BuildTray();
            ApplyUiFromSettings();

            _engine.Settings = _settings;
            _engine.TickRequested += EngineTickSafe;
            _timer.Interval = 350;
            _timer.Tick += delegate { EngineTickSafe(); };
            _timer.Start();
        }

        private void LoadInitialSettings()
        {
            TilerSettings s;
            string err;
            bool corrupt;
            if (TilerCore.TryLoadSettings(_settingsPath, out s, out err, out corrupt))
            {
                _settings = s;
                _corrupt = false;
                _loadError = null;
                try
                {
                    TilerCore.SaveSettings(_settingsPath, _settings);
                }
                catch (Exception ex)
                {
                    _loadError = ex.Message;
                }
            }
            else
            {
                _settings = TilerCore.DefaultSettings();
                _settings.Enabled = false;
                _corrupt = true;
                _loadError = err ?? "";
            }
        }

        // -- construction --------------------------------------------------

        private void BuildUi()
        {
            _header = new Panel();
            _header.BackColor = Color.White;
            Controls.Add(_header);

            _lblTitle = Ui.MakeLabel(L.T("CCTV Window Manager"), 16.5f, true, Ui.DarkText);
            _lblTitle.Location = new Point(18, 12);
            _header.Controls.Add(_lblTitle);

            _lblSubtitle = Ui.MakeLabel(L.T("CCTV-style window tiling for Windows"), 9f, false, Ui.GrayText);
            _lblSubtitle.Location = new Point(19, 39);
            _header.Controls.Add(_lblSubtitle);

            _content = new Panel();
            _content.BackColor = Color.White;
            _content.AutoScroll = true;
            Controls.Add(_content);

            // Fit card
            _fitCard = MakeCard();
            _lblFitTitle = Ui.MakeLabel(L.T("Fit into tiles"), 11.5f, true, Ui.DarkText);
            _fitCard.Controls.Add(_lblFitTitle);
            _lblFitState = Ui.MakeLabel("", 10f, true, Ui.Green);
            _lblFitState.AutoSize = false;
            _lblFitState.TextAlign = ContentAlignment.MiddleRight;
            _fitCard.Controls.Add(_lblFitState);
            _btnFit = Ui.FlatButton("");
            _btnFit.Click += delegate { ToggleFit(); };
            _fitCard.Controls.Add(_btnFit);
            _lblFit = Ui.MakeLabel("", 8.5f, false, Ui.GrayText);
            _lblFit.AutoSize = false;
            _fitCard.Controls.Add(_lblFit);

            // Power card
            _powerCard = MakeCard();
            _lblPowerTitle = Ui.MakeLabel(L.T("Automatic tiling"), 11.5f, true, Ui.DarkText);
            _powerCard.Controls.Add(_lblPowerTitle);
            _lblPower = Ui.MakeLabel("", 8.5f, false, Ui.Green);
            _powerCard.Controls.Add(_lblPower);
            _btnPower = Ui.FlatButton("");
            _btnPower.Click += delegate { ToggleAuto(); };
            _powerCard.Controls.Add(_btnPower);

            // Preset card
            _presetCard = MakeCard();
            _lblPresetTitle = Ui.MakeLabel(L.T("Layout (preset)"), 11.5f, true, Ui.DarkText);
            _presetCard.Controls.Add(_lblPresetTitle);
            _comboPreset = new ComboBox();
            _comboPreset.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboPreset.FlatStyle = FlatStyle.System;
            _comboPreset.Font = new Font("Segoe UI", 9.5f);
            _comboPreset.SelectedIndexChanged += OnPresetChanged;
            _presetCard.Controls.Add(_comboPreset);
            _btnNewPreset = Ui.FlatButton(L.T("New preset…"));
            _btnNewPreset.BackColor = Ui.ButtonOff;
            _btnNewPreset.ForeColor = Ui.DarkText;
            _btnNewPreset.FlatAppearance.MouseOverBackColor = Ui.ButtonOffHover;
            _btnNewPreset.Font = new Font("Segoe UI", 9f);
            _btnNewPreset.Click += delegate { ShowNewPresetDialog(); };
            _presetCard.Controls.Add(_btnNewPreset);
            _lblPresetDesc = Ui.MakeLabel("", 9f, false, Ui.DarkText);
            _lblPresetDesc.AutoSize = false;
            _presetCard.Controls.Add(_lblPresetDesc);
            _lblPresetHint = Ui.MakeLabel(L.T("The layout is chosen automatically for any window count from 2 to 9."), 8.5f, false, Ui.GrayText);
            _lblPresetHint.AutoSize = false;
            _presetCard.Controls.Add(_lblPresetHint);

            // Exclusion card
            _exclusionCard = MakeCard();
            _lblExclTitle = Ui.MakeLabel(L.T("Never tile"), 11.5f, true, Ui.DarkText);
            _exclusionCard.Controls.Add(_lblExclTitle);
            _lblExclHint = Ui.MakeLabel(L.T("These windows are never tiled automatically."), 8.5f, false, Ui.GrayText);
            _lblExclHint.AutoSize = false;
            _exclusionCard.Controls.Add(_lblExclHint);

            _comboKind = new ComboBox();
            _comboKind.DropDownStyle = ComboBoxStyle.DropDownList;
            _comboKind.FlatStyle = FlatStyle.System;
            _comboKind.Font = new Font("Segoe UI", 9f);
            _comboKind.Items.Add(new KindItem("class", L.T("Window class")));
            _comboKind.Items.Add(new KindItem("title", L.T("Title contains")));
            _comboKind.Items.Add(new KindItem("app", L.T("Application id")));
            _comboKind.SelectedIndex = 0;
            _exclusionCard.Controls.Add(_comboKind);

            _txtExclusion = new TextBox();
            _txtExclusion.Font = new Font("Segoe UI", 9.5f);
            _txtExclusion.HandleCreated += delegate
            {
                Win32.SetCueBanner(_txtExclusion.Handle, L.T("for example: chrome.exe, notepad, Chrome_WidgetWin_1"));
            };
            _txtExclusion.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { AddExclusionFromEntry(); e.SuppressKeyPress = true; }
            };
            _exclusionCard.Controls.Add(_txtExclusion);

            _btnAdd = Ui.FlatButton(L.T("Add"));
            _btnAdd.BackColor = Ui.Green;
            _btnAdd.ForeColor = Color.White;
            _btnAdd.FlatAppearance.MouseOverBackColor = Ui.GreenHover;
            _btnAdd.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnAdd.Click += delegate { AddExclusionFromEntry(); };
            _exclusionCard.Controls.Add(_btnAdd);

            _exclList = new Panel();
            _exclList.BackColor = Color.White;
            _exclList.BorderStyle = BorderStyle.FixedSingle;
            _exclList.AutoScroll = true;
            _exclusionCard.Controls.Add(_exclList);

            _lblStatus = new Label();
            _lblStatus.AutoSize = false;
            _lblStatus.Font = new Font("Segoe UI", 9f);
            _lblStatus.ForeColor = Ui.Green;
            _lblStatus.Text = "";
            _content.Controls.Add(_lblStatus);

            if (_corrupt)
            {
                _lblStatus.Text = L.F("Settings file is corrupt; it was not changed: %s", _loadError ?? "");
                _lblStatus.ForeColor = Ui.Red;
            }
            else if (!string.IsNullOrEmpty(_loadError))
            {
                _lblStatus.Text = L.F("Could not write the settings file: %s", _loadError);
                _lblStatus.ForeColor = Ui.Red;
            }
        }

        private Panel MakeCard()
        {
            Panel p = new Panel();
            p.BackColor = Ui.CardBack;
            _content.Controls.Add(p);
            return p;
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayOpen = new ToolStripMenuItem("Open CCTV Tiler");
            _trayOpen.Font = new Font(_trayOpen.Font, FontStyle.Bold);
            _trayOpen.Click += delegate { ShowMainWindow(); };
            _trayMenu.Items.Add(_trayOpen);
            _trayMenu.Items.Add(new ToolStripSeparator());

            _trayFit = new ToolStripMenuItem("Fit into tiles");
            _trayFit.Click += delegate { ToggleFit(); };
            _trayMenu.Items.Add(_trayFit);

            _trayAuto = new ToolStripMenuItem("Automatic tiling");
            _trayAuto.Click += delegate { ToggleAuto(); };
            _trayMenu.Items.Add(_trayAuto);
            _trayMenu.Items.Add(new ToolStripSeparator());

            _trayExit = new ToolStripMenuItem("Exit");
            _trayExit.Click += delegate
            {
                _reallyExit = true;
                Close();
            };
            _trayMenu.Items.Add(_trayExit);

            _tray = new NotifyIcon();
            _tray.Icon = _appIcon;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.Visible = true;
            _tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowMainWindow();
            };
            _tray.DoubleClick += delegate { ShowMainWindow(); };
        }

        // -- layout --------------------------------------------------------

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        private void LayoutAll()
        {
            if (_inLayout || _header == null || _content == null) return;
            _inLayout = true;
            try
            {
                _header.Bounds = new Rectangle(0, 0, ClientSize.Width, HeaderHeight);
                _content.Bounds = new Rectangle(0, HeaderHeight, ClientSize.Width, Math.Max(0, ClientSize.Height - HeaderHeight));

                int scrollW = _content.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
                int cardW = Math.Max(420, _content.ClientSize.Width - 36 - scrollW);
                int x = 18;
                int y = 12;

                // Fit card
                int fitTextH = Math.Max(24, Ui.MeasureHeight(_lblFit.Text, _lblFit.Font, cardW - 28));
                int fitH = 88 + fitTextH + 12;
                _fitCard.Bounds = new Rectangle(x, y, cardW, fitH);
                _lblFitTitle.Location = new Point(14, 12);
                _lblFitState.Bounds = new Rectangle(cardW - 14 - 90, 12, 90, 22);
                _btnFit.Bounds = new Rectangle(14, 38, cardW - 28, 44);
                _lblFit.Bounds = new Rectangle(14, 88, cardW - 28, fitTextH);
                y += fitH + 12;

                // Power card
                int powerH = 74;
                _powerCard.Bounds = new Rectangle(x, y, cardW, powerH);
                _lblPowerTitle.Location = new Point(14, 12);
                _lblPower.Location = new Point(14, 38);
                _btnPower.Bounds = new Rectangle(cardW - 14 - 86, 21, 86, 32);
                y += powerH + 12;

                // Preset card (dynamic description heights)
                int innerW = cardW - 28;
                _lblPresetTitle.Location = new Point(14, 12);
                int presetBtnW = 128;
                int rowY = 36;
                int comboW = Math.Max(120, cardW - 14 - presetBtnW - 8 - 14);
                _comboPreset.Bounds = new Rectangle(14, rowY, comboW, 30);
                _btnNewPreset.Bounds = new Rectangle(cardW - 14 - presetBtnW, rowY, presetBtnW, 30);
                int descY = rowY + 38;
                int descH = Math.Max(20, Ui.MeasureHeight(_lblPresetDesc.Text, _lblPresetDesc.Font, innerW));
                _lblPresetDesc.Bounds = new Rectangle(14, descY, innerW, descH);
                int hintY = descY + descH + 2;
                int hintH = Math.Max(16, Ui.MeasureHeight(_lblPresetHint.Text, _lblPresetHint.Font, innerW));
                _lblPresetHint.Bounds = new Rectangle(14, hintY, innerW, hintH);
                int presetH = hintY + hintH + 12;
                _presetCard.Bounds = new Rectangle(x, y, cardW, presetH);
                y += presetH + 12;

                // Exclusion card
                _lblExclTitle.Location = new Point(14, 12);
                int exHintY = 34;
                int exHintH = Math.Max(18, Ui.MeasureHeight(_lblExclHint.Text, _lblExclHint.Font, innerW));
                _lblExclHint.Bounds = new Rectangle(14, exHintY, innerW, exHintH);
                int entryY = exHintY + exHintH + 8;
                int entryH = 28;
                int kindW = 146;
                int addW = 74;
                _comboKind.Bounds = new Rectangle(14, entryY, kindW, entryH);
                _btnAdd.Bounds = new Rectangle(cardW - 14 - addW, entryY, addW, entryH);
                int textX = 14 + kindW + 8;
                int textW = Math.Max(80, cardW - 14 - addW - 8 - textX);
                _txtExclusion.Bounds = new Rectangle(textX, entryY + 1, textW, entryH - 2);
                int listY = entryY + entryH + 10;
                int listH = 132;
                _exclList.Bounds = new Rectangle(14, listY, innerW, listH);
                int exH = listY + listH + 14;
                _exclusionCard.Bounds = new Rectangle(x, y, cardW, exH);
                y += exH + 12;

                // Status line
                int statusH = 0;
                if (!string.IsNullOrEmpty(_lblStatus.Text))
                    statusH = Math.Max(18, Ui.MeasureHeight(_lblStatus.Text, _lblStatus.Font, cardW));
                _lblStatus.Bounds = new Rectangle(18, y, cardW, statusH);
                y += statusH + 18;

                _content.AutoScrollMinSize = new Size(0, y);
                LayoutExclusionRows();
            }
            finally
            {
                _inLayout = false;
            }
        }

        private void LayoutExclusionRows()
        {
            if (_exclList == null) return;
            int viewW = _exclList.ClientSize.Width - 2;
            if (_exclList.VerticalScroll.Visible) viewW -= SystemInformation.VerticalScrollBarWidth;
            int rowW = Math.Max(120, viewW);
            int idx = 0;
            foreach (Control c in _exclList.Controls)
            {
                Panel row = c as Panel;
                if (row == null || !(row.Tag is Exclusion)) continue;
                row.Location = new Point(0, 4 + idx * 38);
                row.Size = new Size(rowW, 36);
                if (row.Controls.Count >= 3)
                {
                    row.Controls[0].Bounds = new Rectangle(8, 3, Math.Max(40, rowW - 46), 17);
                    row.Controls[1].Bounds = new Rectangle(8, 20, Math.Max(40, rowW - 46), 15);
                    row.Controls[2].Bounds = new Rectangle(Math.Max(8, rowW - 36), 6, 28, 24);
                }
                idx++;
            }
            _exclList.AutoScrollMinSize = new Size(0, 6 + idx * 38);
        }

        // -- state -> UI ---------------------------------------------------

        private void ApplyUiFromSettings()
        {
            _loading = true;
            try
            {
                _engine.Settings = _settings;
                bool edit = !_corrupt;

                _btnFit.Enabled = edit;
                _btnFit.Text = L.T(_settings.Fit
                    ? "Fit into tiles: ON  —  click to turn off"
                    : "Fit into tiles: OFF  —  click to turn on");
                Ui.StyleOnOff(_btnFit, _settings.Fit, true);
                _lblFitState.Text = L.T(_settings.Fit ? "ON" : "OFF");
                _lblFitState.ForeColor = _settings.Fit ? Ui.Green : Ui.GrayText;
                _lblFit.Text = L.T(_settings.Fit
                    ? "Fit ON shows a live preview of each window scaled into its tile. Click a preview to use that window."
                    : "Every window fills its tile from edge to edge.");

                _btnPower.Enabled = edit;
                _btnPower.Text = L.T(_settings.Enabled ? "ON" : "OFF");
                Ui.StyleOnOff(_btnPower, _settings.Enabled, false);
                _lblPower.Text = L.T(_settings.Enabled
                    ? "On — windows are placed automatically"
                    : "Off — place windows by hand");
                _lblPower.ForeColor = _settings.Enabled ? Ui.Green : Ui.Red;

                _comboPreset.Items.Clear();
                List<Preset> presets = TilerCore.PresetsWithBuiltin(_settings);
                PresetItem selectedItem = null;
                foreach (Preset p in presets)
                {
                    if (p == null) continue;
                    PresetItem it = new PresetItem(p.Id, string.IsNullOrEmpty(p.Name) ? p.Id : p.Name);
                    _comboPreset.Items.Add(it);
                    if (p.Id == _settings.PresetId) selectedItem = it;
                }
                if (selectedItem == null && _comboPreset.Items.Count > 0)
                    selectedItem = (PresetItem)_comboPreset.Items[0];
                if (selectedItem != null) _comboPreset.SelectedItem = selectedItem;
                _comboPreset.Enabled = edit && _comboPreset.Items.Count > 0;
                _btnNewPreset.Enabled = edit;
                _btnAdd.Enabled = edit;
                _txtExclusion.Enabled = edit;
                _comboKind.Enabled = edit;

                UpdatePresetDescription();
                RebuildExclusions();
                UpdateTray();
            }
            finally
            {
                _loading = false;
            }
            LayoutAll();
        }

        private void UpdatePresetDescription()
        {
            if (_settings == null)
            {
                _lblPresetDesc.Text = "";
                return;
            }
            PresetItem item = _comboPreset.SelectedItem as PresetItem;
            Preset p = item != null ? TilerCore.PresetById(_settings, item.Id) : TilerCore.ActivePreset(_settings);
            List<KeyValuePair<int, string>> rows = TilerCore.PresetSummary(p);
            if (rows.Count == 0)
            {
                _lblPresetDesc.Text = L.T("No layout information for this preset.");
            }
            else
            {
                List<string> parts = new List<string>();
                foreach (KeyValuePair<int, string> kv in rows)
                    parts.Add(L.F("%d windows → %s", kv.Key, kv.Value));
                _lblPresetDesc.Text = L.T("This preset tiles: ") + string.Join(", ", parts.ToArray());
            }
            LayoutAll();
        }

        private void RebuildExclusions()
        {
            if (_exclList == null) return;
            _exclList.Controls.Clear();
            _exclList.AutoScrollMinSize = new Size(0, 0);
            List<Exclusion> rows = TilerCore.CleanExclusions(_settings.Exclusions);
            if (rows.Count == 0)
            {
                Label empty = new Label();
                empty.Text = L.T("The list is empty — every window is tiled.");
                empty.Dock = DockStyle.Fill;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.ForeColor = Ui.GrayText;
                empty.Font = new Font("Segoe UI", 9f);
                _exclList.Controls.Add(empty);
                return;
            }
            int viewW = _exclList.ClientSize.Width - 2;
            int rowW = Math.Max(120, viewW - 18);
            int y = 4;
            foreach (Exclusion ex in rows)
            {
                Panel row = new Panel();
                row.BackColor = Color.White;
                row.Location = new Point(0, y);
                row.Size = new Size(rowW, 36);
                row.Tag = ex;

                Label text = new Label();
                text.Text = ex.Text;
                text.AutoSize = false;
                text.AutoEllipsis = true;
                text.Font = new Font("Segoe UI", 9.5f);
                text.ForeColor = Ui.DarkText;
                row.Controls.Add(text);

                Label kind = new Label();
                kind.Text = KindLabel(ex.Match);
                kind.AutoSize = false;
                kind.Font = new Font("Segoe UI", 8f);
                kind.ForeColor = Ui.GrayText;
                row.Controls.Add(kind);

                Button remove = Ui.FlatButton("×");
                remove.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                remove.ForeColor = Ui.Red;
                remove.BackColor = Color.White;
                remove.FlatAppearance.MouseOverBackColor = Color.FromArgb(252, 228, 228);
                remove.FlatAppearance.MouseDownBackColor = Color.FromArgb(245, 200, 200);
                remove.Tag = ex;
                remove.Enabled = !_corrupt;
                remove.Click += OnRemoveExclusion;
                row.Controls.Add(remove);

                _exclList.Controls.Add(row);
                y += 38;
            }
            _exclList.AutoScrollMinSize = new Size(0, y + 2);
            LayoutExclusionRows();
        }

        private string KindLabel(string kind)
        {
            if (kind == "title") return L.T("Title contains");
            if (kind == "app") return L.T("Application id");
            return L.T("Window class");
        }

        private void UpdateTray()
        {
            if (_tray == null) return;
            _trayOpen.Text = L.T("Open CCTV Tiler");
            _trayFit.Text = L.T("Fit into tiles") + ": " + L.T(_settings.Fit ? "ON" : "OFF");
            _trayFit.Checked = _settings.Fit;
            _trayFit.Enabled = !_corrupt;
            _trayAuto.Text = L.T("Automatic tiling") + ": " + L.T(_settings.Enabled ? "ON" : "OFF");
            _trayAuto.Checked = _settings.Enabled;
            _trayAuto.Enabled = !_corrupt;
            _trayExit.Text = L.T("Exit");
            string tip = "CCTV Tiler — " + L.T("Fit into tiles") + ": " + L.T(_settings.Fit ? "ON" : "OFF")
                + " · " + L.T("Automatic tiling") + ": " + L.T(_settings.Enabled ? "ON" : "OFF");
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            try { _tray.Text = tip; }
            catch { }
        }

        private void Say(string msg, bool error)
        {
            _lblStatus.Text = msg;
            _lblStatus.ForeColor = error ? Ui.Red : Ui.Green;
            LayoutAll();
        }

        private void SayCorrupt()
        {
            Say(L.F("Could not read the settings file: %s", _loadError ?? ""), true);
        }

        private void ShowBalloon(string message)
        {
            if (_tray == null) return;
            try
            {
                _tray.ShowBalloonTip(2500, L.T("CCTV Window Manager"), message, ToolTipIcon.Info);
            }
            catch
            {
                // notifications can be disabled by policy
            }
        }

        // -- settings I/O --------------------------------------------------

        private bool FreshBeforeWrite()
        {
            TilerSettings s;
            string err;
            bool corrupt;
            if (!TilerCore.TryLoadSettings(_settingsPath, out s, out err, out corrupt))
            {
                Say(L.F("Settings file is corrupt; it was not changed: %s", err ?? ""), true);
                return false;
            }
            _settings = s;
            return true;
        }

        private bool Persist()
        {
            try
            {
                TilerCore.SaveSettings(_settingsPath, _settings);
            }
            catch (Exception ex)
            {
                // Roll the in-memory state back to what is still on disk so
                // the UI and engine never diverge from the saved file.
                TilerSettings disk;
                string err;
                bool corrupt;
                if (TilerCore.TryLoadSettings(_settingsPath, out disk, out err, out corrupt))
                {
                    _settings = disk;
                    _engine.Settings = disk;
                }
                else
                {
                    // The file is unreadable/corrupt now: keep it untouched
                    // and lock editing for this session.
                    _corrupt = true;
                    _loadError = err ?? "";
                    _settings = TilerCore.DefaultSettings();
                    _settings.Enabled = false;
                    _engine.Settings = _settings;
                }
                ApplyUiFromSettings();
                Say(L.F("Could not write the settings file: %s", ex.Message), true);
                return false;
            }
            _engine.Settings = _settings;
            return true;
        }

        // -- actions -------------------------------------------------------

        private void ToggleFit()
        {
            if (_corrupt) { SayCorrupt(); return; }
            if (!FreshBeforeWrite()) { ApplyUiFromSettings(); return; }
            _settings.Fit = !_settings.Fit;
            if (!Persist()) { ApplyUiFromSettings(); return; }
            ApplyUiFromSettings();
            EngineTickSafe();
            string msg = L.T(_settings.Fit ? "Fit to tile enabled" : "Fit to tile disabled");
            Say(msg, false);
            ShowBalloon(msg);
        }

        private void ToggleAuto()
        {
            if (_corrupt) { SayCorrupt(); return; }
            if (!FreshBeforeWrite()) { ApplyUiFromSettings(); return; }
            _settings.Enabled = !_settings.Enabled;
            if (!Persist()) { ApplyUiFromSettings(); return; }
            if (!_settings.Enabled) _engine.ResetTracking();
            ApplyUiFromSettings();
            if (_settings.Enabled) EngineTickSafe();
            string msg = L.T(_settings.Enabled ? "Automatic tiling enabled" : "Automatic tiling disabled");
            Say(msg, false);
            ShowBalloon(msg);
        }

        private void OnPresetChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            if (_corrupt) { ApplyUiFromSettings(); return; }
            PresetItem item = _comboPreset.SelectedItem as PresetItem;
            if (item == null) return;
            if (!FreshBeforeWrite()) { ApplyUiFromSettings(); return; }
            Preset chosen = TilerCore.PresetById(_settings, item.Id);
            if (chosen == null)
            {
                ApplyUiFromSettings();
                Say(L.T("Could not update the layout."), true);
                return;
            }
            if (_settings.PresetId == item.Id)
            {
                UpdatePresetDescription();
                return;
            }
            _settings.PresetId = item.Id;
            if (!Persist()) { ApplyUiFromSettings(); return; }
            UpdatePresetDescription();
            EngineTickSafe();
            string name = string.IsNullOrEmpty(chosen.Name) ? chosen.Id : chosen.Name;
            Say(L.F("Layout: %s", name), false);
            ShowBalloon(L.F("Layout selected: %s", name));
        }

        private void ShowNewPresetDialog()
        {
            if (_corrupt) { SayCorrupt(); return; }
            using (NewPresetDialog dlg = new NewPresetDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!FreshBeforeWrite()) return;
                Preset preset;
                string code;
                if (!TilerCore.AddPreset(_settings, dlg.PresetName, dlg.RuleTexts, out preset, out code))
                {
                    string msg;
                    if (code == "name") msg = L.T("Enter a preset name.");
                    else if (code == "row") msg = L.T("Each row needs numbers from 1 to 4, e.g. 2, 2 (at most 20 columns).");
                    else if (code == "rules") msg = L.T("The 2-window row is required.");
                    else msg = L.T("Preset settings are corrupt; they were not changed.");
                    Say(msg, true);
                    return;
                }
                _settings.PresetId = preset.Id;
                if (!Persist()) { ApplyUiFromSettings(); return; }
                ApplyUiFromSettings();
                EngineTickSafe();
                string done = L.F("Preset created: %s", preset.Name);
                Say(done, false);
                ShowBalloon(done);
            }
        }

        private void AddExclusionFromEntry()
        {
            if (_corrupt) { SayCorrupt(); return; }
            string text = _txtExclusion.Text.Trim();
            if (text.Length == 0) { Say(L.T("Enter some text."), true); return; }
            KindItem kind = _comboKind.SelectedItem as KindItem;
            string code = kind != null ? kind.Code : "class";
            if (!FreshBeforeWrite()) return;
            string err;
            if (!TilerCore.AddExclusion(_settings, code, text, out err))
            {
                Say(L.T(err == "duplicate" ? "That entry is already in the list." : "Enter some text."), true);
                return;
            }
            if (!Persist()) return;
            _txtExclusion.Text = "";
            ApplyUiFromSettings();
            EngineTickSafe();
            Say(L.F("Added: %s", text), false);
        }

        private void OnRemoveExclusion(object sender, EventArgs e)
        {
            Button btn = sender as Button;
            Exclusion row = btn == null ? null : btn.Tag as Exclusion;
            if (row == null) return;
            if (_corrupt) { SayCorrupt(); return; }
            if (!FreshBeforeWrite()) return;
            TilerCore.RemoveExclusion(_settings, row);
            if (!Persist()) return;
            ApplyUiFromSettings();
            EngineTickSafe();
            Say(L.F("Removed: %s", row.Text), false);
        }

        private void EngineTickSafe()
        {
            if (_inTick) return;
            _inTick = true;
            try
            {
                _engine.Tick();
            }
            catch (Exception ex)
            {
                if (!_engineErrorShown)
                {
                    _engineErrorShown = true;
                    Say(L.F("Error: %s", ex.Message), true);
                }
            }
            finally
            {
                _inTick = false;
            }
        }

        // -- window & tray lifecycle --------------------------------------

        public void ShowMainWindow()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_corrupt && !_corruptDialogShown)
            {
                _corruptDialogShown = true;
                MessageBox.Show(this,
                    L.F("Could not read the settings file: %s", _loadError ?? "")
                        + "\n\n" + _settingsPath
                        + "\n\n" + L.T("The file was left untouched; fix or remove it, then restart CCTV Tiler."),
                    L.T("CCTV Window Manager"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!_balloonShown)
                {
                    _balloonShown = true;
                    ShowBalloon(L.T("CCTV Tiler is still running in the notification area."));
                }
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _engine.Shutdown();
            _timer.Dispose();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            base.OnFormClosed(e);
        }
    }
}
