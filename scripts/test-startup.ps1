param([string]$AppDirectory = 'artifacts/V2.0.3/app', [switch]$CheckManualLaunch)
$root = Split-Path -Parent $PSScriptRoot
$app = Join-Path $root $AppDirectory
$ErrorActionPreference = 'Stop'
$pipe = 'Startup.' + [guid]::NewGuid().ToString('N')
$profileDir = Join-Path $root "tests\.runtime\$pipe\测试 工作区"
New-Item -ItemType Directory -Path $profileDir -Force | Out-Null
'{"history":[{"host":"saved.invalid","username":"test","name":"example","port":22,"telnetPort":61002}],"palette":"Light"}' | Set-Content -LiteralPath (Join-Path $profileDir 'preferences.json') -Encoding utf8
$exe = Join-Path $app 'SshBroker.exe'
$cli = Join-Path $app 'sshctl.exe'
function Start-TestWorkspace([bool]$tray) {
    $info = [Diagnostics.ProcessStartInfo]::new($exe)
    $info.UseShellExecute = $false
    if ($tray) { $info.ArgumentList.Add('--start-in-tray') }
    foreach ($arg in @('--pipe',$pipe,'--data-directory',$profileDir)) { $info.ArgumentList.Add($arg) }
    return [Diagnostics.Process]::Start($info)
}
$gui = Start-TestWorkspace $true
try {
    $state = & $cli --pipe $pipe --rpc-timeout 7000 sessions | ConvertFrom-Json
    if (!$state.ok -or $state.result.Count -ne 0) {throw "Expected empty session list"}
    $h = & $cli --pipe $pipe history | ConvertFrom-Json
    if (!$h.ok -or $h.result.preferences.history[0].host -ne 'saved.invalid') {throw 'Wrong data directory'}
    foreach ($mode in $true,$false) {
        if (!$mode -and !$CheckManualLaunch) { break }
        $other = Start-TestWorkspace $mode
        if (!$other.WaitForExit(7000)) { $other.Kill(); throw "Second launch did not exit" }
        if ($other.ExitCode -ne 0) { throw "Second launch returned error" }
        $other.Dispose()
        $gui.Refresh()
        if ($mode) {
            if ($gui.HasExited -or $gui.MainWindowHandle -ne 0) {throw "Tray launch visibility failed"}
            'PASS tray-only start, custom pipe and Unicode workspace, no automatic connection, no foreground window on repeated tray launch'
        } else {
            for ($i=0; $i -lt 50 -and $gui.MainWindowHandle -eq 0; $i++) {Start-Sleep -Milliseconds 100; $gui.Refresh()}
            if ($gui.MainWindowHandle -eq 0) {throw 'Manual launch did not show window'}
            'PASS manual launch restored original workspace'
        }
    }
} finally {
    if (!$gui.HasExited) {
        & $cli --pipe $pipe --rpc-timeout 2000 shutdown | Out-Null
        if (!$gui.WaitForExit(5000)) {$gui.Kill();throw 'Shutdown timed out'}
    }
    $gui.Dispose()
}
