# 小米／Dreame X-WPFTB 光達

這是針對三線 `X-WPFTB-V2.6.2` 二維光達所做的 Arduino 函式庫、通訊協定文件與 Windows 即時點雲視覺化工具。

本專案使用實體光達與 Arduino Uno 實測完成。角度、距離、品質與旗標已解碼；封包最後兩個 bytes 的 checksum/CRC 演算法仍未確認。

![實測即時點雲](docs/assets/lidar_snapshot.png)

## 實測規格

| 項目 | 結果 |
|---|---|
| PCB | `X-WPFTB-V2.6.2` |
| 介面 | 單向 UART 輸出 |
| UART | `115200 baud, 8N1`，正常極性 |
| 封包頭 | `55 AA 03 08` |
| 封包長度 | 36 bytes |
| 每包測距點 | 8 |
| 距離單位 | mm |
| 實測主控 | Arduino Uno，DOUT 接 D9 |

它不同於網路上已有資料的 `T-WPFTB-V3.2.2`；後者是 `230400 baud / 55 AA 23 10 / 60 bytes`，不能直接套用。

## 接線

| 光達線 | 功能 | Arduino Uno |
|---|---|---|
| 黑／棕 | GND | GND |
| 橘 | DOUT | D9 |
| 紅 | VCC | 維持已知可工作的原供電方式 |

注意：

- DOUT 是光達的輸出腳，Arduino 不可對它輸出 HIGH。
- Arduino 與光達必須共地。
- UART 逆向沒有證明紅線供電電壓；變更供電前請先量測。
- Uno 範例中的 D8 只是 `SoftwareSerial` 未使用的 TX 腳，不要接線。

## Arduino IDE 使用

1. 將本 repository 下載為 ZIP。
2. Arduino IDE 選擇 `草稿 > 匯入程式庫 > 加入 .ZIP 程式庫...`。
3. 開啟 `檔案 > 範例 > Xiaomi WPFTB LiDAR > UnoSerialMonitor`。
4. 上傳後將 Serial Monitor 設為 `250000 baud`。

核心 API：

- `update()`：讀取並解析 UART 緩衝區。
- `available()`：是否有新 frame。
- `readFrame(frame)`：取得最新 frame。
- `packetCount()`：成功解析封包數。
- `rejectedCount()`：格式或合理性檢查未通過的封包數。
- `reset()`：清除解析狀態與計數。

每個 `XiaomiWPFTBSample` 提供：

- `angleDeg`
- `distanceMm`
- `quality`
- `flags`
- `valid()`

Uno 的 `SoftwareSerial` 在 115200 baud 已接近極限；長時間連續使用建議改用有額外硬體 UART 的 Mega、ESP32 或 RP2040。

## Windows 即時雷達圖

1. 上傳 `examples/WindowsVisualizerBridge/WindowsVisualizerBridge.ino`。
2. 關閉 Arduino Serial Monitor，避免占用 COM 埠。
3. 雙擊 `tools/windows-visualizer/Start_LiDAR_Visualizer.bat`。
4. 從下拉式選單選擇 Arduino 的 COM 埠，再按 **Connect**。

視覺化只使用 Windows 內建 PowerShell、WinForms 與 `System.IO.Ports`，不會安裝軟體，也不會連網。

另有 [`tools/dotnet-visualizer`](tools/dotnet-visualizer) 原生 .NET 8
WinForms 版本，提供整合式 COM 選單、背景序列埠讀取、連線診斷及 PNG 匯出。

## 文件

- [通訊協定](docs/protocol.md)
- [逆向過程](docs/reverse-engineering.md)
- [Windows 視覺化說明](tools/windows-visualizer/README.md)
- [.NET Windows 視覺化說明](tools/dotnet-visualizer/README.md)

## 尚未完成

- bytes 34–35 的 checksum/CRC 演算法。
- `rpmEstimate = rateRaw / 60` 的假設仍需外部轉速計驗證。
- 電源電壓、耗電、邏輯閾值與光學內部結構尚未量測。

## 授權

MIT，詳見 [LICENSE](LICENSE)。
