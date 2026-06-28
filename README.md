# Xiaomi X-WPFTB LiDAR

Arduino library, protocol notes, and a live Windows visualizer for the three-wire
`X-WPFTB-V2.6.2` 2D LiDAR used in several Xiaomi and Dreame robot vacuums.

> Status: working, hardware-tested reverse engineering. The ranging data and
> angle encoding are decoded; the final two-byte checksum algorithm is still
> unknown.

[繁體中文說明](README.zh-TW.md)

![Live polar plot from the sensor](docs/assets/lidar_snapshot.png)

## What was confirmed on real hardware

| Item | Value |
|---|---|
| PCB | `X-WPFTB-V2.6.2` |
| Interface | One-way UART output |
| UART | `115200 baud, 8N1`, normal polarity |
| Header | `55 AA 03 08` |
| Packet size | 36 bytes |
| Samples per packet | 8 |
| Distance unit | millimetres |
| Tested host | Arduino Uno, LiDAR DOUT on D9 |

This is **not** the same wire protocol as the publicly documented
`T-WPFTB-V3.2.2`, which uses `230400 baud`, header `55 AA 23 10`, and
60-byte packets.

## Wiring

The photo silkscreen and live capture support this three-wire assignment:

| LiDAR wire | Function | Arduino Uno |
|---|---|---|
| Black/brown | GND | GND |
| Orange | DOUT | D9 in the Uno example |
| Red | VCC | Keep the known-working sensor supply |

Important:

- DOUT is an output from the LiDAR. Never drive it HIGH from the Arduino.
- The Arduino and LiDAR must share ground.
- The red-wire supply voltage was not established by UART analysis. Measure it
  before changing the original power arrangement.
- D8 is only an unused `SoftwareSerial` TX placeholder in the Uno example and
  should remain disconnected.

## Arduino library quick start

Download this repository as a ZIP, then in Arduino IDE use:

`Sketch > Include Library > Add .ZIP Library...`

Open `File > Examples > Xiaomi WPFTB LiDAR > UnoSerialMonitor`.

```cpp
#include <SoftwareSerial.h>
#include <XiaomiWPFTBLidar.h>

SoftwareSerial lidarUart(9, 8); // RX=D9, unused TX=D8
XiaomiWPFTBLidar lidar(lidarUart);

void setup() {
  Serial.begin(250000);
  lidarUart.begin(XiaomiWPFTBLidar::kBaudRate);
}

void loop() {
  lidar.update();

  XiaomiWPFTBFrame frame;
  if (!lidar.readFrame(frame)) return;

  for (uint8_t i = 0; i < XiaomiWPFTBLidar::kSampleCount; ++i) {
    const XiaomiWPFTBSample &point = frame.samples[i];
    if (!point.valid()) continue;
    Serial.print(point.angleDeg, 2);
    Serial.print(',');
    Serial.println(point.distanceMm);
  }
}
```

The library performs no dynamic allocation. It exposes angle, distance,
quality, flags, packet counters, the raw trailing checksum field, and a
provisional RPM estimate.

### Uno performance note

`SoftwareSerial` at 115200 baud is close to the practical limit of an Uno.
The included Uno example throttles text output. A Mega, ESP32, RP2040, or other
board with a spare hardware UART is preferable for continuous acquisition.

## Live Windows visualizer

1. Upload `examples/WindowsVisualizerBridge/WindowsVisualizerBridge.ino`.
2. Close Arduino Serial Monitor so it releases the COM port.
3. Double-click `tools/windows-visualizer/Start_LiDAR_Visualizer.bat`.
4. Select the Arduino COM port from the drop-down list and click **Connect**.

The bridge reads the LiDAR at 115200 baud and forwards validated 36-byte packets
over USB serial at 500000 baud. The visualizer uses only Windows PowerShell,
WinForms, and `System.IO.Ports`; it installs nothing and makes no network calls.

A native self-contained .NET 8 WinForms version is also available under
[`tools/dotnet-visualizer`](tools/dotnet-visualizer). It adds an integrated COM
selector, background serial reading, connection diagnostics, and PNG export.

## Documentation

- [Wire protocol](docs/protocol.md)
- [Reverse-engineering notes](docs/reverse-engineering.md)
- [Windows visualizer](tools/windows-visualizer/README.md)
- [.NET Windows visualizer](tools/dotnet-visualizer/README.md)
- [Contributing](CONTRIBUTING.md)

## Known gaps

- The checksum/CRC algorithm for bytes 34–35 is not yet identified.
- `rpmEstimate = rateRaw / 60` matches the observed magnitude but still needs an
  external tachometer check.
- Supply voltage, current draw, logic thresholds, and optical internals were not
  characterized in this work.

## License

MIT. See [LICENSE](LICENSE).
