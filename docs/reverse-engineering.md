# Reverse-engineering notes

## Scope

This work reverse-engineered the external data interface of a working
`X-WPFTB-V2.6.2` LiDAR. It did not extract firmware or reconstruct the complete
electronics and optics.

## Method

1. **Board inspection**
   - Identified the PCB marking `X-WPFTB-V2.6.2`.
   - Used silkscreen and continuity-level observations to distinguish the
     three-wire host connection from the separate two-wire motor connector.
   - Kept the Arduino data pin input-only.

2. **Passive timing capture**
   - Connected LiDAR DOUT to Arduino Uno D9.
   - Recorded pin-change timing with Timer1 at 16 MHz without driving the line.
   - Transition intervals clustered around 138–139 timer ticks, establishing a
     bit period of about 8.68 µs and therefore 115200 baud.
   - Long idle periods and transition direction established normal UART
     polarity rather than inverted UART.

3. **Frame synchronization**
   - A similar public project for `T-WPFTB-V3.2.2` suggested 230400 baud and
     `55 AA 23 10`, but that format did not decode this unit.
   - Correct capture repeatedly produced `55 AA 03 08`.
   - Header spacing established a fixed 36-byte frame with eight three-byte
     samples.

4. **Field inference**
   - Start/end words changed monotonically with rotation and fit a 1/64-degree
     angle scale with a `0x2000` offset.
   - Each two-byte range word correlated with real object distance in
     millimetres.
   - The upper two range bits behaved as flags; the third byte behaved as
     return quality.

5. **End-to-end validation**
   - Parsed frames were converted to Cartesian points and rendered as a 360°
     polar plot.
   - Captured walls and nearby objects produced continuous geometric contours.
   - A five-second validation run accepted more than 600 packets and populated
     over 500 of 720 half-degree display bins.

## What this proves

- The payload is structured binary data, not encrypted data.
- UART parameters, framing, distance, angle, quality, and flags are usable.
- The protocol can be consumed on an Arduino Uno and visualized on Windows.

## Open questions

- Exact checksum/CRC algorithm
- Exact physical meaning and scale of `rateRaw`
- Supply voltage/current characteristics
- Whether other PCB or firmware revisions use the same packet type
- Optical calibration and systematic angular/range error

Contributions with captures from additional units are welcome.
