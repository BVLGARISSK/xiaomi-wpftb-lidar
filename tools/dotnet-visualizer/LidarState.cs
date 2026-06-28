using System.Buffers.Binary;

namespace XiaomiWpftbLidarVisualizer;

internal sealed class LidarState
{
    private readonly object _gate = new();
    private readonly int[] _distances = new int[720];
    private readonly byte[] _qualities = new byte[720];
    private string _portName = string.Empty;
    private DateTime _connectedAtUtc = DateTime.UtcNow;
    private long _bytesReceived;
    private long _packetCount;
    private long _rejectedCount;
    private ushort _rateRaw;

    public void Reset(string portName)
    {
        lock (_gate)
        {
            Array.Clear(_distances);
            Array.Clear(_qualities);
            _portName = portName;
            _connectedAtUtc = DateTime.UtcNow;
            _bytesReceived = 0;
            _packetCount = 0;
            _rejectedCount = 0;
            _rateRaw = 0;
        }
    }

    public void AddBytes(int count)
    {
        lock (_gate)
        {
            _bytesReceived += count;
        }
    }

    public void AddRejectedPacket()
    {
        lock (_gate)
        {
            _rejectedCount++;
        }
    }

    public void ApplyPacket(ReadOnlySpan<byte> packet)
    {
        var rateRaw = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(4, 2));
        var startTicks = (BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(6, 2)) & 0x7FFF) - 0x2000;
        var endTicks = (BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(32, 2)) & 0x7FFF) - 0x2000;
        var startAngle = NormalizeAngle(startTicks / 64.0);
        var endAngle = NormalizeAngle(endTicks / 64.0);
        var span = endAngle - startAngle;
        if (span < 0) span += 360.0;

        lock (_gate)
        {
            _rateRaw = rateRaw;
            for (var index = 0; index < 8; index++)
            {
                var offset = 8 + index * 3;
                var rangeWord = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(offset, 2));
                var distance = rangeWord & 0x3FFF;
                var flags = (rangeWord >> 14) & 0x03;
                var quality = packet[offset + 2];
                var angle = NormalizeAngle(startAngle + span * index / 7.0);
                var bin = (int)Math.Round(angle * 2.0, MidpointRounding.AwayFromZero);
                if (bin >= 720) bin -= 720;

                if (flags == 0 && quality > 0 && distance > 0)
                {
                    _distances[bin] = distance;
                    _qualities[bin] = quality;
                }
                else
                {
                    _distances[bin] = 0;
                    _qualities[bin] = 0;
                }
            }

            _packetCount++;
        }
    }

    public LidarSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new LidarSnapshot(
                _portName,
                _connectedAtUtc,
                (int[])_distances.Clone(),
                (byte[])_qualities.Clone(),
                _bytesReceived,
                _packetCount,
                _rejectedCount,
                _rateRaw);
        }
    }

    private static double NormalizeAngle(double angle)
    {
        while (angle < 0) angle += 360.0;
        while (angle >= 360.0) angle -= 360.0;
        return angle;
    }
}
