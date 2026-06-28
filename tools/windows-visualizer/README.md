# Windows live visualizer

This folder contains a standalone polar visualizer for the binary bridge
example. It uses Windows PowerShell, WinForms, and `System.IO.Ports` only.

## Run

1. Upload `examples/WindowsVisualizerBridge/WindowsVisualizerBridge.ino`.
2. Close Arduino Serial Monitor.
3. Double-click `Start_LiDAR_Visualizer.bat`.
4. Close the plot window to stop.

The default port is COM3 and the USB serial speed is 500000 baud. Edit the BAT
file if Windows assigned a different port.

Display conventions:

- 0 degrees is up, 90 right, 180 down, and 270 left.
- Concentric circles show distance; the default maximum is 4 m.
- Blue points are valid returns.
- Point tone and size reflect the quality byte.
- Invalid/no-return measurements are omitted.

The script does not access the network or install dependencies.
