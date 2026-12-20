# 系統與開發入口

| 入口 | 責任 |
|---|---|
| Assets/Scenes/DetectiveDemo.unity | 主場景，UIDocument 與控制器 |
| Assets/Resources/Demo | Demo.uxml 組合六個畫面，Demo.uss 負責樣式，Cases.json 收錄特徵與講稿 |
| Assets/Script/Demo/SisterDemoController.cs | 接案、教學、通話、送出、評分與揭曉 |
| CaseCatalog.cs、DemoSketchBoard.cs | 隨機出題、滑鼠輸入、匯出辨識 PNG 與透明原稿 |
| DemoVoice.cs、SketchIcons.cs | Resources/Demo/VoiceB 依台詞載入錄音，動態台詞以 Windows 語音備援。SketchIcons 負責工具列圖示 |
| GameConfig.cs、LocalCaseAi.cs | 讀取本機設定與呼叫 Ollama |
| LocalPortrait.cs、Assets/StreamingAssets/reveal.py | 由子行程啟動 ComfyUI、生成 384 px 肖像、去背及對齊下巴 |
| RevealPortrait.cs | 生圖失敗時依已辨識的造型合成立繪，髮型未知則保留原稿 |
| Setup/Manage.ps1 | 安裝、環境檢查、切換模式與啟動 |

## 模式與錯誤

離線模式播放講稿，使用範例成功反應，隱藏分數並顯示未評分。辨識模式只比對玩家原稿。完整模式先辨識，再將原稿和辨識特徵送往生圖服務。Ollama 請求逾時為 100 秒，肖像階段等待上限約 95 秒。超時未必會取消 ComfyUI 佇列內的工作。

## 建置與驗證

在專案根目錄開啟 PowerShell。以下使用 Unity Hub 預設位置，輸出目錄可自行替換。建置前請關閉同一專案的 Unity Editor。

```powershell
$env:SISTER_DEMO_BUILD_OUTPUT = "$PWD\Build\Portable\SisterDetective.exe"
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
& $unity -batchmode -nographics -quit -projectPath "$PWD" -buildTarget Win64 -executeMethod SisterDemoWindowsBuild.Run -logFile "$PWD\Build.log"
```

Assets/Editor 內的建置工具會檢查 23 段配音、場景綁定、資源及包含 unknown 的 864 組備援組合。檢查日誌中的 SISTER_UI_SMOKE_OK、SISTER_REVEAL_LAYERS_OK 和最終 Succeeded。這些測試不代表 AI 辨識準確率。

發行時保留 exe、兩個必要資料目錄 D3D12 和 MonoBleedingEdge、SisterDetective_Data、根目錄 DLL 和 UnityCrashHandler64.exe。再複製根目錄四個 bat、Setup、AI/config.example.json、AI/requirements.txt、README.md、Docs 和封面。排除測試程式、DoNotShip、個人設定與模型。

建議逐一測試教學點擊與連播、四句講稿、空白送出、復原、離線結局、辨識錯誤返回重畫、生圖失敗備援，以及跨局分數有無殘留。
