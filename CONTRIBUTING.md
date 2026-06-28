# Contributing

Reports from other `X-WPFTB` revisions are especially useful.

Please include, when safe to share:

- exact PCB revision
- robot model
- UART baud and polarity
- a short raw hexadecimal capture
- expected and observed geometry
- logic-analyzer or oscilloscope timing details

Do not publish device serial numbers, account information, Wi-Fi credentials, or
other unrelated identifiers from a donor robot.

For protocol changes, keep parsing deterministic and avoid dynamic allocation
on AVR targets. Compile at least the Uno and Mega examples before submitting.
