#requires -Version 7.2
. "$PSScriptRoot/common.ps1"
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$metadata = Join-Path $env:WINDIR 'System32/WinMetadata'
if (!(Test-Path -LiteralPath $csc)) { throw 'Missing .NET Framework x64 compiler.' }
& node "$Root/scripts/check.cjs"
if ($LASTEXITCODE) { throw 'Source validation failed. Run npm ci --ignore-scripts first.' }
$archive = Get-ToolArchive $Tools.electron
New-OutputDirectory build
$app = Join-Path $Payload 'resources/app'
[void][IO.Directory]::CreateDirectory($app)
[void][IO.Directory]::CreateDirectory("$Payload/locales")
[void][IO.Directory]::CreateDirectory("$Payload/licenses")

# Keep only root runtime files and the three packaged locales.
$runtime = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $runtime.Entries) {
        $name = $entry.FullName
        if ($name -cmatch '^locales/(en-US|zh-CN|zh-TW)\.pak$' -or $name -cmatch '^[\w.-]+$') {
            if ($name -eq 'electron.exe') { $name = 'FloatSpace.Workspace.exe' }
            if ($name -eq 'LICENSE') { $name = 'licenses/Electron.txt' }
            if ($name -eq 'LICENSES.chromium.html') { $name = 'licenses/LICENSES.chromium.html' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $Payload $name))
        }
    }
} finally { $runtime.Dispose() }
if ((Get-Content "$Payload/version" -Raw).Trim() -ne $Tools.electron.version) {
    throw 'Wrong Electron runtime version.'
}

# Ship only the workspace and the native add-on for this architecture.
foreach ($file in 'activity.js','capture.js','compositor.js','defaults.json','displays.js','glass.js',
                  'island.png','main.js','preload.js','resident-link.js','tab-host.js','tabs.html','tabs.js') {
    Copy-Item -LiteralPath "$Root/src/workspace/$file" -Destination $app
}
$html = [IO.File]::ReadAllText("$Root/src/workspace/index.html").Replace('__FLOATSPACE_VERSION__',$Version)
[IO.File]::WriteAllText("$app/index.html",$html)
$info = $Package | Select-Object name,productName,version,description,private,license,dependencies
$info | Add-Member -NotePropertyName main -NotePropertyValue 'main.js'
$info | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$app/package.json" -Encoding utf8
foreach ($file in 'FloatSpace.ico','FloatSpace.png') {
    Copy-Item -LiteralPath "$Root/assets/$file" -Destination $app
}
$modules = "$app/node_modules"
[void][IO.Directory]::CreateDirectory("$modules/koffi/build/koffi/win32_x64")
[void][IO.Directory]::CreateDirectory("$modules/ws/lib")
foreach ($file in 'index.js','indirect.js','LICENSE.txt','package.json','build/koffi/win32_x64/koffi.node') {
    Copy-Item -LiteralPath "$Root/node_modules/koffi/$file" -Destination "$modules/koffi/$file"
}
foreach ($file in 'index.js','browser.js','wrapper.mjs','LICENSE','package.json') {
    Copy-Item -LiteralPath "$Root/node_modules/ws/$file" -Destination "$modules/ws/$file"
}
Get-ChildItem "$Root/node_modules/ws/lib" -File -Filter '*.js' | Copy-Item -Destination "$modules/ws/lib"

$assembly = Join-Path $Root 'build/Version.cs'
@(
    'using System.Reflection;'
    '[assembly:AssemblyProduct("FloatSpace")]'
    ('[assembly:AssemblyVersion("{0}.0")]' -f $Version)
    ('[assembly:AssemblyFileVersion("{0}.0")]' -f $Version)
) | Set-Content -LiteralPath $assembly -Encoding utf8
function Compile-Program([string]$File, [string[]]$Sources, [string[]]$Options) {
    & $csc /nologo /codepage:65001 /optimize+ /platform:x64 "/out:$File" @Options $assembly @Sources
    if ($LASTEXITCODE) { throw "Compilation failed for $File" }
    Write-Host "Compiled $([IO.Path]::GetFileName($File))"
}
$wpf = @('/target:winexe',"/win32icon:$app/FloatSpace.ico",'/r:System.Xaml.dll',
         '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
foreach ($lib in 'WindowsBase','PresentationCore','PresentationFramework') {
    $wpf += "/r:$framework/WPF/$lib.dll"
}
$files = (Get-ChildItem "$Root/src/resident" -File -Filter '*.cs' | Sort-Object Name).FullName
Compile-Program "$Payload/FloatSpace.exe" $files $wpf
$winrt = @('/target:exe','/r:System.Runtime.dll','/r:System.Runtime.WindowsRuntime.dll',
           '/r:System.Runtime.InteropServices.WindowsRuntime.dll')
foreach ($lib in 'Foundation','Storage','Media','Graphics','Globalization') {
    $winrt += "/r:$metadata\Windows.$lib.winmd"
}
$helper = Join-Path $Root 'src/helpers'
Compile-Program "$app\Activity.exe" @("$helper\Activity.cs","$helper\AudioLevels.cs") $winrt
Compile-Program "$app\ReadCrop.exe" @("$helper\ReadCrop.cs") $winrt
Compile-Program "$app\LiveWindow.exe" @("$helper\LiveWindow.cs") @('/target:exe')

Get-ChildItem "$Root/licenses" -Filter '*.txt' -File | Copy-Item -Destination "$Payload/licenses"
Copy-Item "$modules/koffi/LICENSE.txt" "$Payload/licenses/Koffi.txt"
Copy-Item "$modules/ws/LICENSE" "$Payload/licenses/ws.txt"
Copy-Item "$Root/NOTICE.md","$Root/THIRD_PARTY_NOTICES.md" -Destination $Payload
Get-Content -LiteralPath "$Root/docs/QUICKSTART.txt" -Raw |
    Set-Content -LiteralPath "$Payload/QuickStart.txt" -Encoding utf8BOM
Write-Host "FloatSpace v$Version is ready in $Payload"
