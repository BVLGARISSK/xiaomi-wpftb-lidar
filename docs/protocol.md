# X-WPFTB-V2.6.2 wire protocol

This document describes the packet format observed on one working
`X-WPFTB-V2.6.2` unit. It is empirical, not vendor documentation.

## Transport

- One-way UART from LiDAR to host
- 115200 baud
- 8 data bits, no parity, 1 stop bit
- Normal polarity; idle HIGH
- Little-endian multi-byte values

## Packet layout

Every accepted packet is 36 bytes and contains 8 samples.

| Offset | Size | Meaning |
|---:|---:|---|
| 0 | 2 | Sync word: `55 AA` |
| 2 | 1 | Packet type: `03` |
| 3 | 1 | Sample count: `08` |
| 4 | 2 | `rateRaw` |
| 6 | 2 | Encoded start angle |
| 8 | 24 | 8 × `(rangeLo, rangeHi, quality)` |
| 32 | 2 | Encoded end angle |
| 34 | 2 | Raw checksum field, algorithm unknown |

## Angles

```text
ticks = (encodedWord & 0x7FFF) - 0x2000
angleDegrees = ticks / 64.0
```

Normalize the result to `[0, 360)`. The eight sample angles are evenly
interpolated between the packet start and end angles. If the end angle is less
than the start angle, add 360 degrees before interpolation.

## Range samples

```text
rangeWord   = rangeLo | (rangeHi << 8)
distanceMm  = rangeWord & 0x3FFF
flags       = rangeWord >> 14
quality     = third byte
```

The implementation treats a sample as valid when:

```text
flags == 0 && quality > 0 && distanceMm > 0
```

Observed invalid/no-return samples often contain zero distance with flag 2.

## Example packet

```text
55 aa 03 08 fa 4d c2 f0
b6 0a 05 b0 0a 05 ad 0a 05 a7 0a 05
a3 0a 06 cb 0a 01 6e 0d 03 5a 0a 05
55 f2 1a 0c
```

Interpretation:

- `rateRaw = 0x4DFA = 19962`
- start angle encoded by `C2 F0`
- eight three-byte samples
- end angle encoded by `55 F2`
- trailing raw checksum field `1A 0C`

## `rateRaw`

The observed value was typically around 19900–20100. If the unit is 0.1
degree/second, then:

```text
RPM = rateRaw / 60
```

This produces about 332–335 RPM, a plausible value. It remains a working
hypothesis until checked with an independent tachometer.

## Checksum status

The final two bytes change with packet content and are likely a checksum or
CRC. Common CRC-16 variants tested against captured frames did not match. The
library preserves this field as `checksumRaw` but currently validates frames by
sync word, type, sample count, rate range, angle range, and angular span.
