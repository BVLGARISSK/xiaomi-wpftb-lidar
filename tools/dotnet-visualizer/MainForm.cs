using System.IO.Ports;

namespace XiaomiWpftbLidarVisualizer;

internal sealed class MainForm : Form
{
    private readonly LidarSession _session = new();
    private readonly ComboBox _portList = new();
    private readonly Button _refreshButton = new();
    private readonly Button _connectButton = new();
    private readonly Button _saveButton = new();
    private readonly Label _statusLabel = new();
    private readonly RadarControl _radar = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new();
    private bool _busy;
    private bool _handlingFault;

    public MainForm()
    {
        Text = "X-WPFTB LiDAR Visualizer (.NET)";
        ClientSize = new Size(1120, 880);
        MinimumSize = new Size(800, 650);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 250, 252);
        Font = new Font("Segoe UI", 9F);

        BuildLayout();
        RefreshPorts();

        _session.Faulted += HandleSerialFault;
        _uiTimer.Interval = 33;
        _uiTimer.Tick += (_, _) => RefreshUi();
        _uiTimer.Start();

        FormClosing += (_, _) =>
        {
            _uiTimer.Stop();
            _session.Dispose();
        };
    }

    private void BuildLayout()
    {
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 58,
            Padding = new Padding(16, 12, 16, 8),
            WrapContents = false,
            BackColor = Color.White
        };

        toolbar.Controls.Add(new Label
        {
            Text = "Arduino COM:",
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0)
        });

        _portList.DropDownStyle = ComboBoxStyle.DropDownList;
        _portList.Width = 105;
        _portList.Margin = new Padding(0, 3, 8, 0);
        toolbar.Controls.Add(_portList);

        ConfigureButton(_refreshButton, "Refresh", 82);
        _refreshButton.Click += (_, _) => RefreshPorts();
        toolbar.Controls.Add(_refreshButton);

        ConfigureButton(_connectButton, "Connect", 92);
        _connectButton.BackColor = Color.FromArgb(47, 111, 235);
        _connectButton.ForeColor = Color.White;
        _connectButton.FlatAppearance.BorderSize = 0;
        _connectButton.Click += async (_, _) => await ToggleConnectionAsync();
        toolbar.Controls.Add(_connectButton);

        ConfigureButton(_saveButton, "Save PNG", 92);
        _saveButton.Click += (_, _) => SaveSnapshot();
        toolbar.Controls.Add(_saveButton);

        _statusLabel.Text = "Disconnected";
        _statusLabel.AutoSize = true;
        _statusLabel.ForeColor = Color.FromArgb(100, 116, 139);
        _statusLabel.Margin = new Padding(16, 8, 0, 0);
        toolbar.Controls.Add(_statusLabel);

        _radar.Dock = DockStyle.Fill;
        Controls.Add(_radar);
        Controls.Add(toolbar);
    }

    private static void ConfigureButton(Button button, string text, int width)
    {
        button.Text = text;
        button.Width = width;
        button.Height = 30;
        button.Margin = new Padding(0, 2, 8, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        button.BackColor = Color.White;
        button.Cursor = Cursors.Hand;
    }

    private void RefreshPorts()
    {
        var previous = _portList.SelectedItem as string;
        var ports = SerialPort.GetPortNames()
            .OrderBy(PortNumber)
            .ThenBy(port => port, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        _portList.Items.Clear();
        _portList.Items.AddRange(ports);
        if (previous is not null && _portList.Items.Contains(previous))
            _portList.SelectedItem = previous;
        else if (_portList.Items.Count > 0)
            _portList.SelectedIndex = 0;

        _connectButton.Enabled = !_busy && (_session.IsConnected || _portList.SelectedIndex >= 0);
        if (!_session.IsConnected)
        {
            _statusLabel.Text = ports.Length == 0 ? "No COM ports found" : $"{ports.Length} COM port(s) found";
        }
    }

    private async Task ToggleConnectionAsync()
    {
        if (_busy) return;
        if (_session.IsConnected)
        {
            await DisconnectAsync();
            return;
        }

        if (_portList.SelectedItem is not string portName)
        {
            MessageBox.Show(this, "Connect the Arduino and click Refresh.", "No COM port", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        SetBusy(true, "Connecting...");
        try
        {
            await Task.Run(() => _session.Connect(portName));
            _connectButton.Text = "Disconnect";
            _portList.Enabled = false;
            _refreshButton.Enabled = false;
            _statusLabel.Text = $"Connected to {portName}; waiting for data...";
            _statusLabel.ForeColor = Color.FromArgb(180, 83, 9);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"Cannot open {portName}. Close Arduino Serial Monitor and try again.\n\n{exception.Message}",
                "Connection failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task DisconnectAsync()
    {
        SetBusy(true, "Disconnecting...");
        try
        {
            await Task.Run(_session.Disconnect);
        }
        finally
        {
            _connectButton.Text = "Connect";
            _portList.Enabled = true;
            _refreshButton.Enabled = true;
            _statusLabel.Text = "Disconnected";
            _statusLabel.ForeColor = Color.FromArgb(100, 116, 139);
            SetBusy(false);
            RefreshPorts();
        }
    }

    private void RefreshUi()
    {
        var snapshot = _session.Snapshot();
        _radar.Snapshot = snapshot;
        if (!_session.IsConnected) return;

        if (snapshot.PacketCount > 0)
        {
            _statusLabel.Text = $"Live: {snapshot.PacketCount / snapshot.ElapsedSeconds:N1} pkt/s";
            _statusLabel.ForeColor = Color.FromArgb(22, 163, 74);
        }
        else if (snapshot.ElapsedSeconds < 3.0)
        {
            _statusLabel.Text = $"Connected to {snapshot.PortName}; waiting for data...";
            _statusLabel.ForeColor = Color.FromArgb(180, 83, 9);
        }
        else if (snapshot.BytesReceived == 0)
        {
            _statusLabel.Text = "No serial data - check bridge sketch and wiring";
            _statusLabel.ForeColor = Color.FromArgb(194, 65, 12);
        }
        else
        {
            _statusLabel.Text = "Serial data received, but packet format does not match";
            _statusLabel.ForeColor = Color.FromArgb(194, 65, 12);
        }
    }

    private void SaveSnapshot()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Save LiDAR snapshot",
            Filter = "PNG image (*.png)|*.png",
            FileName = $"lidar-{DateTime.Now:yyyyMMdd-HHmmss}.png",
            AddExtension = true,
            DefaultExt = "png"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            _radar.SavePng(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Cannot save image", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        UseWaitCursor = busy;
        _connectButton.Enabled = !busy && (_session.IsConnected || _portList.SelectedIndex >= 0);
        if (status is not null) _statusLabel.Text = status;
    }

    private void HandleSerialFault(string message)
    {
        if (_handlingFault || IsDisposed) return;
        _handlingFault = true;
        BeginInvoke(async () =>
        {
            try
            {
                await DisconnectAsync();
                MessageBox.Show(this, message, "Serial connection lost", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _handlingFault = false;
            }
        });
    }

    private static int PortNumber(string portName)
    {
        return portName.StartsWith("COM", StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(portName.AsSpan(3), out var number)
            ? number
            : int.MaxValue;
    }
}
