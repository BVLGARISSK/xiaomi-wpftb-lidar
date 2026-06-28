using System.Buffers.Binary;

namespace XiaomiWpftbLidarVisualizer;

internal sealed class LidarParser
{
    private const int PacketLength = 36;
    private byte[] _buffer = new byte[65_536];
    private int _length;

    public void Reset()
    {
        _length = 0;
    }

    public void Append(ReadOnlySpan<byte> data, LidarState state)
    {
        EnsureCapacity(_length + data.Length);
        data.CopyTo(_buffer.AsSpan(_length));
        _length += data.Length;

        var cursor = 0;
        while (_length - cursor >= 4)
        {
            var headerIndex = FindHeader(cursor);
            if (headerIndex < 0)
            {
                cursor = Math.Max(0, _length - 3);
                break;
            }

            cursor = headerIndex;
            if (_length - cursor < PacketLength) break;

            var packet = _buffer.AsSpan(cursor, PacketLength);
            if (IsValidPacket(packet))
            {
                state.ApplyPacket(packet);
                cursor += PacketLength;
            }
            else
            {
                state.AddRejectedPacket();
                cursor++;
            }
        }

        if (cursor <= 0) return;
        Buffer.BlockCopy(_buffer, cursor, _buffer, 0, _length - cursor);
        _length -= cursor;
    }

    private int FindHeader(int startIndex)
    {
        for (var index = startIndex; index <= _length - 4; index++)
        {
            if (_buffer[index] == 0x55 &&
                _buffer[index + 1] == 0xAA &&
                _buffer[index + 2] == 0x03 &&
                _buffer[index + 3] == 0x08)
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsValidPacket(ReadOnlySpan<byte> packet)
    {
        if (packet[0] != 0x55 || packet[1] != 0xAA || packet[2] != 0x03 || packet[3] != 0x08)
            return false;

        var rate = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(4, 2));
        if (rate is < 15_000 or > 25_000) return false;

        var startTicks = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(6, 2)) & 0x7FFF;
        var endTicks = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(32, 2)) & 0x7FFF;
        if (startTicks is < 0x2000 or >= 0x7A00) return false;
        if (endTicks is < 0x2000 or >= 0x7A00) return false;

        var spanTicks = endTicks - startTicks;
        if (spanTicks < 0) spanTicks += 23_040;
        return spanTicks is > 6 and < 960;
    }

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length) return;
        var nextLength = _buffer.Length;
        while (nextLength < required) nextLength *= 2;
        Array.Resize(ref _buffer, nextLength);
    }
}
