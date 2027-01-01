#requires -Version 7.2
param([string]$Directory, [switch]$Headless, [switch]$Extended)
. "$PSScriptRoot/../scripts/common.ps1"
if (!$Directory) { $Directory = $Payload }
$Directory = (Resolve-Path -LiteralPath $Directory).Path
$App = Join-Path $Directory 'resources/app'
$LogRoot = Join-Path $Root ('test-results/' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($LogRoot)
$files = @('FloatSpace.exe','FloatSpace.Workspace.exe','version','QuickStart.txt',
           'licenses/Electron.txt','licenses/LICENSES.chromium.html','licenses/ws.txt',
           'licenses/Koffi.txt','licenses/Motion.txt','licenses/Wisland.txt','licenses/NSIS.txt',
           'resources/app/Activity.exe','resources/app/LiveWindow.exe','resources/app/ReadCrop.exe',
           'resources/app/FloatSpace.ico','resources/app/FloatSpace.png','resources/app/island.png',
           'resources/app/node_modules/koffi/build/koffi/win32_x64/koffi.node')
foreach ($name in $files) {
    if (!(Test-Path -LiteralPath (Join-Path $Directory $name) -PathType Leaf)) { throw "Missing $name" }
}
$unexpected = Get-ChildItem -LiteralPath $Directory -Recurse -File |
    Where-Object { $_.Extension -in '.cs','.ps1','.pdb','.log','.sqlite','.db','.pem','.pfx' -or $_.Name -in 'resident.json','.env','me.jpg' }
if ($unexpected) { throw "Unexpected release file $($unexpected[0].Name)" }
if ((Get-Item "$Directory/FloatSpace.exe").VersionInfo.FileVersion -ne "$Version.0") { throw 'Wrong host version' }
if ((Get-Content "$App/package.json" -Raw | ConvertFrom-Json).version -ne $Version) { throw 'Wrong workspace version' }
if (![IO.File]::ReadAllText("$App/index.html").Contains("版本 $Version</em>")) { throw 'Wrong settings version' }
if ((Get-Content "$Directory/version" -Raw).Trim() -ne $Tools.electron.version) { throw 'Unexpected runtime' }
& node -e "const p = require('node:path'), base = p.join(process.argv[1],'node_modules'); for(const mod of ['koffi','ws']) { const m = p.join(base,mod); require(m); if(require(p.join(m,'package.json')).version !== require(p.join(process.argv[1],'package.json')).dependencies[mod]) throw Error(mod); }" $App
if ($LASTEXITCODE) { throw 'Packaged dependencies failed to load' }

function Invoke-TestProgram([string]$File, [string[]]$Parameters, [int]$Seconds = 40) {
    $p = [Diagnostics.ProcessStartInfo]::new($File)
    $p.WorkingDirectory = $Directory
    $p.UseShellExecute = $false
    $p.CreateNoWindow = $true
    $p.WindowStyle = 'Hidden'
    $p.Environment['TEMP'] = $LogRoot
    $p.Environment['TMP'] = $LogRoot
    [void]$p.Environment.Remove('ELECTRON_RUN_AS_NODE')
    foreach ($arg in $Parameters) { $p.ArgumentList.Add($arg) }
    $process = [Diagnostics.Process]::Start($p)
    if (!$process.WaitForExit($Seconds * 1000)) { $process.Kill($true); throw "$File timed out" }
    if ($process.ExitCode -ne 0) { throw "$File returned $($process.ExitCode)" }
}

$reply = 'flush','quit' | & "$App/Activity.exe"
if ($LASTEXITCODE -or $reply -notcontains 'done') { throw "Media bridge did not respond: $reply" }
Write-Host "PASS package v$Version (x64), runtime, dependencies and media bridge"
if ($Headless) { return }

$cases = [ordered]@{liquid='liquid OK'}
if ($Extended) {
    $cases['station'] = 'station complete'
    $cases['review'] = 'review complete'
    $cases['workspace'] = 'handoff True 0'
}
foreach ($name in $cases.Keys) {
    $folder = Join-Path $LogRoot $name
    [void][IO.Directory]::CreateDirectory($folder)
    [IO.File]::WriteAllText("$folder/$name",'')
    Invoke-TestProgram "$Directory/FloatSpace.exe" @('--self-test',$folder)
    $log = Get-Content -LiteralPath "$folder/run.log" -Raw
    if (!$log.Contains($cases[$name])) { throw "Failed $name in $folder. $log" }
    Write-Host "PASS $name"
}

Invoke-TestProgram "$Directory/FloatSpace.Workspace.exe" @('--preview-check')
$result = Get-Content -LiteralPath "$LogRoot/FloatSpace-preview-check.json" -Raw | ConvertFrom-Json -AsHashtable
if ($result['error'] -or $result.errors.Count) { throw "Workspace error. See $LogRoot" }
foreach ($flag in 'tray','settings','overlayFree','synced','closed','layoutToggle','passThrough','hit') {
    if (!$result[$flag]) { throw "Workspace test failed: $flag, see $LogRoot" }
}
if ($result.sample -lt 1 -or $result.views.Count -lt 5) { throw 'Workspace sample or island pages missing' }
Write-Host "PASS workspace, settings, sample and island pages. Logs: $LogRoot"
