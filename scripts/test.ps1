[CmdletBinding()]
param([switch]$CollectScreens)
$ErrorActionPreference='Stop'
$here=Join-Path (Split-Path -Parent $PSScriptRoot) ('artifacts\tests\'+[Guid]::NewGuid().ToString('N'))
& "$PSScriptRoot\build.ps1" -Tests -OutDir $here
& "$here\DuoWall.Tests.exe" $here | Tee-Object -FilePath "$here\results.txt"
if($LASTEXITCODE){throw "Tests failed. See $here\results.txt"}
if($CollectScreens){
 $dest=Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\screenshots'
 [void][IO.Directory]::CreateDirectory($dest)
 foreach($name in 'three','stacked','actual','portrait','wide','single','welcome','three-ru','mixed-editor','widgets-clock','widgets-gallery','widgets-date','widgets-en','widgets-compare','widgets-settings','prayer-61','solar-61'){
  Copy-Item -LiteralPath "$here\$name.png" -Destination $dest
 }
 $assets=Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\assets'
 [void][IO.Directory]::CreateDirectory($assets)
 Copy-Item -LiteralPath "$here\banner.png","$here\switch.gif" -Destination $assets
}
