# Windows 本機安裝

預設離線版不需要 Python、模型、付費 API 或網路。完整模式以 NVIDIA CUDA 環境為目標。原開發電腦為 RTX 5070 Ti Laptop 12 GB、64 GB RAM，這是參考環境，非最低規格。首次下載建議預留至少 60 GB，另留意系統碟 Ollama 與套件快取空間。模型冷啟動可能超過 30 秒。

## 安裝選單

在可寫入的解壓縮目錄執行 **CheckEnvironment.bat** 檢查磁碟、GPU、工具、模型和服務，接著執行 **Install.bat**。Windows 需要可使用 PowerShell 5.1、curl 和 winget。請先閱讀下方授權。下載過程可能出現系統安裝提示。

| 選項 | 動作 |
|---|---|
| 1 Full | 依序安裝辨識、生圖環境，完成後啟用兩者 |
| 2 Vision | 沿用或安裝 Ollama，取得兩個模型，停用生圖 |
| 3 Models | 與 DownloadModels.bat 相同，只準備生圖環境和權重，不改模式 |
| 4 Check | 顯示狀態，未啟動遊戲時 ComfyUI 可為 offline |
| 5 Repair | 重新檢查與補裝目前設定的模式，第一次安裝失敗請重新選 1 或 2 |
| 6 Offline | 關閉辨識與生圖，不刪除既有模型 |

Ollama 是電腦共用的服務。安裝程式不刪除模型，已有相同名稱會沿用。ComfyUI、Python 虛擬環境、模型和日誌分別放在 AI/ComfyUI、AI/ComfyUI/venv、AI/models、AI/runtime。完整安裝會另外下載三個權重，合計約 20.7 GB。已有檔案可先複製到 AI/models，再使用 1 驗證 SHA-256。請勿直接指定其他專案的工作目錄。

## 手動準備與來源

可先從 [Ollama](https://ollama.com/download/windows)、[Python 3.11](https://www.python.org/downloads/windows/) 和 [Git](https://git-scm.com/download/win) 安裝，重開終端機後執行以下指令。

```powershell
ollama pull gemma4:12b
ollama pull qwen3.5:4b
.\Install.bat
```

- [Gemma 4](https://ollama.com/library/gemma4:12b) 用於圖像辨識。[Qwen 3.5](https://ollama.com/library/qwen3.5:4b) 用於改寫線索。
- [ComfyUI 固定版本](https://github.com/Comfy-Org/ComfyUI/tree/dff0a4a15887383c90a031e3fd48ebc41f6928e7) 配合 [PyTorch 2.10.0 CUDA 12.8](https://pytorch.org/get-started/previous-versions/)。完整模式需要相容的 NVIDIA 驅動。
- [Z-Image Turbo 模型卡及授權](https://huggingface.co/Comfy-Org/z_image_turbo) · [固定下載版本](https://huggingface.co/Comfy-Org/z_image_turbo/tree/6fc90a3b1b653e935a0d175e260736de25b84df5/split_files)。三個檔案為 z_image_turbo_bf16.safetensors、qwen_3_4b.safetensors 與 ae.safetensors。文字編碼器和 Ollama 的 Qwen 為不同檔案。

## 排錯與清理

- 安裝失敗會保留原模式。校驗失敗時移開錯誤訊息指定的檔案後重試。遇到 winget 找不到指令，請安裝 Windows 應用程式安裝程式或先手動安裝相依工具。
- 固定講稿使用內建配音。AI 改寫後只有文字時，檢查 Windows 中文語音套件。辨識失敗可保留原稿返回畫板。顯示生圖失敗時先看 AI/runtime/game-server.log，再檢查 CUDA、模型與埠號。
- 關閉遊戲後本機服務可能繼續運作。草稿和生成結果可能暫存在 AI/runtime、ComfyUI/temp 或 Unity 快取。分享前請勿打包整個安裝目錄。
- 移除時先關閉遊戲及該副本啟動的 ComfyUI，再移除解壓縮目錄。共用 Ollama、Python、Git 與系統快取不會一起移除。
