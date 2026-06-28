# Windows live visualizer

This folder contains a standalone polar visualizer for the binary bridge
example. It uses Windows PowerShell, WinForms, and `System.IO.Ports` only.

## Run

1. Upload `examples/WindowsVisualizerBridge/WindowsVisualizerBridge.ino`.
2. Close Arduino Serial Monitor.
3. Double-click `Start_LiDAR_Visualizer.bat`.
4. Choose the Arduino COM port from the drop-down list and click **Connect**.
5. Close the plot window to stop.

Click **Refresh** if the Arduino was connected after the selector opened. The
USB serial speed is 500000 baud. For unattended use, the selector can be
bypassed with `Xiaomi_WPFTB_visualizer.ps1 -Port COM5`.

If the window reports **no serial data**, upload
`WindowsVisualizerBridge.ino` again and check LiDAR power, common ground, and
the DOUT-to-D9 connection. If it reports **packet format mismatch**, verify that
the bridge USB baud is 500000.

Display conventions:

- 0 degrees is up, 90 right, 180 down, and 270 left.
- Concentric circles show distance; the default maximum is 4 m.
- Blue points are valid returns.
- Point tone and size reflect the quality byte.
- Invalid/no-return measurements are omitted.

The script does not access the network or install dependencies.
