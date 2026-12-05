using DisplaySwitcher.Core;

namespace DisplaySwitcher.Ui;

/// <summary>Small window with tabs "Umschalten" and "Einstellungen", plus the notification-area icon.</summary>
internal sealed class MainForm : Form
{
    private readonly SettingsStore _store;
    private readonly IMonitorControl _control;
    private readonly Autostart _autostart;
    private readonly SwitchService _service;
    private AppSettings _settings;

    private bool _allowShow;
    private bool _exiting;
    private bool _autostartLoaded;
    private CancellationTokenSource? _verifyCts;

    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _trayMenu = new();

    // Tab "Umschalten"
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly TabPage _switchPage = new("Umschalten");
    private readonly Label _monitorLabel = new() { AutoSize = true };
    private readonly Label _inputLabel = new() { AutoSize = true };
    private readonly FlowLayoutPanel _buttonPanel = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Label _statusLabel = new() { AutoSize = true, ForeColor = Color.DarkRed };

    // Tab "Einstellungen"
    private readonly ComboBox _monitorCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = true,
        AllowUserToDeleteRows = true,
        RowHeadersWidth = 24,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
    };
    private readonly DataGridViewComboBoxColumn _portColumn = new()
    {
        Name = "Port",
        HeaderText = "Anschluss",
        ValueMember = nameof(InputPort.Value),
        DisplayMember = nameof(InputPort.Name),
        ValueType = typeof(int),
        FillWeight = 35,
        DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
    };
    private readonly CheckBox _closeToTrayBox = new() { Text = "Beim Schließen in den Infobereich", AutoSize = true };
    private readonly CheckBox _autostartBox = new() { Text = "Mit Windows starten", AutoSize = true };

    public MainForm(SettingsStore store, IMonitorControl control, Autostart autostart, bool startHidden)
    {
        _store = store;
        _control = control;
        _autostart = autostart;
        _settings = store.Load();
        _service = new SwitchService(control, () => _settings);
        _allowShow = !startHidden;

        Text = "DisplaySwitcher";
        Icon = AppIcon.LoadAll();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(400, 370);

        BuildSwitchTab();
        _tabs.TabPages.Add(_switchPage);
        BuildSettingsTab();
        _tabs.TabPages.Add(InfoTab.Create(BuildInfo.FromAssembly(typeof(MainForm).Assembly), Environment.ProcessPath ?? Application.ExecutablePath));
        _tabs.SelectedIndexChanged += (_, _) => { if (_tabs.SelectedTab == _switchPage) RefreshState(); };
        Controls.Add(_tabs);
        Controls.Add(BuildBottomBar());
        _tabs.BringToFront(); // Fill-docked control must come last in docking order

        _trayMenu.Opening += (_, e) => { BuildTrayMenu(); e.Cancel = false; };
        _tray = new NotifyIcon { Icon = AppIcon.Load(SystemInformation.SmallIconSize), Text = "DisplaySwitcher", ContextMenuStrip = _trayMenu, Visible = true };
        _tray.DoubleClick += (_, _) => ShowFromTray();

        LoadSettingsTab();
        BuildSwitchButtons();
        RefreshState();
    }

    // ---------- Window / tray behaviour ----------

    protected override void SetVisibleCore(bool value)
    {
        if (!_allowShow)
        {
            value = false;
            if (!IsHandleCreated) CreateHandle();
        }
        base.SetVisibleCore(value);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized) Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && e.CloseReason == CloseReason.UserClosing && _settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _verifyCts?.Cancel();
            _tray.Dispose();
            _trayMenu.Dispose();
        }
        base.Dispose(disposing);
    }

    private void ShowFromTray()
    {
        _allowShow = true;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        RefreshState();
    }

    private void ExitApp()
    {
        _exiting = true;
        _tray.Visible = false;
        Application.Exit();
    }

    private void BuildTrayMenu()
    {
        _trayMenu.Items.Clear();
        var state = _service.GetState();

        foreach (var source in _settings.Sources)
        {
            var item = new ToolStripMenuItem(source.Name) { Checked = state.CurrentValue == source.Value };
            item.Click += (_, _) => SwitchTo(source);
            _trayMenu.Items.Add(item);
        }
        if (state.Error is not null)
            _trayMenu.Items.Add(new ToolStripMenuItem(state.Error) { Enabled = false });

        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("Öffnen", null, (_, _) => ShowFromTray());
        _trayMenu.Items.Add("Beenden", null, (_, _) => ExitApp());
    }

    // Bottom bar below the tabs with "Beenden" on the right; quits completely, unlike closing.
    private Control BuildBottomBar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(6),
        };
        var exit = new Button { Text = "Beenden", AutoSize = true };
        exit.Click += (_, _) => ExitApp();
        bar.Controls.Add(exit);
        return bar;
    }

    // ---------- Tab "Umschalten" ----------

    private void BuildSwitchTab()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _inputLabel.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold);
        var refresh = new Button { Text = "Neu lesen", AutoSize = true };
        refresh.Click += (_, _) => RefreshState();

        layout.Controls.Add(_monitorLabel, 0, 0);
        layout.Controls.Add(_inputLabel, 0, 1);
        layout.Controls.Add(_buttonPanel, 0, 2);
        layout.Controls.Add(refresh, 0, 3);
        layout.Controls.Add(_statusLabel, 0, 4);
        _switchPage.Controls.Add(layout);

        // AutoSize labels only wrap with a maximum width; keep it at the tab's inner width.
        layout.SizeChanged += (_, _) =>
        {
            var width = Math.Max(50, layout.ClientSize.Width - layout.Padding.Horizontal - 6);
            foreach (var label in new[] { _monitorLabel, _inputLabel, _statusLabel })
                label.MaximumSize = new Size(width, 0);
        };
    }

    private void BuildSwitchButtons()
    {
        _buttonPanel.Controls.Clear();
        foreach (var source in _settings.Sources)
        {
            var button = new Button
            {
                Text = $"{source.Name}\n{InputPorts.Describe(source.Value)}",
                Size = new Size(170, 60),
                Tag = source,
            };
            button.Click += (_, _) => SwitchTo(source);
            _buttonPanel.Controls.Add(button);
        }
    }

    private void RefreshState()
    {
        var state = _service.GetState();

        _monitorLabel.Text = state.Monitor is { } m
            ? $"Monitor: {m.DeviceName}  {m.EdidId}  {m.Model}".TrimEnd()
            : $"Monitor: {_settings.MonitorEdidId} ({_settings.MonitorDeviceName})";
        _inputLabel.Text = state.CurrentValue is { } v
            ? state.CurrentSource is { } src
                ? $"Aktueller Eingang: {src.Name} ({InputPorts.Describe(v)})"
                : $"Aktueller Eingang: {InputPorts.Describe(v)}"
            : "Aktueller Eingang: unbekannt";
        SetStatus(state.Error ?? "", Color.DarkRed);

        foreach (Button b in _buttonPanel.Controls)
        {
            var current = b.Tag is InputSource s && s.Value == state.CurrentValue;
            b.Font = new Font(Font, current ? FontStyle.Bold : FontStyle.Regular);
        }

        var trayText = "DisplaySwitcher – " + (state.CurrentSource?.Name ?? state.Error ?? "?");
        _tray.Text = trayText.Length > 127 ? trayText[..127] : trayText;
    }

    private async void SwitchTo(InputSource source)
    {
        _verifyCts?.Cancel();
        var result = _service.SwitchTo(source);
        RefreshState();

        if (!result.Success)
        {
            SetStatus(result.Message, Color.DarkRed);
            NotifyIfHidden(result.Message, ToolTipIcon.Error);
            return;
        }
        if (!result.Written)
        {
            SetStatus(result.Message, SystemColors.ControlText);
            return;
        }

        // Watch the input for a while: without a signal the monitor jumps back on its own.
        var cts = _verifyCts = new CancellationTokenSource();
        SetStatus($"{result.Message} Prüfe Signal …", SystemColors.ControlText);
        try
        {
            var verify = await _service.VerifyAsync(source, cts.Token);
            if (IsDisposed) return;
            RefreshState();
            if (verify.Outcome == VerifyOutcome.Held)
            {
                SetStatus(verify.Message, Color.DarkGreen);
            }
            else
            {
                SetStatus(verify.Message, Color.DarkOrange);
                NotifyIfHidden(verify.Message, ToolTipIcon.Warning);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer switch replaced this check, or the app is closing.
        }
        finally
        {
            if (_verifyCts == cts) _verifyCts = null;
            cts.Dispose();
        }
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.ForeColor = color;
        _statusLabel.Text = text;
    }

    private void NotifyIfHidden(string message, ToolTipIcon icon)
    {
        if (!Visible) _tray.ShowBalloonTip(5000, "DisplaySwitcher", message, icon);
    }

    // ---------- Tab "Einstellungen" ----------

    private void BuildSettingsTab()
    {
        var page = new TabPage("Einstellungen");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var reloadMonitors = new Button { Text = "Aktualisieren", AutoSize = true };
        reloadMonitors.Click += (_, _) => FillMonitorCombo(SelectedMonitorKey());

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Quelle", FillWeight = 65 });
        _grid.Columns.Add(_portColumn);
        _grid.DataError += (_, e) => e.ThrowException = false;

        var save = new Button { Text = "Speichern", AutoSize = true };
        save.Click += (_, _) => SaveSettings();

        layout.Controls.Add(new Label { Text = "Monitor:", AutoSize = true }, 0, 0);
        layout.Controls.Add(_monitorCombo, 0, 1);
        layout.Controls.Add(reloadMonitors, 1, 1);
        layout.Controls.Add(_grid, 0, 2);
        layout.SetColumnSpan(_grid, 2);
        layout.Controls.Add(_closeToTrayBox, 0, 3);
        layout.Controls.Add(_autostartBox, 0, 4);
        layout.Controls.Add(save, 1, 5);
        page.Controls.Add(layout);
        _tabs.TabPages.Add(page);
    }

    private void LoadSettingsTab()
    {
        FillMonitorCombo((_settings.MonitorEdidId, _settings.MonitorDeviceName));

        _grid.Rows.Clear();
        _portColumn.DataSource = InputPorts.ForSelection(_settings.Sources.Select(s => s.Value)).ToList();
        foreach (var s in _settings.Sources)
            _grid.Rows.Add(s.Name, s.Value);

        _closeToTrayBox.Checked = _settings.CloseToTray;
        _autostartLoaded = _autostart.IsEnabled;
        _autostartBox.Checked = _autostartLoaded;
    }

    private sealed record MonitorItem(string EdidId, string DeviceName, string Label)
    {
        public override string ToString() => Label;
    }

    private (string EdidId, string DeviceName)? SelectedMonitorKey() =>
        _monitorCombo.SelectedItem is MonitorItem i ? (i.EdidId, i.DeviceName) : null;

    private void FillMonitorCombo((string EdidId, string DeviceName)? select)
    {
        _monitorCombo.Items.Clear();
        foreach (var m in _control.ListMonitors())
        {
            var label = $"{m.DeviceName.Replace(@"\\.\", "")} – {m.EdidId} – {m.Model} ({m.Width}x{m.Height})";
            _monitorCombo.Items.Add(new MonitorItem(m.EdidId ?? "", m.DeviceName, label));
        }

        if (select is not { } key) return;
        var match = _monitorCombo.Items.Cast<MonitorItem>().FirstOrDefault(i =>
            string.Equals(i.EdidId, key.EdidId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(i.DeviceName, key.DeviceName, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            // Keep the configured monitor selectable even when it is not connected right now.
            match = new MonitorItem(key.EdidId, key.DeviceName, $"{key.DeviceName.Replace(@"\\.\", "")} – {key.EdidId} (nicht verbunden)");
            _monitorCombo.Items.Add(match);
        }
        _monitorCombo.SelectedItem = match;
    }

    private void SaveSettings()
    {
        if (_monitorCombo.SelectedItem is not MonitorItem monitor)
        {
            ShowError("Bitte einen Monitor auswählen.");
            return;
        }

        var sources = new List<InputSource>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.IsNewRow) continue;
            var name = (row.Cells[0].Value as string)?.Trim() ?? "";
            var port = row.Cells[1].Value as int?;
            if (name.Length == 0 && port is null) continue;
            if (name.Length == 0)
            {
                ShowError($"Zeile {row.Index + 1}: Name fehlt.");
                return;
            }
            if (port is not { } value)
            {
                ShowError($"Zeile {row.Index + 1}: Anschluss fehlt.");
                return;
            }
            sources.Add(new InputSource(name, value));
        }
        if (sources.Count == 0)
        {
            ShowError("Mindestens eine Quelle eintragen.");
            return;
        }

        var settings = new AppSettings
        {
            MonitorEdidId = monitor.EdidId,
            MonitorDeviceName = monitor.DeviceName,
            Sources = sources,
            CloseToTray = _closeToTrayBox.Checked,
        };

        try
        {
            _store.Save(settings);
            // Only touch the Run key when the user changed the box. Another copy of the exe
            // shows it unchecked and must not delete a working entry on an unrelated save.
            if (_autostartBox.Checked != _autostartLoaded) _autostart.Set(_autostartBox.Checked);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            ShowError("Speichern fehlgeschlagen: " + e.Message);
            return;
        }

        _settings = settings;
        LoadSettingsTab();
        BuildSwitchButtons();
        RefreshState();
        _tabs.SelectedTab = _switchPage;
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, "DisplaySwitcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
