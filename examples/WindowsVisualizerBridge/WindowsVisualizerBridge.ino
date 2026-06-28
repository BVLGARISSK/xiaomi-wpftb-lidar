#include <Arduino.h>
#include <SoftwareSerial.h>

// Binary bridge for the live PC visualizer.
// LiDAR DOUT -> D9. D8 is unused and must remain disconnected.
// LiDAR side: 115200 8N1. USB side: 500000 baud.

constexpr uint8_t LIDAR_RX = 9;
constexpr uint8_t UNUSED_TX = 8;
constexpr uint8_t PACKET_SIZE = 36;

SoftwareSerial lidar(LIDAR_RX, UNUSED_TX, false);
uint8_t packet[PACKET_SIZE];
uint8_t packetIndex = 0;

uint16_t readU16(const uint8_t *p) {
  return uint16_t(p[0]) | (uint16_t(p[1]) << 8);
}

bool packetIsPlausible(const uint8_t *p) {
  if (p[0] != 0x55 || p[1] != 0xAA || p[2] != 0x03 || p[3] != 0x08) {
    return false;
  }

  const uint16_t rateRaw = readU16(p + 4);
  if (rateRaw < 15000 || rateRaw > 25000) return false;

  const uint16_t startTicks = readU16(p + 6) & 0x7FFF;
  const uint16_t endTicks = readU16(p + 32) & 0x7FFF;
  if (startTicks < 0x2000 || startTicks >= 0x7A00) return false;
  if (endTicks < 0x2000 || endTicks >= 0x7A00) return false;

  int32_t spanTicks = int32_t(endTicks) - int32_t(startTicks);
  if (spanTicks < 0) spanTicks += 23040;
  return spanTicks > 6 && spanTicks < 960;  // 0.1 to 15 degrees.
}

void acceptByte(uint8_t value) {
  if (packetIndex == 0) {
    if (value == 0x55) packet[packetIndex++] = value;
    return;
  }

  if (packetIndex == 1) {
    if (value == 0xAA) {
      packet[packetIndex++] = value;
    } else if (value == 0x55) {
      packet[0] = value;
    } else {
      packetIndex = 0;
    }
    return;
  }

  packet[packetIndex++] = value;
  if (packetIndex < PACKET_SIZE) return;

  packetIndex = 0;
  if (packetIsPlausible(packet)) {
    Serial.write(packet, PACKET_SIZE);
  }
}

void setup() {
  pinMode(LED_BUILTIN, OUTPUT);
  Serial.begin(500000);
  lidar.begin(115200);
  lidar.listen();
}

void loop() {
  while (lidar.available()) {
    acceptByte(uint8_t(lidar.read()));
  }
}
