namespace XiaomiWpftbLidarVisualizer;

internal sealed record LidarSnapshot(
    string PortName,
    DateTime ConnectedAtUtc,
    int[] Distances,
    byte[] Qualities,
    long BytesReceived,
    long PacketCount,
    long RejectedCount,
    ushort RateRaw)
{
    public static LidarSnapshot Empty { get; } = new(
        string.Empty,
        DateTime.UtcNow,
        new int[720],
        new byte[720],
        0,
        0,
        0,
        0);

    public double ElapsedSeconds => Math.Max(0.1, (DateTime.UtcNow - ConnectedAtUtc).TotalSeconds);
}
