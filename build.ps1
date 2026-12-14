param(
    [string]$UnityPath = "",
    [ValidateSet("StandaloneWindows64", "TapFun", "StandaloneOSX", "Android", "AndroidAAB", "iOS")]
    [string]$BuildTarget = "StandaloneWindows64",
    [string]$BuildPath = ""
)

$ErrorActionPreference = "Stop"
$ProjectPath = $PSScriptRoot
$windowsHost = $env:OS -eq "Windows_NT"
if (!$UnityPath) {
    $version = (Get-Content "$ProjectPath/ProjectSettings/ProjectVersion.txt" -First 1).Split(" ")[1]
    $UnityPath = if ($windowsHost) {
        "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe"
    } else {
        "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity"
    }
}

$method = switch ($BuildTarget) {
    "StandaloneWindows64" { "BuildWindows" }
    "TapFun"              { "BuildTapFun" }
    "StandaloneOSX"       { "BuildMacOS" }
    "Android"             { "BuildAndroidApk" }
    "AndroidAAB"          { "BuildAndroidBundle" }
    "iOS"                 { "BuildIOS" }
}
$platform = switch ($BuildTarget) {
    "TapFun"     { "Win64" }
    "AndroidAAB" { "Android" }
    default      { $BuildTarget }
}
$logPath = "$ProjectPath/Logs/Build-$BuildTarget.log"
New-Item -ItemType Directory -Force -Path "$ProjectPath/Logs" | Out-Null
Write-Host "Building $BuildTarget with $UnityPath. Log: $logPath"
$UnityArgs = @(
    "-batchmode",
    "-quit",
    "-projectPath",
    $ProjectPath,
    "-buildTarget", $platform,
    "-executeMethod", "BuildScript.$method",
    "-logFile", $logPath
)

if ($BuildPath -ne "") {
    $UnityArgs += @("-buildPath", $BuildPath)
}

if ($windowsHost) {
    $arguments = ($UnityArgs | ForEach-Object { '"{0}"' -f $_ }) -join ' '
    $process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    exit $process.ExitCode
}

& $UnityPath @UnityArgs
exit $LASTEXITCODE
