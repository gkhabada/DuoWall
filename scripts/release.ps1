[CmdletBinding()]
param([string]$Destination)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root ('artifacts\package\'+[guid]::NewGuid().ToString('N'))
$payload=Join-Path $work 'DuoWall'
& "$PSScriptRoot\build.ps1" -OutDir $payload
$ver=(Get-Item "$payload\DuoWall.exe").VersionInfo.FileVersion -replace '\.0$',''
if($ver -ne '6.4.2'){throw 'Review the product code and version for the next MSI.'}
if(!$Destination){$Destination=Join-Path $root "artifacts\release\$ver"}
if(Test-Path -LiteralPath $Destination){throw 'Use -Destination with a new folder for each release build.'}
$out=[IO.Directory]::CreateDirectory($Destination).FullName
Copy-Item -LiteralPath "$root\LICENSE" -Destination "$payload\LICENSE.txt"
Copy-Item -LiteralPath "$root\installer\QuickStart.txt" -Destination "$payload\README.txt"
$base="DuoWall-$ver-win-x64"
$zip=Join-Path $out "$base-portable.zip"
$msi=Join-Path $out "$base.msi"
# Keep Windows Installer COM streams scoped to a separate process.
& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -File "$root\installer\Build-Msi.ps1" -Source $payload -Output $msi -Version $ver
if($LASTEXITCODE -ne 0){throw 'MSI build failed'}
& "$PSScriptRoot\..\installer\Test-Msi.ps1" -Msi $msi
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hashes=foreach($file in $msi,$zip){
 (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($file)
}
[IO.File]::WriteAllLines("$out\SHA256SUMS.txt",[string[]]$hashes,[Text.Encoding]::ASCII)
Write-Host "Release files in $out"
