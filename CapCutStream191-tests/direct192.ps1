$ErrorActionPreference="Stop"
$root=(Resolve-Path "$PSScriptRoot/..").Path
$bin="$root/bin/CapCutDirect192"
$test="$root/bin/CapCutTest192"
New-Item -ItemType Directory -Path $test -Force | Out-Null
$pref=Get-Content "$root/src/UI/Preferences.cs" -Raw
$pref.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','Environment.GetEnvironmentVariable("RINACHI_SETTINGS_AUDIT_ROOT")') | Set-Content "$test/Preferences.cs" -Encoding utf8
$files=@(Get-ChildItem "$root/src" -Recurse -Filter *.cs | Where-Object Name -ne Preferences.cs | ForEach-Object FullName)
$speech=Get-ChildItem (Join-Path $env:windir 'Microsoft.NET/assembly/GAC_MSIL/System.Speech') -Recurse -Filter System.Speech.dll |Select-Object -First 1
$exe="$test\audit.exe"
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:exe /main:CheckCapCutCatalogUi "/out:$exe" "/resource:$bin/capcut-voice-catalog.json,CapCutVoiceCatalog.json" "/reference:$($speech.FullName)" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll $files "$test\Preferences.cs" (Resolve-Path "$PSScriptRoot/stream_ui.cs").Path
if($LASTEXITCODE){throw "build test"}
$env:RINACHI_SETTINGS_AUDIT_ROOT=$test
$d="$test/Rinachi Studio-clone"
New-Item -ItemType Directory -Path $d -Force | Out-Null
'0' | Set-Content "$d/tts-capcut-private.txt" -NoNewline
'Thanh Niên Tự Tin · vi-VN' | Set-Content "$d/tts-voice-capcut-web.txt" -NoNewline -Encoding utf8
& $exe (Resolve-Path "$PSScriptRoot/capcut-v190-expected.tsv").Path
if($LASTEXITCODE){throw "UI test"}
python -B -X utf8 "$PSScriptRoot/check_capcut_catalog_service.py" $exe

