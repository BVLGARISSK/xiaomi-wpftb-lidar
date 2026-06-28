#ifndef XIAOMI_WPFTB_LIDAR_H
#define XIAOMI_WPFTB_LIDAR_H

#include <Arduino.h>
#include <Stream.h>

struct XiaomiWPFTBSample {
  float angleDeg;
  uint16_t distanceMm;
  uint8_t quality;
  uint8_t flags;

  bool valid() const {
    return flags == 0 && quality > 0 && distanceMm > 0;
  }
};

struct XiaomiWPFTBFrame {
  uint16_t rateRaw;
  float rpmEstimate;
  float startAngleDeg;
  float endAngleDeg;
  uint16_t checksumRaw;
  XiaomiWPFTBSample samples[8];
};

class XiaomiWPFTBLidar {
 public:
  static const uint32_t kBaudRate = 115200UL;
  static const uint8_t kPacketSize = 36;
  static const uint8_t kSampleCount = 8;

  explicit XiaomiWPFTBLidar(Stream& input);

  // Consume all currently buffered bytes. Returns true if at least one new
  // valid frame was decoded during this call.
  bool update();

  // True when a decoded frame is waiting to be read.
  bool available() const;

  // Copy the newest decoded frame to out and clear the ready flag.
  bool readFrame(XiaomiWPFTBFrame& out);

  uint32_t packetCount() const;
  uint32_t rejectedCount() const;
  void reset();

 private:
  Stream& _input;
  uint8_t _packet[kPacketSize];
  uint8_t _packetIndex;
  bool _frameReady;
  uint32_t _packetCount;
  uint32_t _rejectedCount;
  XiaomiWPFTBFrame _latestFrame;

  bool acceptByte(uint8_t value);
  bool packetIsPlausible(const uint8_t* packet) const;
  void decodePacket(const uint8_t* packet);

  static uint16_t readU16(const uint8_t* data);
  static float decodeAngle(uint16_t encoded);
};

#endif
