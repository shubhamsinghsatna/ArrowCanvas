# Builds a signed, Play-Store-ready Android App Bundle.
# Passwords are asked for interactively and passed only to this Unity process (never stored or logged).
#
# Usage (Unity editor must be closed for this project):
#   powershell -ExecutionPolicy Bypass -File Tools\build_release.ps1
#   powershell -ExecutionPolicy Bypass -File Tools\build_release.ps1 -VersionCode 2 -VersionName 1.0.1

param(
    [string]$Keystore = "D:\Unity Projects\Unity-Keystore\arrowcanvas.keystore",
    [string]$Alias = "arrowcanvas",
    [int]$VersionCode = 0,
    [string]$VersionName = "",
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe"
)

$ErrorActionPreference = "Stop"
$project = Split-Path -Parent $PSScriptRoot

if (-not (Test-Path $Keystore)) { throw "Keystore not found: $Keystore" }
if (-not (Test-Path $Unity)) { throw "Unity not found: $Unity" }

function Read-Secret([string]$prompt) {
    $secure = Read-Host -Prompt $prompt -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

$storePass = Read-Secret "Keystore password"
$keyPass = Read-Secret "Key password (press Enter if same as keystore password)"
if ([string]::IsNullOrEmpty($keyPass)) { $keyPass = $storePass }

$env:ARROWCANVAS_KEYSTORE = $Keystore
$env:ARROWCANVAS_KEYSTORE_PASS = $storePass
$env:ARROWCANVAS_KEY_ALIAS = $Alias
$env:ARROWCANVAS_KEY_PASS = $keyPass

$out = Join-Path $project "Builds\Android\ArrowCanvas-release.aab"
$log = Join-Path $project "Logs\build_release.log"
$unityArgs = @("-batchmode", "-nographics", "-projectPath", $project, "-buildTarget", "Android",
          "-executeMethod", "ArrowCanvas.EditorTools.BuildScript.BuildFromCommandLine",
          "-aab", "-out", $out, "-logFile", $log)
if ($VersionCode -gt 0) { $unityArgs += @("-versionCode", "$VersionCode") }
if ($VersionName -ne "") { $unityArgs += @("-versionName", $VersionName) }

Write-Host "Building signed AAB (about 15-25 minutes)..."
try {
    # Quote every argument: the project path contains spaces.
    $argLine = ($unityArgs | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $p = Start-Process -FilePath $Unity -ArgumentList $argLine -Wait -PassThru -NoNewWindow
}
finally {
    Remove-Item Env:ARROWCANVAS_KEYSTORE_PASS, Env:ARROWCANVAS_KEY_PASS -ErrorAction SilentlyContinue
    $storePass = $null; $keyPass = $null
}

Select-String -Path $log -Pattern "^\[Build\]" | ForEach-Object { Write-Host $_.Line }
if ($p.ExitCode -eq 0 -and (Test-Path $out)) {
    Write-Host "SUCCESS: $out" -ForegroundColor Green
} else {
    Write-Host "Build failed (exit $($p.ExitCode)). See $log" -ForegroundColor Red
    exit 1
}
