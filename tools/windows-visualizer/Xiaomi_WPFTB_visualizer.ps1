param(
    [string]$Port = "",
    [int]$Baud = 500000,
    [int]$MaxRangeMm = 4000,
    [string]$SnapshotPath = "",
    [int]$DurationSeconds = 4
)

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System.Windows.Forms;
public class RadarPanel : Panel {
    public RadarPanel() {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}
"@ -ReferencedAssemblies System.Windows.Forms -WarningAction SilentlyContinue

$script:Rx = [System.Collections.Generic.List[byte]]::new()
$script:Distances = [int[]]::new(720)   # 0.5 degree bins
$script:Qualities = [int[]]::new(720)
$script:PacketCount = 0L
$script:RejectedCount = 0L
$script:RateRaw = 0
$script:BytesReceived = 0L
$script:StartedAt = [DateTime]::UtcNow

function Get-AvailablePorts {
    return @([System.IO.Ports.SerialPort]::GetPortNames() | Sort-Object)
}

function Select-LidarPort {
    $dialog = [System.Windows.Forms.Form]::new()
    $dialog.Text = "Select Arduino COM port"
    $dialog.ClientSize = [System.Drawing.Size]::new(420, 175)
    $dialog.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::FixedDialog
    $dialog.MaximizeBox = $false
    $dialog.MinimizeBox = $false
    $dialog.StartPosition = [System.Windows.Forms.FormStartPosition]::CenterScreen

    $label = [System.Windows.Forms.Label]::new()
    $label.Text = "Arduino USB serial port:"
    $label.AutoSize = $true
    $label.Location = [System.Drawing.Point]::new(20, 20)
    $dialog.Controls.Add($label)

    $portList = [System.Windows.Forms.ComboBox]::new()
    $portList.DropDownStyle = [System.Windows.Forms.ComboBoxStyle]::DropDownList
    $portList.Location = [System.Drawing.Point]::new(20, 48)
    $portList.Size = [System.Drawing.Size]::new(275, 28)
    $dialog.Controls.Add($portList)

    $refreshButton = [System.Windows.Forms.Button]::new()
    $refreshButton.Text = "Refresh"
    $refreshButton.Location = [System.Drawing.Point]::new(305, 47)
    $refreshButton.Size = [System.Drawing.Size]::new(95, 29)
    $dialog.Controls.Add($refreshButton)

    $statusLabel = [System.Windows.Forms.Label]::new()
    $statusLabel.AutoSize = $true
    $statusLabel.ForeColor = [System.Drawing.Color]::DimGray
    $statusLabel.Location = [System.Drawing.Point]::new(20, 86)
    $dialog.Controls.Add($statusLabel)

    $connectButton = [System.Windows.Forms.Button]::new()
    $connectButton.Text = "Connect"
    $connectButton.DialogResult = [System.Windows.Forms.DialogResult]::OK
    $connectButton.Location = [System.Drawing.Point]::new(205, 125)
    $connectButton.Size = [System.Drawing.Size]::new(95, 30)
    $dialog.Controls.Add($connectButton)

    $cancelButton = [System.Windows.Forms.Button]::new()
    $cancelButton.Text = "Cancel"
    $cancelButton.DialogResult = [System.Windows.Forms.DialogResult]::Cancel
    $cancelButton.Location = [System.Drawing.Point]::new(305, 125)
    $cancelButton.Size = [System.Drawing.Size]::new(95, 30)
    $dialog.Controls.Add($cancelButton)

    $reloadPorts = {
        $previousSelection = [string]$portList.SelectedItem
        $portList.Items.Clear()
        foreach ($portName in (Get-AvailablePorts)) {
            [void]$portList.Items.Add($portName)
        }

        if ($previousSelection -and $portList.Items.Contains($previousSelection)) {
            $portList.SelectedItem = $previousSelection
        } elseif ($portList.Items.Count -gt 0) {
            $portList.SelectedIndex = 0
        }

        $connectButton.Enabled = ($portList.SelectedIndex -ge 0)
        if ($portList.Items.Count -eq 0) {
            $statusLabel.Text = "No COM ports found. Connect the Arduino, then click Refresh."
        } else {
            $statusLabel.Text = "$($portList.Items.Count) COM port(s) found."
        }
    }

    $refreshButton.Add_Click({ & $reloadPorts })
    $portList.Add_SelectedIndexChanged({
        $connectButton.Enabled = ($portList.SelectedIndex -ge 0)
    })
    $dialog.AcceptButton = $connectButton
    $dialog.CancelButton = $cancelButton

    & $reloadPorts
    $result = $dialog.ShowDialog()
    if ($result -eq [System.Windows.Forms.DialogResult]::OK) {
        return [string]$portList.SelectedItem
    }
    return $null
}

function Open-LidarPort {
    $portObject = [System.IO.Ports.SerialPort]::new(
        $Port,
        $Baud,
        [System.IO.Ports.Parity]::None,
        8,
        [System.IO.Ports.StopBits]::One
    )
    $portObject.ReadTimeout = 20
    $portObject.ReadBufferSize = 65536
    $portObject.DtrEnable = $false
    $portObject.RtsEnable = $false
    $portObject.Open()
    return $portObject
}

function Test-Packet([byte[]]$packet) {
    if ($packet[0] -ne 0x55 -or $packet[1] -ne 0xAA -or
        $packet[2] -ne 0x03 -or $packet[3] -ne 0x08) {
        return $false
    }

    $rate = [int]$packet[4] -bor ([int]$packet[5] -shl 8)
    if ($rate -lt 15000 -or $rate -gt 25000) { return $false }

    $startTicks = (([int]$packet[6] -bor ([int]$packet[7] -shl 8)) -band 0x7FFF)
    $endTicks = (([int]$packet[32] -bor ([int]$packet[33] -shl 8)) -band 0x7FFF)
    if ($startTicks -lt 0x2000 -or $startTicks -ge 0x7A00) { return $false }
    if ($endTicks -lt 0x2000 -or $endTicks -ge 0x7A00) { return $false }

    $spanTicks = $endTicks - $startTicks
    if ($spanTicks -lt 0) { $spanTicks += 23040 }
    return ($spanTicks -gt 6 -and $spanTicks -lt 960)
}

function Add-Packet([byte[]]$packet) {
    $script:RateRaw = [int]$packet[4] -bor ([int]$packet[5] -shl 8)

    $startTicks = (([int]$packet[6] -bor ([int]$packet[7] -shl 8)) -band 0x7FFF) - 0x2000
    $endTicks = (([int]$packet[32] -bor ([int]$packet[33] -shl 8)) -band 0x7FFF) - 0x2000
    $startAngle = $startTicks / 64.0
    $endAngle = $endTicks / 64.0
    if ($startAngle -lt 0) { $startAngle += 360.0 }
    if ($endAngle -lt 0) { $endAngle += 360.0 }

    $span = $endAngle - $startAngle
    if ($span -lt 0) { $span += 360.0 }

    for ($i = 0; $i -lt 8; $i++) {
        $offset = 8 + $i * 3
        $rangeWord = [int]$packet[$offset] -bor ([int]$packet[$offset + 1] -shl 8)
        $distance = $rangeWord -band 0x3FFF
        $flags = ($rangeWord -shr 14) -band 0x03
        $quality = [int]$packet[$offset + 2]
        $angle = $startAngle + ($span * $i / 7.0)
        if ($angle -ge 360.0) { $angle -= 360.0 }
        $bin = [int][Math]::Round($angle * 2.0)
        if ($bin -ge 720) { $bin -= 720 }

        if ($flags -eq 0 -and $quality -gt 0 -and
            $distance -gt 0 -and $distance -le $MaxRangeMm) {
            $script:Distances[$bin] = $distance
            $script:Qualities[$bin] = $quality
        } else {
            $script:Distances[$bin] = 0
            $script:Qualities[$bin] = 0
        }
    }
    $script:PacketCount++
}

function Process-RxBuffer {
    while ($script:Rx.Count -ge 4) {
        $headerIndex = -1
        for ($i = 0; $i -le $script:Rx.Count - 4; $i++) {
            if ($script:Rx[$i] -eq 0x55 -and $script:Rx[$i + 1] -eq 0xAA -and
                $script:Rx[$i + 2] -eq 0x03 -and $script:Rx[$i + 3] -eq 0x08) {
                $headerIndex = $i
                break
            }
        }

        if ($headerIndex -lt 0) {
            if ($script:Rx.Count -gt 3) {
                $script:Rx.RemoveRange(0, $script:Rx.Count - 3)
            }
            return
        }

        if ($headerIndex -gt 0) {
            $script:Rx.RemoveRange(0, $headerIndex)
        }
        if ($script:Rx.Count -lt 36) { return }

        $packet = [byte[]]::new(36)
        $script:Rx.CopyTo(0, $packet, 0, 36)
        if (Test-Packet $packet) {
            Add-Packet $packet
            $script:Rx.RemoveRange(0, 36)
        } else {
            $script:RejectedCount++
            $script:Rx.RemoveAt(0)
        }
    }
}

function Read-Lidar([System.IO.Ports.SerialPort]$serial) {
    $available = $serial.BytesToRead
    if ($available -le 0) { return }
    $count = [Math]::Min($available, 8192)
    $bytes = [byte[]]::new($count)
    $read = $serial.Read($bytes, 0, $count)
    $script:BytesReceived += $read
    for ($i = 0; $i -lt $read; $i++) {
        $script:Rx.Add($bytes[$i])
    }
    Process-RxBuffer
}

function Draw-Radar([System.Drawing.Graphics]$graphics, [System.Drawing.Rectangle]$bounds) {
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::FromArgb(248, 250, 252))

    $titleFont = [System.Drawing.Font]::new("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
    $bodyFont = [System.Drawing.Font]::new("Segoe UI", 10)
    $smallFont = [System.Drawing.Font]::new("Consolas", 9)
    $inkBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(30, 41, 59))
    $mutedBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(100, 116, 139))
    $warningBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(194, 65, 12))
    $gridPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(203, 213, 225), 1)
    $axisPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(148, 163, 184), 1)
    $blueBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(47, 111, 235))
    $blueDarkBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(29, 78, 216))
    $blueLightBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(155, 184, 245))
    $robotBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(30, 41, 59))

    try {
        $graphics.DrawString("X-WPFTB LiDAR live scan", $titleFont, $inkBrush, 24, 16)
        $graphics.DrawString(
            "360 deg polar scatter | distance in millimetres | quality controls point tone and size",
            $bodyFont, $mutedBrush, 26, 52
        )

        $elapsed = ([DateTime]::UtcNow - $script:StartedAt).TotalSeconds
        if ($elapsed -lt 0.1) { $elapsed = 0.1 }
        $pps = $script:PacketCount / $elapsed
        $rpm = $script:RateRaw / 60.0
        $stats = "PORT {0}  |  bytes {1}  |  packets {2}  |  {3:N1} pkt/s  |  rate_raw {4}  |  rpm_est {5:N1}" -f `
            $Port, $script:BytesReceived, $script:PacketCount, $pps, $script:RateRaw, $rpm
        $graphics.DrawString($stats, $smallFont, $mutedBrush, 26, 78)

        $plotTop = 108
        $radius = [Math]::Max(80, [Math]::Min($bounds.Width - 120, $bounds.Height - $plotTop - 70) / 2.0)
        $cx = $bounds.Width / 2.0
        $cy = $plotTop + $radius + 10

        for ($ring = 1; $ring -le 4; $ring++) {
            $r = $radius * $ring / 4.0
            $graphics.DrawEllipse($gridPen, [single]($cx - $r), [single]($cy - $r), [single](2 * $r), [single](2 * $r))
            $label = "{0:N1} m" -f (($MaxRangeMm * $ring / 4.0) / 1000.0)
            $graphics.DrawString($label, $smallFont, $mutedBrush, [single]($cx + 5), [single]($cy - $r + 2))
        }

        $graphics.DrawLine($axisPen, [single]$cx, [single]($cy - $radius), [single]$cx, [single]($cy + $radius))
        $graphics.DrawLine($axisPen, [single]($cx - $radius), [single]$cy, [single]($cx + $radius), [single]$cy)
        $graphics.DrawString("0 deg", $smallFont, $inkBrush, [single]($cx - 17), [single]($cy - $radius - 20))
        $graphics.DrawString("90 deg", $smallFont, $inkBrush, [single]($cx + $radius + 8), [single]($cy - 8))
        $graphics.DrawString("180 deg", $smallFont, $inkBrush, [single]($cx - 22), [single]($cy + $radius + 6))
        $graphics.DrawString("270 deg", $smallFont, $inkBrush, [single]($cx - $radius - 51), [single]($cy - 8))

        $valid = 0
        $nearest = $MaxRangeMm
        for ($i = 0; $i -lt 720; $i++) {
            $distance = $script:Distances[$i]
            if ($distance -le 0 -or $distance -gt $MaxRangeMm) { continue }
            $valid++
            if ($distance -lt $nearest) { $nearest = $distance }
            $quality = $script:Qualities[$i]
            $theta = (($i / 2.0) * [Math]::PI / 180.0)
            $r = $radius * $distance / $MaxRangeMm
            $x = $cx + $r * [Math]::Sin($theta)
            $y = $cy - $r * [Math]::Cos($theta)
            $size = [Math]::Min(5.0, 2.0 + $quality / 18.0)
            if ($quality -ge 12) {
                $brush = $blueDarkBrush
            } elseif ($quality -ge 4) {
                $brush = $blueBrush
            } else {
                $brush = $blueLightBrush
            }
            $graphics.FillEllipse($brush, [single]($x - $size / 2), [single]($y - $size / 2), [single]$size, [single]$size)
        }

        $graphics.FillEllipse($robotBrush, [single]($cx - 7), [single]($cy - 7), 14, 14)
        $graphics.DrawLine([System.Drawing.Pens]::White, [single]$cx, [single]$cy, [single]$cx, [single]($cy - 10))
        if ($valid -eq 0) { $nearest = 0 }
        if ($elapsed -ge 3.0 -and $script:PacketCount -eq 0) {
            if ($script:BytesReceived -eq 0) {
                $footer = "NO SERIAL DATA: upload WindowsVisualizerBridge and check LiDAR power, GND, and Arduino D9."
            } else {
                $footer = "SERIAL DATA FOUND, BUT NO VALID PACKETS: confirm the bridge sketch and 500000 USB baud."
            }
            $graphics.DrawString($footer, $smallFont, $warningBrush, 26, [single]($bounds.Height - 34))
        } else {
            $footer = "valid angular bins: {0}/720  |  nearest return: {1} mm  |  max display: {2:N1} m" -f `
                $valid, $nearest, ($MaxRangeMm / 1000.0)
            $graphics.DrawString($footer, $smallFont, $mutedBrush, 26, [single]($bounds.Height - 34))
        }
    } finally {
        $titleFont.Dispose(); $bodyFont.Dispose(); $smallFont.Dispose()
        $inkBrush.Dispose(); $mutedBrush.Dispose(); $warningBrush.Dispose(); $gridPen.Dispose(); $axisPen.Dispose()
        $blueBrush.Dispose(); $blueDarkBrush.Dispose(); $blueLightBrush.Dispose(); $robotBrush.Dispose()
    }
}

$interactivePortSelection = [string]::IsNullOrWhiteSpace($Port)
while ($true) {
    if ($interactivePortSelection) {
        $Port = Select-LidarPort
        if ([string]::IsNullOrWhiteSpace($Port)) { exit 0 }
    }

    try {
        $serial = Open-LidarPort
        break
    } catch {
        [System.Windows.Forms.MessageBox]::Show(
            "Cannot open $Port. Close Arduino Serial Monitor and try again.`n`n$($_.Exception.Message)",
            "LiDAR visualizer"
        ) | Out-Null
        if (-not $interactivePortSelection) { exit 1 }
        $Port = ""
    }
}

if ($SnapshotPath) {
    try {
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        while ($watch.Elapsed.TotalSeconds -lt $DurationSeconds) {
            Read-Lidar $serial
            Start-Sleep -Milliseconds 5
        }
        $bitmap = [System.Drawing.Bitmap]::new(1100, 850)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        Draw-Radar $graphics ([System.Drawing.Rectangle]::new(0, 0, $bitmap.Width, $bitmap.Height))
        $graphics.Dispose()
        $absoluteSnapshot = [System.IO.Path]::GetFullPath($SnapshotPath)
        $bitmap.Save($absoluteSnapshot, [System.Drawing.Imaging.ImageFormat]::Png)
        $bitmap.Dispose()
        Write-Output "snapshot=$absoluteSnapshot packets=$($script:PacketCount)"
    } finally {
        $serial.Close()
        $serial.Dispose()
    }
    exit 0
}

$form = [System.Windows.Forms.Form]::new()
$form.Text = "X-WPFTB LiDAR Visualizer"
$form.ClientSize = [System.Drawing.Size]::new(1080, 820)
$form.MinimumSize = [System.Drawing.Size]::new(760, 620)
$form.StartPosition = [System.Windows.Forms.FormStartPosition]::CenterScreen
$form.BackColor = [System.Drawing.Color]::FromArgb(248, 250, 252)

$panel = [RadarPanel]::new()
$panel.Dock = [System.Windows.Forms.DockStyle]::Fill
$panel.Add_Paint({ param($sender, $eventArgs) Draw-Radar $eventArgs.Graphics $sender.ClientRectangle })
$form.Controls.Add($panel)

$timer = [System.Windows.Forms.Timer]::new()
$timer.Interval = 25
$timer.Add_Tick({
    try {
        Read-Lidar $serial
        $elapsed = ([DateTime]::UtcNow - $script:StartedAt).TotalSeconds
        if ($elapsed -ge 3.0 -and $script:PacketCount -eq 0) {
            if ($script:BytesReceived -eq 0) {
                $form.Text = "X-WPFTB LiDAR Visualizer - no serial data"
            } else {
                $form.Text = "X-WPFTB LiDAR Visualizer - packet format mismatch"
            }
        } else {
            $form.Text = "X-WPFTB LiDAR Visualizer"
        }
        $panel.Invalidate()
    } catch {
        $timer.Stop()
        $form.Text = "X-WPFTB LiDAR Visualizer — serial error"
    }
})
$timer.Start()

$form.Add_FormClosed({
    $timer.Stop()
    $timer.Dispose()
    if ($serial.IsOpen) { $serial.Close() }
    $serial.Dispose()
})

[void]$form.ShowDialog()
