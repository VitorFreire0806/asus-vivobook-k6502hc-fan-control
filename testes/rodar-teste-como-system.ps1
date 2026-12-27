# Elevado (UAC): roda o teste como SYSTEM numa tarefa temporaria e remove a tarefa.
$t='ControleCoolers_Teste'; $f="$PSScriptRoot\teste-controle.ps1"
function Run-Sys($extra,$max){
  $a=New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Argument "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$f`" $extra"
  $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
  Register-ScheduledTask $t -Action $a -Settings $s -User 'SYSTEM' -RunLevel Highest -Force | Out-Null
  Start-ScheduledTask $t; Start-Sleep 2; $w=0
  while((Get-ScheduledTask $t).State -eq 'Running' -and $w -lt $max){Start-Sleep 1;$w++}
  if((Get-ScheduledTask $t).State -eq 'Running'){Stop-ScheduledTask $t;$travou=$true}
  Unregister-ScheduledTask $t -Confirm:$false; return [bool]$travou }
try{ [void](Run-Sys '' 120) } finally { [void](Run-Sys '-SoReset' 20) }
