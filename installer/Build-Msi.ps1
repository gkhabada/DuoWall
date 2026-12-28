# Windows Installer authoring using only the Windows SDK APIs shipped with Windows.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Source,[Parameter(Mandatory)][string]$Output,[Parameter(Mandatory)][string]$Version)
$ErrorActionPreference='Stop'
if($Version -ne '6.5.3' -or (Test-Path -LiteralPath $Output)){throw 'Invalid version or existing MSI'}
$Source=(Resolve-Path -LiteralPath $Source).Path
$work=Split-Path -Parent $Source
$cleanup=Join-Path $work 'StartupCleanup.exe'
if(Test-Path -LiteralPath $cleanup){throw 'Use a fresh packaging directory'}
$exeVersion=([version]"$Version.0").ToString(4)
function Assert-Product([string]$path){
 $info=(Get-Item -LiteralPath $path).VersionInfo
 if($info.ProductName -cne 'DuoWall' -or $info.ProductVersion -cne $exeVersion -or $info.FileVersion -cne $exeVersion){
  throw "Unexpected DuoWall product metadata in $path (expected $exeVersion)"
 }
}
Assert-Product (Join-Path $Source 'DuoWall.exe')
# The test harness also compiles StartupCleanup.cs, with the application's assembly attributes.
# Generate the helper's attributes only for this standalone build.
$attributes=Join-Path $work 'StartupCleanup.AssemblyInfo.cs'
$sourceText=@"
using System.Reflection;
[assembly: AssemblyTitle("DuoWall Startup Cleanup")]
[assembly: AssemblyDescription("Removes matching DuoWall startup and desktop menu entries on uninstall")]
[assembly: AssemblyCompany("DuoWall contributors")]
[assembly: AssemblyProduct("DuoWall")]
[assembly: AssemblyVersion("$exeVersion")]
[assembly: AssemblyFileVersion("$exeVersion")]
[assembly: AssemblyInformationalVersion("$exeVersion")]
"@
$stream=[IO.File]::Open($attributes,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
try{
 $bytes=[Text.Encoding]::ASCII.GetBytes($sourceText)
 $stream.Write($bytes,0,$bytes.Length)
}finally{$stream.Dispose()}
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ /codepage:65001 "/out:$cleanup" "$PSScriptRoot\StartupCleanup.cs" "$PSScriptRoot\..\src\DuoWall\Services\DesktopMenu.cs" "$PSScriptRoot\..\src\DuoWall\Core\WidgetSnapshot.cs" "$attributes"
if($LASTEXITCODE){throw 'Startup cleanup compilation failed'}
Assert-Product $cleanup
$files=[ordered]@{App='DuoWall.exe';Light='Duo.ico';Dark='DuoDark.ico';License='LICENSE.txt';Readme='README.txt'}
$ddf=@('.OPTION EXPLICIT','.Set CabinetNameTemplate=app.cab','.Set DiskDirectoryTemplate=.','.Set CompressionType=MSZIP','.Set Cabinet=on','.Set Compress=on','.Set MaxDiskSize=0')
foreach($id in $files.Keys){$ddf+='"DuoWall\'+$files[$id]+'" '+$id}
Push-Location $work
try{
 [IO.File]::WriteAllLines("$work\files.ddf",[string[]]$ddf,[Text.Encoding]::ASCII)
 & "$env:SystemRoot\System32\makecab.exe" /V0 /F files.ddf | Out-Null
 if($LASTEXITCODE -or !(Test-Path -LiteralPath "$work\app.cab")){throw 'Cabinet build failed'}
}finally{Pop-Location}
$wi=New-Object -ComObject WindowsInstaller.Installer
function Invoke-Msi($obj,[string]$name,[object[]]$arguments=@(),[string]$kind='InvokeMethod'){
 $obj.GetType().InvokeMember($name,[Reflection.BindingFlags]$kind,$null,$obj,$arguments)
}
$db=Invoke-Msi $wi OpenDatabase @($Output,3)
function Invoke-Query([string]$sql){
 $view=Invoke-Msi $db OpenView @($sql)
 try{[void](Invoke-Msi $view Execute)}finally{[void](Invoke-Msi $view Close)}
}
function Add-Table([string]$name,[string]$fields,[string]$pk){
 $columns=foreach($part in $fields.Split(',')){
  $field,$type=$part.Trim().Split(' ',2)
  [char]96+$field+[char]96+' '+$type
 }
 $keys=($pk.Split(',')|ForEach-Object {[char]96+$_+[char]96}) -join ','
 Invoke-Query ('CREATE TABLE '+[char]96+$name+[char]96+' ('+($columns -join ',')+' PRIMARY KEY '+$keys+')')
}
function Add-Row([string]$table,[object[]]$values){
 $view=Invoke-Msi $db OpenView @('SELECT * FROM '+[char]96+$table+[char]96)
 try{
  [void](Invoke-Msi $view Execute)
  $record=Invoke-Msi $wi CreateRecord @($values.Length)
  for($i=0;$i -lt $values.Length;$i++){
   $value=$values[$i]
   if($null -eq $value){continue}
   if($value -is [int]){[void](Invoke-Msi $record IntegerData @(($i+1),$value) SetProperty)}
   elseif($value -is [IO.FileInfo]){[void](Invoke-Msi $record SetStream @(($i+1),$value.FullName))}
   else{[void](Invoke-Msi $record StringData @(($i+1),[string]$value) SetProperty)}
  }
  [void](Invoke-Msi $view Modify @(1,$record))
 }catch{throw "$table ($($values[0])) failed: $_"}finally{[void](Invoke-Msi $view Close)}
}
$summary=Invoke-Msi $db SummaryInformation @(15) GetProperty
$summaryValues=@{1=1252;2='Installation Database';3='DuoWall';4='DuoWall contributors';7='x64;1033';9=([Guid]::NewGuid().ToString('B').ToUpperInvariant());14=500;15=10;18='DuoWall';19=2}
foreach($k in $summaryValues.Keys){[void](Invoke-Msi $summary Property @($k,$summaryValues[$k]) SetProperty)}
[void](Invoke-Msi $summary Persist)
Add-Table Property 'Property CHAR(72) NOT NULL,Value CHAR(0) NOT NULL LOCALIZABLE' Property
$upgrade='{7247AE6B-4184-4240-B244-8259D2C6FC46}'
$props=@{
 ProductName='DuoWall';ProductCode='{BA6B89E4-872F-416D-BEDE-30CDB345A28A}';UpgradeCode=$upgrade
 ProductVersion=$Version;Manufacturer='DuoWall contributors';ProductLanguage='1033'
 ARPNOMODIFY='1';ARPPRODUCTICON='Duo.ico';DefaultUIFont='Body';INSTALLLEVEL='1'
 SecureCustomProperties='PREVIOUSVERSION;NEWERVERSION'
}
foreach($k in $props.Keys){Add-Row Property @($k,$props[$k])}
Add-Table Upgrade 'UpgradeCode CHAR(38) NOT NULL,VersionMin CHAR(20),VersionMax CHAR(20),Language CHAR(255),Attributes LONG NOT NULL,Remove CHAR(255),ActionProperty CHAR(72) NOT NULL' 'UpgradeCode,VersionMin,VersionMax,Language,Attributes'
Add-Row Upgrade @($upgrade,$null,$Version,$null,1,$null,'PREVIOUSVERSION')
Add-Row Upgrade @($upgrade,$Version,$null,$null,258,$null,'NEWERVERSION')
Add-Table LaunchCondition 'Condition CHAR(255) NOT NULL,Description CHAR(255) NOT NULL LOCALIZABLE' Condition
Add-Row LaunchCondition @('Installed OR (VersionNT64 AND NOT ALLUSERS)','DuoWall requires 64-bit Windows and a per-user installation.')
Add-Row LaunchCondition @('Installed OR NOT NEWERVERSION','A newer version of DuoWall is already installed.')
# Windows Installer returns raw registry DWORDs prefixed with '#'.
# AppSearch consults these tables even when the only locator is a registry value.
Add-Table Signature 'Signature CHAR(72) NOT NULL,FileName CHAR(255) NOT NULL,MinVersion CHAR(20),MaxVersion CHAR(20),MinSize LONG,MaxSize LONG,MinDate LONG,MaxDate LONG,Languages CHAR(255)' Signature
Add-Table CompLocator 'Signature_ CHAR(72) NOT NULL,ComponentId CHAR(38) NOT NULL,Type SHORT' 'Signature_'
Add-Table IniLocator 'Signature_ CHAR(72) NOT NULL,FileName CHAR(255) NOT NULL,Section CHAR(96) NOT NULL,Key CHAR(128) NOT NULL,Field SHORT,Type SHORT' 'Signature_'
Add-Table DrLocator 'Signature_ CHAR(72) NOT NULL,Parent CHAR(72),Path CHAR(255),Depth SHORT' 'Signature_,Parent,Path'
Add-Table RegLocator 'Signature_ CHAR(72) NOT NULL,Root SHORT NOT NULL,Key CHAR(255) NOT NULL,Name CHAR(255),Type SHORT' 'Signature_'
Add-Row RegLocator @('Net48',2,'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full','Release',2)
Add-Table AppSearch 'Property CHAR(72) NOT NULL,Signature_ CHAR(72) NOT NULL' 'Property,Signature_'
Add-Row AppSearch @('NETFRAMEWORKRELEASE','Net48')
Add-Row LaunchCondition @('Installed OR (NETFRAMEWORKRELEASE << "#" AND NETFRAMEWORKRELEASE >= "#528040")','Install .NET Framework 4.8 or later and run DuoWall Setup again.')
Add-Table Binary 'Name CHAR(72) NOT NULL,Data OBJECT NOT NULL' Name
Add-Row Binary @('StartupCleanup',(Get-Item -LiteralPath $cleanup))
Add-Table CustomAction 'Action CHAR(72) NOT NULL,Type SHORT NOT NULL,Source CHAR(72),Target CHAR(0)' Action
# Embedded EXE, impersonated and synchronous. Cleanup failure must not block removal.
$deferred=2+1024+64
Add-Row CustomAction @('BackupSettings',2,'StartupCleanup','/backup')
Add-Row CustomAction @('CleanStartup',($deferred+512),'StartupCleanup','/uninstall')
Add-Row CustomAction @('CleanStartupNoRollback',$deferred,'StartupCleanup','/uninstall')
Add-Table Directory 'Directory CHAR(72) NOT NULL,Directory_Parent CHAR(72),DefaultDir CHAR(255) NOT NULL LOCALIZABLE' Directory
Add-Row Directory @('TARGETDIR',$null,'SourceDir')
Add-Row Directory @('LocalAppDataFolder','TARGETDIR','.')
Add-Row Directory @('ProgramsDir','LocalAppDataFolder','Programs')
Add-Row Directory @('AppDir','ProgramsDir','DuoWall')
Add-Row Directory @('ProgramMenuFolder','TARGETDIR','.')
Add-Table Component 'Component CHAR(72) NOT NULL,ComponentId CHAR(38),Directory_ CHAR(72) NOT NULL,Attributes SHORT NOT NULL,Condition CHAR(255),KeyPath CHAR(72)' Component
Add-Table Feature 'Feature CHAR(38) NOT NULL,Feature_Parent CHAR(38),Title CHAR(64) LOCALIZABLE,Description CHAR(255) LOCALIZABLE,Display SHORT,Level SHORT NOT NULL,Directory_ CHAR(72),Attributes SHORT NOT NULL' Feature
Add-Row Feature @('Main',$null,'DuoWall',$null,1,1,'AppDir',0)
Add-Table FeatureComponents 'Feature_ CHAR(38) NOT NULL,Component_ CHAR(72) NOT NULL' 'Feature_,Component_'
Add-Table File 'File CHAR(72) NOT NULL,Component_ CHAR(72) NOT NULL,FileName CHAR(255) NOT NULL LOCALIZABLE,FileSize LONG NOT NULL,Version CHAR(72),Language CHAR(20),Attributes SHORT,Sequence SHORT NOT NULL' File
Add-Table Registry 'Registry CHAR(72) NOT NULL,Root SHORT NOT NULL,Key CHAR(255) NOT NULL LOCALIZABLE,Name CHAR(255) LOCALIZABLE,Value CHAR(0) LOCALIZABLE,Component_ CHAR(72) NOT NULL' Registry
$i=0
foreach($id in $files.Keys){
 $i++
 $name=$files[$id]
 $size=[int](Get-Item -LiteralPath "$Source\$name").Length
 $guid='{FA18E0A1-3B7A-43A1-99D4-2EE9E167DC0'+$i+'}'
 Add-Row Component @($id,$guid,'AppDir',260,$null,$id)
 Add-Row Registry @($id,1,'Software\DuoWall\Installer',$id,('[#'+$id+']'),$id)
 Add-Row FeatureComponents @('Main',$id)
 $fv=if($id -eq 'App'){$exeVersion}else{$null}
 Add-Row File @($id,$id,$name,$size,$fv,$null,512,$i)
}
Add-Table Media 'DiskId SHORT NOT NULL,LastSequence SHORT NOT NULL,DiskPrompt CHAR(64) LOCALIZABLE,Cabinet CHAR(255),VolumeLabel CHAR(32),Source CHAR(72)' DiskId
Add-Row Media @(1,$i,$null,'#app.cab',$null,$null)
Add-Row _Streams @('app.cab',(Get-Item -LiteralPath "$work\app.cab"))
Add-Table Icon 'Name CHAR(72) NOT NULL,Data OBJECT NOT NULL' Name
Add-Row Icon @('Duo.ico',(Get-Item -LiteralPath "$Source\Duo.ico"))
Add-Table Shortcut 'Shortcut CHAR(72) NOT NULL,Directory_ CHAR(72) NOT NULL,Name CHAR(128) NOT NULL LOCALIZABLE,Component_ CHAR(72) NOT NULL,Target CHAR(72) NOT NULL,Arguments CHAR(255),Description CHAR(255) LOCALIZABLE,Hotkey SHORT,Icon_ CHAR(72),IconIndex SHORT,ShowCmd SHORT,WkDir CHAR(72)' Shortcut
Add-Row Shortcut @('StartMenu','ProgramMenuFolder','DuoWall','App','[#App]',$null,'DuoWall',$null,'Duo.ico',0,1,'AppDir')
Add-Table TextStyle 'TextStyle CHAR(72) NOT NULL,FaceName CHAR(32) NOT NULL LOCALIZABLE,Size SHORT NOT NULL,Color LONG,StyleBits SHORT' TextStyle
Add-Row TextStyle @('Body','Segoe UI',9,$null,0)
Add-Row TextStyle @('Title','Segoe UI',15,5924352,1)
Add-Table Dialog 'Dialog CHAR(72) NOT NULL,HCentering SHORT NOT NULL,VCentering SHORT NOT NULL,Width SHORT NOT NULL,Height SHORT NOT NULL,Attributes LONG,Title CHAR(128) LOCALIZABLE,Control_First CHAR(50) NOT NULL,Control_Default CHAR(50),Control_Cancel CHAR(50)' Dialog
Add-Row Dialog @('Welcome',50,50,360,182,3,'DuoWall Setup','Install','Install','Cancel')
Add-Table Control 'Dialog_ CHAR(72) NOT NULL,Control CHAR(50) NOT NULL,Type CHAR(20) NOT NULL,X SHORT NOT NULL,Y SHORT NOT NULL,Width SHORT NOT NULL,Height SHORT NOT NULL,Attributes LONG,Property CHAR(50),Text CHAR(0) LOCALIZABLE,Control_Next CHAR(50),Help CHAR(50) LOCALIZABLE' 'Dialog_,Control'
Add-Row Control @('Welcome','Heading','Text',16,13,328,28,3,$null,'{\Title}Install DuoWall [ProductVersion]',$null,$null)
Add-Row Control @('Welcome','Intro','Text',16,47,328,32,3,$null,'Install for your Windows account and add a shortcut to the Start menu. Close DuoWall before updating.',$null,$null)
Add-Row Control @('Welcome','Where','Text',16,82,328,30,3,$null,'[AppDir]',$null,$null)
Add-Row Control @('Welcome','Info','Text',16,113,328,20,3,$null,'Requires .NET Framework 4.8. No photos are installed.',$null,$null)
Add-Row Control @('Welcome','Install','PushButton',198,144,68,24,3,$null,'&Install','Cancel',$null)
Add-Row Control @('Welcome','Cancel','PushButton',274,144,68,24,3,$null,'&Cancel','Install',$null)
Add-Table ControlEvent 'Dialog_ CHAR(72) NOT NULL,Control_ CHAR(50) NOT NULL,Event CHAR(50) NOT NULL,Argument CHAR(255) NOT NULL,Condition CHAR(255),Ordering SHORT' 'Dialog_,Control_,Event,Argument,Condition'
Add-Row ControlEvent @('Welcome','Install','EndDialog','Return','1',1)
Add-Row ControlEvent @('Welcome','Cancel','EndDialog','Exit','1',1)
foreach($seq in 'InstallExecuteSequence','InstallUISequence','AdminUISequence','AdminExecuteSequence'){
 Add-Table $seq 'Action CHAR(72) NOT NULL,Condition CHAR(255),Sequence SHORT' Action
 $steps=[ordered]@{}
 if($seq.StartsWith('Install')){
  $steps['FindRelatedProducts']=25
  $steps['AppSearch']=50
  $steps['LaunchConditions']=100
 }
 $steps['CostInitialize']=800;$steps['FileCost']=900;$steps['CostFinalize']=1000
 if($seq -eq 'InstallUISequence'){Add-Row $seq @('Welcome','NOT Installed AND NOT REMOVE',1300)}
 if($seq.EndsWith('UISequence')){$steps['ExecuteAction']=1400}
 else{
  $steps['InstallValidate']=1400
  $steps['InstallInitialize']=1500
  if($seq -eq 'InstallExecuteSequence'){
   Add-Row $seq @('BackupSettings','PREVIOUSVERSION AND NOT Installed AND NOT REMOVE',1450)
   $steps['RemoveExistingProducts']=1510
   $steps['ProcessComponents']=1600
   $steps['UnpublishFeatures']=1800
   $steps['RemoveRegistryValues']=2600
   $steps['RemoveShortcuts']=3200
   $steps['RemoveFiles']=3500
   $steps['InstallFiles']=4000
   $steps['CreateShortcuts']=4500
   $steps['WriteRegistryValues']=5000
   $steps['RegisterUser']=6000
   $steps['RegisterProduct']=6100
   $steps['PublishFeatures']=6300
   $steps['PublishProduct']=6400
   $removing='Installed AND REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE'
   Add-Row $seq @('CleanStartup',($removing+' AND NOT RollbackDisabled'),6500)
   Add-Row $seq @('CleanStartupNoRollback',($removing+' AND RollbackDisabled'),6501)
  }else{
   $steps['InstallAdminPackage']=3900
   $steps['InstallFiles']=4000
  }
  $steps['InstallFinalize']=6600
 }
 foreach($action in $steps.Keys){Add-Row $seq @($action,$null,$steps[$action])}
}
[void](Invoke-Msi $db Commit)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($summary)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($db)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($wi)
