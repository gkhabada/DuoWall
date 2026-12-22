[CmdletBinding()]
param([Parameter(Mandatory)][string]$Msi)
$ErrorActionPreference='Stop'
$msi=(Resolve-Path -LiteralPath $Msi).Path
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
$actions=@(Read-Table CustomAction)
Assert-Check ($actions.Count -eq 2 -and $actions -contains 'CleanStartup|1602|StartupCleanup|/uninstall' -and $actions -contains 'CleanStartupNoRollback|1090|StartupCleanup|/uninstall') 'cleanup actions'
foreach($name in 'InstallUISequence','InstallExecuteSequence','AdminUISequence','AdminExecuteSequence'){
 $rows=@(Read-Table $name)
 if($name.StartsWith('Install')){
  Assert-Check ($rows -contains 'AppSearch||50' -and $rows -contains 'LaunchConditions||100') "$name prerequisites"
 }
 $clean=@($rows -match '^CleanStartup')
 if($name -eq 'InstallExecuteSequence'){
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
