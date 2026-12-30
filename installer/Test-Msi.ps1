[CmdletBinding()]
param([Parameter(Mandatory)][string]$Msi)
$ErrorActionPreference='Stop'
$msi=(Resolve-Path -LiteralPath $Msi).Path
# Reflection-only inspection requires .NET Framework. Keep the same host as Build-Msi.
if($PSVersionTable.PSEdition -eq 'Core'){
 & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -File $PSCommandPath -Msi $msi
 if($LASTEXITCODE){throw 'MSI validation failed in Windows PowerShell'}
 return
}
$wi=New-Object -ComObject WindowsInstaller.Installer
function Invoke-Field($obj,[string]$name,[object[]]$arguments=@(),[string]$kind='InvokeMethod'){
 $obj.GetType().InvokeMember($name,[Reflection.BindingFlags]$kind,$null,$obj,$arguments)
}
$db=Invoke-Field $wi OpenDatabase @($msi,0)
function Read-Table([string]$table){
 $view=Invoke-Field $db OpenView @('SELECT * FROM '+[char]96+$table+[char]96)
 try{
 [void](Invoke-Field $view Execute)
 while($rec=Invoke-Field $view Fetch){
  $n=Invoke-Field $rec FieldCount @() GetProperty
  $fields=foreach($i in 1..$n){Invoke-Field $rec StringData @($i) GetProperty}
  $fields -join '|'
 }
 }finally{[void](Invoke-Field $view Close)}
}

function Assert-Check($ok,[string]$label){if(!$ok){throw "MSI validation failed: $label"}}
# Read the embedded helper as data. Never load it for execution or call its entry point.
$props=@(Read-Table Property)
Assert-Check ($props -ccontains 'ProductName|DuoWall') 'product name'
$version=($props -cmatch '^ProductVersion\|')[0].Split('|')[1]
Assert-Check ($version -cmatch '^[0-9]+\.[0-9]+\.[0-9]+$') 'product version'
Assert-Check ($version -ceq '6.5.5') 'expected 6.5.5'
Assert-Check ($props -ccontains 'ProductCode|{692375B9-4A06-46D3-B72E-89B9EBC4834B}') '6.5.5 product identity'
$family='{7247AE6B-4184-4240-B244-8259D2C6FC46}'
Assert-Check ($props -ccontains "UpgradeCode|$family") 'upgrade family'
$rules=@(Read-Table Upgrade)
Assert-Check ($rules -ccontains "$family||$version||1||PREVIOUSVERSION") 'detect prior editions'
Assert-Check ($rules -ccontains "$family|$version|||258||NEWERVERSION") 'detect newer editions'
$exeVersion="$version.0"
$app=@((Read-Table File) -cmatch '^App\|')
Assert-Check ($app.Count -eq 1 -and $app[0].Split('|')[4] -ceq $exeVersion) 'application file version'

$view=Invoke-Field $db OpenView @("SELECT ``Data`` FROM ``Binary`` WHERE ``Name``='StartupCleanup'")
try{
 [void](Invoke-Field $view Execute)
 $record=Invoke-Field $view Fetch
 Assert-Check ($null -ne $record) 'missing StartupCleanup'
 $size=Invoke-Field $record DataSize @(1) GetProperty
 Assert-Check ($size -gt 0 -and $size -le 1MB) 'StartupCleanup size'
 # msiReadStreamBytes returns one character per byte.
 $raw=Invoke-Field $record ReadStream @(1,$size,1)
 Assert-Check ($raw.Length -eq $size) 'incomplete StartupCleanup'
 $bytes=[byte[]]$raw.ToCharArray()
}finally{[void](Invoke-Field $view Close)}
$helper=[Reflection.Assembly]::ReflectionOnlyLoad($bytes)
Assert-Check ($helper.GetName().Name -ceq 'StartupCleanup') 'cleanup assembly name'
$metadata=@{}
foreach($attr in $helper.GetCustomAttributesData()){
 if($attr.AttributeType.Namespace -eq 'System.Reflection' -and $attr.ConstructorArguments.Count -eq 1){
  $metadata[$attr.AttributeType.Name]=$attr.ConstructorArguments[0].Value
 }
}
Assert-Check ($metadata.AssemblyProductAttribute -ceq 'DuoWall') 'StartupCleanup product'
Assert-Check ($metadata.AssemblyFileVersionAttribute -ceq $exeVersion) 'StartupCleanup file version'
Assert-Check ($metadata.AssemblyInformationalVersionAttribute -ceq $exeVersion) 'StartupCleanup product version'
Assert-Check ($helper.GetName().Version.ToString() -ceq $exeVersion) 'StartupCleanup assembly version'
Write-Host "Verified embedded StartupCleanup.exe for DuoWall $exeVersion"

$actions=@(Read-Table CustomAction)
Assert-Check ($actions.Count -eq 3 -and $actions -contains 'CleanStartup|1602|StartupCleanup|/uninstall' -and $actions -contains 'CleanStartupNoRollback|1090|StartupCleanup|/uninstall') 'cleanup actions'
Assert-Check ($actions -contains 'BackupSettings|2|StartupCleanup|/backup') 'per-user backup action'
$backupCondition='PREVIOUSVERSION AND NOT Installed AND NOT REMOVE'
foreach($name in 'InstallUISequence','InstallExecuteSequence','AdminUISequence','AdminExecuteSequence'){
 $rows=@(Read-Table $name)
 if($name.StartsWith('Install')){
  Assert-Check ($rows -contains 'FindRelatedProducts||25') "$name upgrade discovery"
  Assert-Check ($rows -contains 'AppSearch||50' -and $rows -contains 'LaunchConditions||100') "$name prerequisites"
 }
 $backup=@($rows -match '^BackupSettings\|')
 if($name -eq 'InstallExecuteSequence'){
  Assert-Check ($backup.Count -eq 1 -and $backup[0] -ceq "BackupSettings|$backupCondition|1450") 'backup before removal'
 }else{Assert-Check ($backup.Count -eq 0) 'unexpected backup action'}
 $clean=@($rows -match '^CleanStartup')
 if($name -eq 'InstallExecuteSequence'){
  Assert-Check ($rows -contains 'InstallInitialize||1500' -and $rows -contains 'RemoveExistingProducts||1510' -and $rows -contains 'ProcessComponents||1600') 'transactional major upgrade'
  Assert-Check ($clean.Count -eq 2 -and $rows -contains 'InstallFinalize||6600') 'uninstall sequence'
  $normal=($clean -match '^CleanStartup\|')[0].Split('|')
  $direct=($clean -match '^CleanStartupNoRollback\|')[0].Split('|')
  Assert-Check ($normal[2] -eq '6500' -and $direct[2] -eq '6501') 'cleanup ordering'
 }else{Assert-Check ($clean.Count -eq 0) "$name unexpected cleanup"}
}
$gate=@((Read-Table LaunchCondition) -match 'NETFRAMEWORKRELEASE')
Assert-Check ($gate.Count -eq 1) 'framework gate'
$condition=$gate[0].Split('|')[0]
# Read-only session. Never run the install sequence or custom actions.
[void](Invoke-Field $wi UILevel @(2) SetProperty)
$session=Invoke-Field $wi OpenPackage @($msi,1)
function Set-Field([string]$key,[string]$value){
 [void](Invoke-Field $session Property @($key,$value) SetProperty)
}
function Test-Condition([string]$expr,[int]$expected,[string]$label){
 $actual=Invoke-Field $session EvaluateCondition @($expr)
 Assert-Check ($actual -eq $expected) "$label ($actual vs $expected)"
}
$guard=@((Read-Table LaunchCondition) -match 'NEWERVERSION')
Assert-Check ($guard.Count -eq 1) 'downgrade guard'
$guardCondition=$guard[0].Split('|')[0]
Set-Field Installed ''
Set-Field PREVIOUSVERSION '{491AB1F1-4F62-49BD-964C-6BC40CC80380}'
Set-Field NEWERVERSION ''
Test-Condition $guardCondition 1 'allow previous 6.3.0'
Set-Field PREVIOUSVERSION '{82EC2DC4-90C8-43DF-AFD5-B10B73AFBC21}'
Test-Condition $guardCondition 1 'allow previous 6.5.1'
Set-Field PREVIOUSVERSION '{1758832D-08F8-4F60-9295-57FB342AE9A2}'
Test-Condition $guardCondition 1 'allow previous 6.5.2'
Set-Field PREVIOUSVERSION '{BA6B89E4-872F-416D-BEDE-30CDB345A28A}'
Test-Condition $guardCondition 1 'allow previous 6.5.3'
Set-Field PREVIOUSVERSION '{36165A5A-B424-4E9C-89D2-6AD14FEA94A3}'
Test-Condition $guardCondition 1 'allow previous 6.5.4'
Test-Condition $backupCondition 1 'backup on major upgrade'
Set-Field Installed '1'
Test-Condition $backupCondition 0 'no backup on repair'
Set-Field Installed ''
Set-Field REMOVE 'ALL'
Test-Condition $backupCondition 0 'no backup on removal'
Set-Field REMOVE ''
Set-Field PREVIOUSVERSION ''
Test-Condition $backupCondition 0 'no backup on clean install'
Set-Field NEWERVERSION '1'
Test-Condition $guardCondition 0 'block downgrade'
Set-Field NEWERVERSION ''
Assert-Check ((Invoke-Field $session DoAction @('AppSearch')) -eq 1) 'AppSearch'
$detected=Invoke-Field $session Property @('NETFRAMEWORKRELEASE') GetProperty
$release=(Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
Assert-Check ($detected -eq "#$release") 'detected Framework version'
Set-Field Installed ''
Test-Condition $condition ([int]($release -ge 528040)) 'host Framework'
foreach($case in @{'missing'=0;'#461808'=0;'#528039'=0;'#528040'=1;'#533320'=1;'#534296'=1}.GetEnumerator()){
 if($case.Key -eq 'missing'){Set-Field NETFRAMEWORKRELEASE ''}else{Set-Field NETFRAMEWORKRELEASE $case.Key}
 Test-Condition $condition $case.Value $case.Key
}
Set-Field NETFRAMEWORKRELEASE ''
foreach($case in @(
 @('install','','','','',0,0),
 @('repair','1','','','',0,0),
 @('partial','1','Main','','',0,0),
 @('upgrade','1','ALL','1','',0,0),
 @('uninstall','1','ALL','','',1,0),
 @('rollback disabled','1','ALL','','1',0,1)
)){
 Set-Field Installed $case[1]
 Set-Field REMOVE $case[2]
 Set-Field UPGRADINGPRODUCTCODE $case[3]
 Set-Field RollbackDisabled $case[4]
 Test-Condition $normal[1] $case[5] $case[0]
 Test-Condition $direct[1] $case[6] $case[0]
 Test-Condition $condition ([int][bool]$case[1]) "$($case[0]) without .NET"
}
Write-Host "MSI checks passed. Framework release $release. No installation performed."
