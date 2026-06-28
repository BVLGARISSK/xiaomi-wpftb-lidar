#include "XiaomiWPFTBLidar.h"

XiaomiWPFTBLidar::XiaomiWPFTBLidar(Stream& input)
    : _input(input),
      _packetIndex(0),
      _frameReady(false),
      _packetCount(0),
      _rejectedCount(0) {}

bool XiaomiWPFTBLidar::update() {
  bool decoded = false;
  while (_input.available() > 0) {
    const int value = _input.read();
    if (value >= 0 && acceptByte(static_cast<uint8_t>(value))) {
      decoded = true;
    }
  }
  return decoded;
}
bool XiaomiWPFTBLidar::available() const {
  return _frameReady;
}

bool XiaomiWPFTBLidar::readFrame(XiaomiWPFTBFrame& out) {
  if (!_frameReady) return false;
  out = _latestFrame;
  _frameReady = false;
  return true;
}

uint32_t XiaomiWPFTBLidar::packetCount() const {
  return _packetCount;
}

uint32_t XiaomiWPFTBLidar::rejectedCount() const {
  return _rejectedCount;
}

void XiaomiWPFTBLidar::reset() {
  _packetIndex = 0;
  _frameReady = false;
  _packetCount = 0;
  _rejectedCount = 0;
}

bool XiaomiWPFTBLidar::acceptByte(uint8_t value) {
  if (_packetIndex == 0) {
    if (value == 0x55) _packet[_packetIndex++] = value;
    return false;
  }

  if (_packetIndex == 1) {
    if (value == 0xAA) {
      _packet[_packetIndex++] = value;
    } else if (value == 0x55) {
      _packet[0] = value;
    } else {
      _packetIndex = 0;
    }
    return false;
  }

  _packet[_packetIndex++] = value;
  if (_packetIndex < kPacketSize) return false;

  _packetIndex = 0;
  if (!packetIsPlausible(_packet)) {
    ++_rejectedCount;
    return false;
  }

  decodePacket(_packet);
  ++_packetCount;
  _frameReady = true;
  return true;
}

bool XiaomiWPFTBLidar::packetIsPlausible(const uint8_t* packet) const {
  if (packet[0] != 0x55 || packet[1] != 0xAA ||
      packet[2] != 0x03 || packet[3] != 0x08) {
    return false;
  }

  const uint16_t rateRaw = readU16(packet + 4);
  if (rateRaw < 15000 || rateRaw > 25000) return false;

  const uint16_t startTicks = readU16(packet + 6) & 0x7FFF;
  const uint16_t endTicks = readU16(packet + 32) & 0x7FFF;
  if (startTicks < 0x2000 || startTicks >= 0x7A00) return false;
  if (endTicks < 0x2000 || endTicks >= 0x7A00) return false;

  int32_t spanTicks = static_cast<int32_t>(endTicks) - startTicks;
  if (spanTicks < 0) spanTicks += 23040;
  return spanTicks > 6 && spanTicks < 960;
}

void XiaomiWPFTBLidar::decodePacket(const uint8_t* packet) {
  _latestFrame.rateRaw = readU16(packet + 4);
  // Working hypothesis from live data: rateRaw is 0.1 degree/second,
  // making RPM = rateRaw / 60. This field still needs tachometer validation.
  _latestFrame.rpmEstimate = _latestFrame.rateRaw / 60.0f;
  _latestFrame.startAngleDeg = decodeAngle(readU16(packet + 6));
  _latestFrame.endAngleDeg = decodeAngle(readU16(packet + 32));
  _latestFrame.checksumRaw = readU16(packet + 34);

  float span = _latestFrame.endAngleDeg - _latestFrame.startAngleDeg;
  if (span < 0.0f) span += 360.0f;
  const float step = span / (kSampleCount - 1);

  for (uint8_t i = 0; i < kSampleCount; ++i) {
    const uint8_t offset = 8 + i * 3;
    const uint16_t rangeWord = readU16(packet + offset);
    XiaomiWPFTBSample& sample = _latestFrame.samples[i];
    sample.angleDeg = _latestFrame.startAngleDeg + step * i;
    if (sample.angleDeg >= 360.0f) sample.angleDeg -= 360.0f;
    sample.distanceMm = rangeWord & 0x3FFF;
    sample.flags = static_cast<uint8_t>(rangeWord >> 14);
    sample.quality = packet[offset + 2];
  }
}

uint16_t XiaomiWPFTBLidar::readU16(const uint8_t* data) {
  return static_cast<uint16_t>(data[0]) |
         (static_cast<uint16_t>(data[1]) << 8);
}

float XiaomiWPFTBLidar::decodeAngle(uint16_t encoded) {
  int32_t ticks = static_cast<int32_t>(encoded & 0x7FFF) - 0x2000;
  float degrees = ticks / 64.0f;
  while (degrees < 0.0f) degrees += 360.0f;
  while (degrees >= 360.0f) degrees -= 360.0f;
  return degrees;
}
