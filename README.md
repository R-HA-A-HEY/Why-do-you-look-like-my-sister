# 真假千金之妳長得像我的妹妹

![遊戲封面](Assets/Resources/Demo/Art/115-1_HAII_text.png)

**Windows x64 · Unity 6 · 智慧人機互動期末作品**

委託人要找失散多年的妹妹。你是接電話的偵探，手邊只有一張白紙。聽完四條線索，畫出你想像中的人，再看看坐到對面的人有多像。

[下載 Windows 試玩版](https://github.com/R-HA-A-HEY/Why-do-you-look-like-my-sister/releases/tag/v0.1.0-preview.3) · [安裝 AI](Docs/AI_SETUP.md) · [串接 API](Docs/API.md) · [程式架構](Docs/ARCHITECTURE.md)

## 三分鐘開始

1. 從上方發行頁下載 **SisterDetective-Windows-x64.zip**，將整包解壓縮至可寫入的短路徑，例如 D:\Sister。GitHub 自動提供的 Source code 是 Unity 原始碼。
2. 直接執行 **StartGame.bat** 進入離線展示。想用 AI 時先執行 **CheckEnvironment.bat** 與 **Install.bat**。遊戲執行中變更模式需重開。
3. 按「接下委託」。教學會自動播放，點一下可提前換句。通話時用滑鼠畫出髮型、眼睛、嘴巴與臉上記號，四句播完後送出。選「照講稿播放」即可聽到 B 版配音。

| 模式 | 選項 | 揭曉 |
|---|---|---|
| 離線展示 | 預設或 6 | 原稿與示範結局，明確標示未評分 |
| AI 辨識 | 2 | Ollama 辨識原稿，顯示四項比對結果 |
| 完整 AI | 1 | 加上本機 Z-Image Turbo 肖像與去背合成 |

## 音量設定

背景音樂、遊戲音效與委託人語音可分開調整。預設為 35%、45%、85%。語音播放期間，配樂會自動降至原音量的 28%。[音訊來源與配樂替換](Docs/AUDIO.md)

## 遊戲畫面

| 接聽委託 | 記錄線索 |
|---|---|
| ![教學](Docs/Images/tutorial.png) | ![畫板](Docs/Images/drawing.png) |
| 離線模式示範結局 | 完整模式的頭頸合成測試 |
| ![離線示範](Docs/Images/offline.png) | ![合成](Docs/Images/NeckFit.png) |

## AI 如何參與遊戲

每局從 5 種髮型、5 種眼部造型、5 種嘴型、3 種記號抽出一組，共 375 種組合。預設使用手寫講稿，在 AI 模式的設定裡可選 Qwen 改寫下一局線索。固定台詞內建 23 段 B 版普通話配音（Qwen3-TTS 合成），包含 3 段教學、18 段線索和 2 種結局。只有未配音的新台詞或音檔缺失時才使用 Windows 中文語音，無法合成時請開啟字幕。

```mermaid
flowchart LR
    A[隨機出題] --> B[講稿或 Qwen 改寫]
    B --> C[通話與手繪]
    C --> D[Gemma 辨識原稿]
    D --> E[依四項特徵比對]
    D --> F[可選 Z-Image 生圖與去背]
    E --> G[揭曉]
    F --> G
```

每項符合得 25 分，至少三項符合即尋親成功。分數反映特徵符合數，無法代表人臉身分或模型信心。繪圖品質、左右位置與漏畫都會影響判讀。生成圖可能移動記號，評分只看原始草稿的辨識結果。

## Unity 開發

用 Unity Hub 開啟專案根目錄，依 ProjectSettings/ProjectVersion.txt 使用 6000.3.30f1。安裝 Windows Build Support，開啟 `Assets/Scenes/DetectiveDemo.unity` 按 Play。預覽版另以 6000.3.13f1 在獨立建置環境驗證。開發模式的 AI 設定放專案根目錄下的 AI 資料夾。

## 團隊與使用範圍

團隊提供封面、角色與玩法設計及委託講稿。另有 AI 輔助製作的圖像與程式。個人署名、原始美術與第三方素材轉授權尚待團隊確認。此版本未授予專案開源授權。模型由使用者從原始來源取得，請遵守各自的授權條款。
