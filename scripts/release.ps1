#requires -Version 7.2
param([switch]$Headless)
. "$PSScriptRoot/common.ps1"
& "$PSScriptRoot/build.ps1"
& "$Root/tests/smoke.ps1" -Directory $Payload -Headless:$Headless
New-OutputDirectory dist
$archive = Get-ToolArchive $Tools.nsis
$toolsDir = Join-Path $Root 'build/tools'
[IO.Compression.ZipFile]::ExtractToDirectory($archive, $toolsDir)
$compiler = "$toolsDir/nsis-$($Tools.nsis.version)/makensis.exe"
$setup = Join-Path $Dist "$Prefix-setup.exe"
$zip = Join-Path $Dist "$Prefix-portable.zip"
$list = Join-Path $Root 'build/uninstall-files.nsh'

# Generate an explicit removal list. Unknown files and user settings must survive.
$files = @(Get-ChildItem -LiteralPath $Payload -File -Recurse -Force)
$dirs = @(Get-ChildItem -LiteralPath $Payload -Directory -Recurse -Force | Sort-Object { $_.FullName.Length } -Descending)
$commands = @(
    foreach ($item in $files + $dirs) {
        $relative = [IO.Path]::GetRelativePath($Payload, $item.FullName)
        if ($relative -match '[$"]' -or $item.LinkType) { throw "Unexpected path $relative" }
        $op = if ($item.PSIsContainer) { 'RMDir' } else { 'Delete' }
        '{0} "$INSTDIR\{1}"' -f $op, $relative
    }
)
$commands | Set-Content -LiteralPath $list -Encoding utf8BOM
$kb = [Math]::Ceiling(($files | Measure-Object -Property Length -Sum).Sum / 1KB)
Write-Host 'Compiling per-user installer...'
& $compiler /V2 /INPUTCHARSET UTF8 "/DPROJECT=$Root" "/DVERSION=$Version" "/DOUTPUT=$setup" `
    "/DPAYLOAD=$Payload" "/DFILELIST=$list" "/DSIZE_KB=$kb" "$PSScriptRoot/installer.nsi"
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $setup)) { throw 'NSIS compilation failed.' }
Write-Host 'Compressing portable ZIP...'
[IO.Compression.ZipFile]::CreateFromDirectory($Payload,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hashes = foreach ($file in @($zip,$setup)) {
    $digest = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $([IO.Path]::GetFileName($file))"
}
$hashes | Set-Content -LiteralPath "$Dist/SHA256SUMS.txt" -Encoding ascii
& "$Root/tests/artifacts.ps1"
Write-Host "Release v$Version ready in $Dist"
