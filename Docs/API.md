# 串接本機 API

複製 AI/config.example.json 為同一目錄的 config.json，或用 Install.bat 建立。發行版從 exe 旁的 AI 讀取，Unity Editor 從專案根目錄的 AI 讀取。重新開啟遊戲後生效。預設兩個開關關閉，載入失敗回到離線展示。不要提交 config.json、備份或個人金鑰。

| 欄位 | 用途 |
|---|---|
| recognition | true 啟用本機辨識，false 關閉所有 AI |
| portraits | 辨識開啟時才可啟用，需另外安裝生圖環境 |
| ollamaUrl | 預設 http://127.0.0.1:11434，僅限本機 HTTP，勿附加 /api/chat |
| comfyPort | 預設 18291，請選未使用的本機埠 1024–65535 |
| textModel | 可在「下局口述線索」選取的模型，預設使用固定講稿 |
| visionModel | 預設辨識模型，須支援圖片輸入。實際選項以遊戲設定為準 |

## 驗證 Ollama

已經安裝 Ollama 的使用者可以單獨執行 ollama serve。服務正在運行時無須重啟。StartGame.bat 也會依設定自動啟動。

```powershell
Invoke-RestMethod http://127.0.0.1:11434/api/tags
$payload = @{
    model = 'gemma4:12b'
    messages = @(@{role='user';content='Return JSON with field ok set to true.'})
    stream = $false
    think = $false
    format = 'json'
    keep_alive = 0
} | ConvertTo-Json -Depth 6
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:11434/api/chat -ContentType application/json -Body $payload
```

遊戲使用 [Ollama Chat](https://docs.ollama.com/api/chat)。替代服務須支援相同格式。圖像輸入放在 messages[0].images 陣列，內容是 PNG 的 Base64 字串。遊戲從 message.content 字串解析 JSON。辨識輸出範例如下。

```json
{"hair":"hair_long","eyes":"eye_square","mouth":"mouth_o","mark":"unknown"}
```

有效值依 Assets/Resources/Demo/Cases.json 各組 id，無法判斷填 unknown。講稿模型則回傳含四句字串的 clues 陣列。逾時、未知 id、空回覆會進入錯誤處理。替換非相容服務時修改 Assets/Script/Demo/LocalCaseAi.cs 的 Chat 方法。此版不提供外部付費雲端的金鑰欄位。

## 驗證 ComfyUI

完整模式啟動時會讀取 AI/ComfyUI/venv/Scripts/python.exe，透過 SISTER_PORT 傳入埠號。在指定埠發現相容服務會直接沿用，請確保該服務是自己的且模型名稱相符。

```powershell
Invoke-RestMethod http://127.0.0.1:18291/system_stats
```

Assets/StreamingAssets/reveal.py 會 POST /upload/image 上傳玩家原稿，POST /prompt 提交圖生圖節點，輪詢 GET /history/{prompt_id}，再從 /view 取得 PNG。模型路徑由 AI/runtime/game-models.yaml 指向 AI/models。修改模型需同步修改 workflow() 的載入節點和安裝腳本的檔案校驗值。
