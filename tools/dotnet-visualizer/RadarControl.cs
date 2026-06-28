using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace XiaomiWpftbLidarVisualizer;

internal sealed class RadarControl : Control
{
    private const int MaxRangeMm = 4000;
    private LidarSnapshot _snapshot = LidarSnapshot.Empty;

    public RadarControl()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(248, 250, 252);
        MinimumSize = new Size(600, 480);
    }

    public LidarSnapshot Snapshot
    {
        get => _snapshot;
        set
        {
            _snapshot = value;
            Invalidate();
        }
    }

    public void SavePng(string path)
    {
        using var bitmap = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
        DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
        bitmap.Save(path, ImageFormat.Png);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        DrawRadar(e.Graphics, ClientRectangle, _snapshot);
    }

    private static void DrawRadar(Graphics graphics, Rectangle bounds, LidarSnapshot snapshot)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Color.FromArgb(248, 250, 252));

        using var titleFont = new Font("Segoe UI", 18, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 10);
        using var smallFont = new Font("Consolas", 9);
        using var inkBrush = new SolidBrush(Color.FromArgb(30, 41, 59));
        using var mutedBrush = new SolidBrush(Color.FromArgb(100, 116, 139));
        using var warningBrush = new SolidBrush(Color.FromArgb(194, 65, 12));
        using var gridPen = new Pen(Color.FromArgb(203, 213, 225), 1);
        using var axisPen = new Pen(Color.FromArgb(148, 163, 184), 1);
        using var blueBrush = new SolidBrush(Color.FromArgb(47, 111, 235));
        using var blueDarkBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
        using var blueLightBrush = new SolidBrush(Color.FromArgb(155, 184, 245));
        using var robotBrush = new SolidBrush(Color.FromArgb(30, 41, 59));

        graphics.DrawString("X-WPFTB LiDAR live scan", titleFont, inkBrush, 24, 14);
        graphics.DrawString(
            "360 deg polar scatter | distance in millimetres | quality controls point tone and size",
            bodyFont,
            mutedBrush,
            26,
            50);

        var elapsed = snapshot.ElapsedSeconds;
        var packetsPerSecond = snapshot.PacketCount / elapsed;
        var rpmEstimate = snapshot.RateRaw / 60.0;
        var stats = string.Format(
            "PORT {0}  |  bytes {1}  |  packets {2}  |  {3:N1} pkt/s  |  rejected {4}  |  rpm_est {5:N1}",
            string.IsNullOrWhiteSpace(snapshot.PortName) ? "-" : snapshot.PortName,
            snapshot.BytesReceived,
            snapshot.PacketCount,
            packetsPerSecond,
            snapshot.RejectedCount,
            rpmEstimate);
        graphics.DrawString(stats, smallFont, mutedBrush, 26, 76);

        const int plotTop = 106;
        var radius = Math.Max(80, Math.Min(bounds.Width - 120, bounds.Height - plotTop - 70) / 2.0);
        var centerX = bounds.Width / 2.0;
        var centerY = plotTop + radius + 10;

        for (var ring = 1; ring <= 4; ring++)
        {
            var ringRadius = radius * ring / 4.0;
            graphics.DrawEllipse(
                gridPen,
                (float)(centerX - ringRadius),
                (float)(centerY - ringRadius),
                (float)(2 * ringRadius),
                (float)(2 * ringRadius));
            graphics.DrawString(
                $"{MaxRangeMm * ring / 4000.0:N1} m",
                smallFont,
                mutedBrush,
                (float)(centerX + 5),
                (float)(centerY - ringRadius + 2));
        }

        graphics.DrawLine(axisPen, (float)centerX, (float)(centerY - radius), (float)centerX, (float)(centerY + radius));
        graphics.DrawLine(axisPen, (float)(centerX - radius), (float)centerY, (float)(centerX + radius), (float)centerY);
        graphics.DrawString("0 deg", smallFont, inkBrush, (float)(centerX - 17), (float)(centerY - radius - 20));
        graphics.DrawString("90 deg", smallFont, inkBrush, (float)(centerX + radius + 8), (float)(centerY - 8));
        graphics.DrawString("180 deg", smallFont, inkBrush, (float)(centerX - 22), (float)(centerY + radius + 6));
        graphics.DrawString("270 deg", smallFont, inkBrush, (float)(centerX - radius - 51), (float)(centerY - 8));

        var validBins = 0;
        var nearest = MaxRangeMm;
        for (var index = 0; index < snapshot.Distances.Length; index++)
        {
            var distance = snapshot.Distances[index];
            if (distance <= 0 || distance > MaxRangeMm) continue;

            validBins++;
            nearest = Math.Min(nearest, distance);
            var quality = snapshot.Qualities[index];
            var theta = index / 2.0 * Math.PI / 180.0;
            var pointRadius = radius * distance / MaxRangeMm;
            var x = centerX + pointRadius * Math.Sin(theta);
            var y = centerY - pointRadius * Math.Cos(theta);
            var pointSize = Math.Min(5.0, 2.0 + quality / 18.0);
            var brush = quality >= 12 ? blueDarkBrush : quality >= 4 ? blueBrush : blueLightBrush;
            graphics.FillEllipse(
                brush,
                (float)(x - pointSize / 2),
                (float)(y - pointSize / 2),
                (float)pointSize,
                (float)pointSize);
        }

        graphics.FillEllipse(robotBrush, (float)(centerX - 7), (float)(centerY - 7), 14, 14);
        graphics.DrawLine(Pens.White, (float)centerX, (float)centerY, (float)centerX, (float)(centerY - 10));

        string footer;
        Brush footerBrush;
        if (!string.IsNullOrWhiteSpace(snapshot.PortName) && elapsed >= 3.0 && snapshot.PacketCount == 0)
        {
            footer = snapshot.BytesReceived == 0
                ? "NO SERIAL DATA: upload WindowsVisualizerBridge and check LiDAR power, GND, and Arduino D9."
                : "SERIAL DATA FOUND, BUT NO VALID PACKETS: confirm the bridge sketch and 500000 USB baud.";
            footerBrush = warningBrush;
        }
        else
        {
            if (validBins == 0) nearest = 0;
            footer = $"valid angular bins: {validBins}/720  |  nearest return: {nearest} mm  |  max display: 4.0 m";
            footerBrush = mutedBrush;
        }

        graphics.DrawString(footer, smallFont, footerBrush, 26, bounds.Height - 34);
    }
}
