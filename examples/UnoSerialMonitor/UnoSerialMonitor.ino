#include <SoftwareSerial.h>
#include <XiaomiWPFTBLidar.h>

// LiDAR orange DOUT -> Uno D9
// LiDAR GND         -> Uno GND
// D8 is an unused SoftwareSerial TX pin; leave it disconnected.
SoftwareSerial lidarUart(9, 8);
XiaomiWPFTBLidar lidar(lidarUart);

void setup() {
  Serial.begin(250000);
  lidarUart.begin(XiaomiWPFTBLidar::kBaudRate);
  Serial.println(F("X-WPFTB LiDAR library example"));
}
void loop() {
  lidar.update();

  XiaomiWPFTBFrame frame;
  if (!lidar.readFrame(frame)) return;

  // Throttle text output so SoftwareSerial can keep up at 115200 baud.
  if ((lidar.packetCount() & 0x0F) != 1) return;

  Serial.print(F("packet="));
  Serial.print(lidar.packetCount());
  Serial.print(F(" rate_raw="));
  Serial.print(frame.rateRaw);
  Serial.print(F(" rpm_est="));
  Serial.println(frame.rpmEstimate, 1);

  Serial.println(F("angle_deg,distance_mm,quality,flags,valid"));
  for (uint8_t i = 0; i < XiaomiWPFTBLidar::kSampleCount; ++i) {
    const XiaomiWPFTBSample& sample = frame.samples[i];
    Serial.print(sample.angleDeg, 2);
    Serial.print(',');
    Serial.print(sample.distanceMm);
    Serial.print(',');
    Serial.print(sample.quality);
    Serial.print(',');
    Serial.print(sample.flags);
    Serial.print(',');
    Serial.println(sample.valid() ? 1 : 0);
  }
  Serial.println();
}
