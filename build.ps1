param([ValidateSet('Release','Recovered','AutoProgress','AutoBoard','AutoReview','AutoWiring','AutoWireEdit','AutoReviewTrace','AutoCapCutWeb','TtsParity','CapCutParity','CapCutAudio','EditVideoLayout','EditVideoParity','VideoTransform','VideoPresets','VideoPresetParity','EditWaveParity','EditAudioLayer','EditTextParity','EditTextAdvanced','EditCropSubtitles','EditMusicWaveform','EditTransitions','StandaloneIcons','EditVisualEffects','EditVideoAudit','EditVideoAuditShort','EditVideoGroups','EditVideoTransformLayout','EditVideoPreviewToolbar','EditVideoSpeechSidebar','EditVideoRecording','EditVideoAutosave','EditVideoLayerOrder','ResourcesAudit','ResourceInstallers','MangaCpuLive','MangaPageLive','AiConfiguration','AiWebFallback','DubbingSettings','ComicSettings','DubbingForm','DubbingAudit','DubbingVieNeu','DubbingLogic','DubbingCapCutConnection','CapCutCatalog','CapCutVoiceCatalog','ComicSettingsV190','ReviewSettingsV190','TtsSettingsV190','SubtitleSettingsV190','DownloadSettingsV190','McpSettingsV190','McpWindowV190','KhoV190','MangaShelfV190','MangaChapterV190','RnvV190','RnvV191','RnvKey191','CapCutStream191','CapCutKuwacomV1','CapCutDirect192','CapCutDirect197','CapCutRoutes197')][string]$Configuration='Release')
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$speech=Get-ChildItem (Join-Path $env:windir 'Microsoft.NET/assembly/GAC_MSIL/System.Speech') -Recurse -Filter System.Speech.dll |Select-Object -First 1
$out=Join-Path $PSScriptRoot "bin/$Configuration"
[IO.Directory]::CreateDirectory($out)|Out-Null
$sources=@(Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs -Recurse |ForEach-Object FullName)
$catalog=Join-Path $out 'capcut-voice-catalog.json'
& python.exe -I -B (Join-Path $PSScriptRoot 'editor/capcut_voice_catalog.py') $catalog
if($LASTEXITCODE){throw 'CapCut catalog generation failed'}
& $compiler /nologo /target:winexe "/out:$out/Rinachi Studio-clone.exe" "/resource:$catalog,CapCutVoiceCatalog.json" "/reference:$($speech.FullName)" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll $sources
if($LASTEXITCODE){throw 'Build failed'}
Copy-Item (Join-Path $PSScriptRoot "assets/app-icon.ico") $out -Force











