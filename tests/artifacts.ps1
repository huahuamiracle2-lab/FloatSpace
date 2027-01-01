#requires -Version 7.2
. "$PSScriptRoot/../scripts/common.ps1"
$zip = Join-Path $Dist "$Prefix-portable.zip"
$setup = Join-Path $Dist "$Prefix-setup.exe"
$manifest = Get-Content -LiteralPath "$Dist/SHA256SUMS.txt"
foreach ($file in $zip,$setup) {
    $expected = (Get-FileHash -LiteralPath $file).Hash + '  ' + [IO.Path]::GetFileName($file)
    if ($manifest -notcontains $expected) { throw "Checksum mismatch: $file" }
}
$verify = Join-Path $Root ('test-results/packages-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($verify)
[IO.Compression.ZipFile]::ExtractToDirectory($zip, "$verify/zip")
# NSIS uses the final, unquoted /D= argument as the destination, including spaces.
$start = [Diagnostics.ProcessStartInfo]::new($setup, "/S /EXTRACT /D=$verify\setup")
$start.UseShellExecute = $false
$start.WindowStyle = 'Hidden'
$process = [Diagnostics.Process]::Start($start)
if (!$process.WaitForExit(180000)) { $process.Kill($true); throw 'Installer extraction timed out' }
if ($process.ExitCode -ne 0) { throw "Installer returned $($process.ExitCode)" }
function Get-PayloadManifest([string]$Folder) {
    $entries = foreach ($item in Get-ChildItem -LiteralPath $Folder -Recurse -File -Force) {
        $name = [IO.Path]::GetRelativePath($Folder, $item.FullName)
        "$name $((Get-FileHash -LiteralPath $item.FullName).Hash)"
    }
    $entries | Sort-Object
}
$expected = Get-PayloadManifest $Payload
foreach ($folder in "$verify/zip/FloatSpace","$verify/setup") {
    $actual = Get-PayloadManifest $folder
    if (Compare-Object $expected $actual -CaseSensitive) { throw "Extracted files differ in $folder" }
    & "$PSScriptRoot/smoke.ps1" -Headless -Directory $folder
}
Write-Host "PASS checksums and $($expected.Count) matching files in ZIP and setup extraction."
Write-Host "Extracted test copies: $verify"
