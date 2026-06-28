# .NET Windows visualizer

Native Windows Forms visualizer for the Arduino binary bridge. It provides a
COM-port selector, background serial reading, live packet diagnostics, a polar
point-cloud view, and PNG export.

## Run the prebuilt EXE

1. Upload `examples/WindowsVisualizerBridge/WindowsVisualizerBridge.ino`.
2. Close Arduino Serial Monitor so it releases the COM port.
3. Start `XiaomiWpftbLidarVisualizer.exe`.
4. Select the Arduino COM port and click **Connect**.

The published `win-x64` executable is self-contained and does not require a
separate .NET runtime installation.

## Build

```powershell
dotnet restore
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The Arduino bridge receives the LiDAR at 115200 baud and sends validated
36-byte packets to this application over USB serial at 500000 baud.
