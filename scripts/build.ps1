[CmdletBinding()]
param([switch]$Tests,[string]$OutDir)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if(!(Test-Path -LiteralPath "$fw\csc.exe")){throw 'Install .NET Framework 4.8 on Windows x64.'}
if(!$OutDir){$OutDir=Join-Path $root $(if($Tests){'artifacts\tests'}else{'artifacts\app'})}
$dest=[IO.Directory]::CreateDirectory($OutDir).FullName
if((Get-Item -LiteralPath $dest -Force).Attributes -band 1024){throw 'Use a local output directory.'}
Push-Location (Join-Path $root 'src\DuoWall')
try{
 $files=@('Actions.cs','Brand.cs','Folders.cs','Keys.cs','Language.cs','Monitors.cs','Pause.cs','Playback.cs','Program.cs','WidgetEditor.cs','WidgetHost.cs','WidgetFace.cs','ThemeArt.cs','PanelArt.cs','PanelClock.cs','PanelDays.cs','ThemeClocks.cs','ThemeDetails.cs','Core\ThemeLayouts.cs','DayFaces.cs','Core\DayTimes.cs','Core\Horizon.cs','Services\DesktopMenu.cs','WidgetStyles.cs','Core\Widgets.cs','Core\WidgetGuides.cs','Core\WidgetSnapshot.cs','Window.cs','Core\Board.cs','Core\Library.cs','Core\Palette.cs','Services\Desktop.cs','Services\Motion.cs','Services\Recovery.cs')
 $entry=@('/target:winexe','/main:Duo.Program')
 $name='DuoWall.exe'
 if($Tests){
  $files+=@('..\..\Tests\DuoWall.Tests\Harness.cs','..\..\Tests\DuoWall.Tests\Scenes.cs','..\..\installer\StartupCleanup.cs')
  $entry=@('/target:exe','/main:Duo.Check')
  $name='DuoWall.Tests.exe'
 }
 & "$fw\csc.exe" /nologo @entry /warnaserror+ /optimize+ /platform:x64 /codepage:65001 "/out:$dest\$name" /win32manifest:DuoWall.manifest /win32icon:Assets\Duo.ico /resource:Views\Main.xaml,Main.xaml /resource:Core\Dagestan.txt,Dagestan.txt /resource:Core\Places.txt,Places.txt /resource:Core\Schedules.txt,Schedules.txt /resource:Assets\Duo.ico,Duo.ico /resource:Assets\DuoDark.ico,DuoDark.ico "/r:$fw\WPF\PresentationFramework.dll" "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll @files
 if($LASTEXITCODE){throw "Compilation failed ($LASTEXITCODE)"}
 if(!$Tests){Copy-Item -LiteralPath 'Assets\Duo.ico','Assets\DuoDark.ico' -Destination $dest}
 Write-Host "Built $dest\$name"
}finally{Pop-Location}
