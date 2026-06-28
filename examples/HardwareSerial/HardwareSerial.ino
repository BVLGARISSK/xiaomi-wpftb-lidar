#include <XiaomiWPFTBLidar.h>

// Example for boards with an extra hardware UART, such as Arduino Mega.
// Connect LiDAR DOUT to Serial1 RX (Mega pin 19) and share GND.
XiaomiWPFTBLidar lidar(Serial1);

void setup() {
  Serial.begin(115200);
  Serial1.begin(XiaomiWPFTBLidar::kBaudRate);
}
void loop() {
  if (!lidar.update()) return;

  XiaomiWPFTBFrame frame;
  if (!lidar.readFrame(frame)) return;

  for (uint8_t i = 0; i < XiaomiWPFTBLidar::kSampleCount; ++i) {
    const XiaomiWPFTBSample& sample = frame.samples[i];
    if (!sample.valid()) continue;
    Serial.print(sample.angleDeg, 2);
    Serial.print(',');
    Serial.println(sample.distanceMm);
  }
}
