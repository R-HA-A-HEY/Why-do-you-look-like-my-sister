param([ValidateSet('Menu','Full','Vision','Models','Offline','Check','Start','Repair')]$Mode='Menu')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Set-Location -LiteralPath $root
$ai=Join-Path $root AI
$file="$ai\config.json"
$cfg=Get-Content "$ai\config.example.json" -Raw | ConvertFrom-Json
if(Test-Path $file){$cfg=Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json}
$url=$cfg.ollamaUrl.TrimEnd('/')
if(!([uri]$url).IsLoopback -or ([uri]$url).Scheme -ne 'http'){throw 'Local HTTP only'}
$env:OLLAMA_HOST=([uri]$url).Authority
$comfy="$ai\ComfyUI"
$python="$comfy\venv\Scripts\python.exe"
$models=@{
'diffusion_models/z_image_turbo_bf16.safetensors'='2407613050b809ffdff18a4ac99af83ea6b95443ecebdf80e064a79c825574a6'
'text_encoders/qwen_3_4b.safetensors'='6c671498573ac2f7a5501502ccce8d2b08ea6ca2f661c458e708f36b36edfc5a'
'vae/ae.safetensors'='afc8e28272cd15db3919bacdb6918ce9c1ed22e96cb12c4d5ed0fba823529e38'
}
function Confirm-Step {if($LASTEXITCODE -ne 0){throw "Command failed ($LASTEXITCODE)"}}
function Test-Server {
 try{$null=Invoke-RestMethod "$url/api/version" -TimeoutSec 2; return $true}catch{return $false}
}
function Start-Models {
 $exe="$env:LOCALAPPDATA\Programs\Ollama\ollama.exe"
 if(Get-Command ollama.exe -ErrorAction SilentlyContinue){$exe=(Get-Command ollama.exe).Source}
 if(!(Test-Path $exe) -and $Mode -ne 'Start'){
    winget install --id Ollama.Ollama -e
    Confirm-Step
 }
 if(!(Test-Server)){
    Start-Process -FilePath $exe -ArgumentList serve -WindowStyle Hidden
    for($i=0;$i -lt 30;$i++){Start-Sleep -Seconds 1; if(Test-Server){break}}
    if(!(Test-Server)){throw 'Ollama unavailable'}
 }
 if($Mode -eq 'Start'){return}
 $tags=(Invoke-RestMethod "$url/api/tags").models.name
 foreach($name in @($cfg.visionModel,$cfg.textModel)){
    if($name -notin $tags){& $exe pull $name; Confirm-Step}
 }
}
function Install-Portraits {
 if(!(Test-Path "$comfy\main.py")){
    if(!(Get-Command git.exe -ErrorAction SilentlyContinue)){
       winget install --id Git.Git -e
       Confirm-Step
       $env:Path+=";$env:ProgramFiles\Git\cmd"
    }
    if(!(Test-Path "$comfy\.git")){
       git clone --no-checkout https://github.com/Comfy-Org/ComfyUI.git $comfy
       Confirm-Step
    }
    git -C $comfy checkout --detach dff0a4a15887383c90a031e3fd48ebc41f6928e7
    Confirm-Step
 }
 if(!(Test-Path $python)){
    if(!(Get-Command py.exe -ErrorAction SilentlyContinue) -or !(py.exe -3.11 -c 'print(1)' 2>$null)){
       winget install --id Python.Python.3.11 -e
       Confirm-Step
       $env:Path+=";$env:LOCALAPPDATA\Programs\Python\Launcher"
    }
    py.exe -3.11 -m venv "$comfy\venv"
    Confirm-Step
 }
 & $python -m pip install torch==2.10.0 torchvision==0.25.0 torchaudio==2.10.0 --index-url https://download.pytorch.org/whl/cu128
 Confirm-Step
 & $python -m pip install -r "$comfy\requirements.txt" -r "$ai\requirements.txt"
 Confirm-Step
 & $python -c "import torch, scipy, PIL; assert torch.cuda.is_available(), 'CUDA unavailable'"
 Confirm-Step
 New-Item "$ai\models" -ItemType Directory -Force | Out-Null
 $repo='https://huggingface.co/Comfy-Org/z_image_turbo/resolve/6fc90a3b1b653e935a0d175e260736de25b84df5/split_files'
 foreach($key in $models.Keys){
    $dst=Join-Path "$ai\models" (Split-Path $key -Leaf)
    if(Test-Path $dst){
       if((Get-FileHash $dst).Hash -eq $models[$key]){continue}
       throw "Checksum mismatch, move file and retry: $dst"
    }
    curl.exe -fL --retry 3 -C - "$repo/$key" -o "$dst.part"
    Confirm-Step
    if((Get-FileHash "$dst.part").Hash -ne $models[$key]){throw "Checksum mismatch: $dst.part"}
    Move-Item -LiteralPath "$dst.part" -Destination $dst
 }
}
if($Mode -eq 'Menu'){
 Write-Host '1 Full AI (~60 GB free recommended) | 2 Vision | 3 Portrait files only | 4 Check | 5 Repair current mode | 6 Offline'
 $Mode=@{'1'='Full';'2'='Vision';'3'='Models';'4'='Check';'5'='Repair';'6'='Offline'}[(Read-Host 'Choose mode or Enter to exit')]
 if(!$Mode){return}
}
if($Mode -eq 'Check'){
 Get-PSDrive -PSProvider FileSystem | Format-Table Name,Free
 Get-Command git,py,winget,ollama -ErrorAction SilentlyContinue | Format-Table Name,Source
 if(Get-Command nvidia-smi -ErrorAction SilentlyContinue){nvidia-smi --query-gpu=name,memory.total --format=csv}
 Write-Host "Vision $($cfg.recognition) Portrait $($cfg.portraits) Ollama $(Test-Server) Python $(Test-Path $python)"
 if(Test-Server){Write-Host "Models $((Invoke-RestMethod "$url/api/tags").models.name)"}
 foreach($key in $models.Keys){Write-Host "$key $(Test-Path (Join-Path "$ai\models" (Split-Path $key -Leaf)))"}
 try{$null=Invoke-RestMethod "http://127.0.0.1:$($cfg.comfyPort)/system_stats" -TimeoutSec 2; Write-Host 'ComfyUI ready'}catch{Write-Host 'ComfyUI offline (auto-start on Full)'}
 return
}
if($Mode -eq 'Start'){
 if($cfg.recognition){Start-Models}
 $exe="$root\SisterDetective.exe"
 if(!(Test-Path $exe)){throw 'Download the Windows release or use Play in Unity.'}
 Start-Process -FilePath $exe -WorkingDirectory $root
 return
}
if($Mode -eq 'Repair'){
 if($cfg.portraits){$Mode='Full'}elseif($cfg.recognition){$Mode='Vision'}else{$Mode='Offline'}
}
if($Mode -in 'Vision','Full'){Start-Models}
if($Mode -in 'Full','Models'){Install-Portraits}
if($Mode -eq 'Models'){Write-Host 'Portrait files ready. Use Full to enable.'; return}
$cfg.recognition=$Mode -ne 'Offline'
$cfg.portraits=$Mode -eq 'Full'
if(Test-Path $file){Copy-Item $file "$file.$([guid]::NewGuid()).bak"}
[IO.File]::WriteAllText($file,($cfg | ConvertTo-Json))
Write-Host "Mode saved: $Mode. Restart the game."
