using System.IO.Ports;

namespace XiaomiWpftbLidarVisualizer;

internal sealed class LidarSession : IDisposable
{
    public const int UsbBaud = 500_000;

    private readonly object _sessionGate = new();
    private readonly object _readGate = new();
    private readonly byte[] _readBuffer = new byte[8192];
    private readonly LidarParser _parser = new();
    private readonly LidarState _state = new();
    private SerialPort? _serial;
    private bool _disposed;

    public event Action<string>? Faulted;

    public bool IsConnected
    {
        get
        {
            lock (_sessionGate)
            {
                return _serial?.IsOpen == true;
            }
        }
    }

    public void Connect(string portName)
    {
        ThrowIfDisposed();
        Disconnect();

        var serial = new SerialPort(portName, UsbBaud, Parity.None, 8, StopBits.One)
        {
            ReadTimeout = 100,
            ReadBufferSize = 65_536,
            DtrEnable = false,
            RtsEnable = false
        };

        _parser.Reset();
        _state.Reset(portName);
        serial.DataReceived += OnDataReceived;

        try
        {
            serial.Open();
            lock (_sessionGate)
            {
                _serial = serial;
            }
        }
        catch
        {
            serial.DataReceived -= OnDataReceived;
            serial.Dispose();
            throw;
        }
    }

    public void Disconnect()
    {
        SerialPort? serial;
        lock (_sessionGate)
        {
            serial = _serial;
            _serial = null;
        }

        if (serial is null) return;
        serial.DataReceived -= OnDataReceived;
        try
        {
            if (serial.IsOpen) serial.Close();
        }
        finally
        {
            serial.Dispose();
        }
    }

    public LidarSnapshot Snapshot() => _state.Snapshot();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Disconnect();
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        if (sender is not SerialPort serial) return;

        try
        {
            lock (_readGate)
            {
                while (serial.IsOpen && serial.BytesToRead > 0)
                {
                    var requested = Math.Min(serial.BytesToRead, _readBuffer.Length);
                    var read = serial.Read(_readBuffer, 0, requested);
                    if (read <= 0) break;
                    _state.AddBytes(read);
                    _parser.Append(_readBuffer.AsSpan(0, read), _state);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Faulted?.Invoke(exception.Message);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
