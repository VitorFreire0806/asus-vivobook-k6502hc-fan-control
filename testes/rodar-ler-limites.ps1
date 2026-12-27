$t='ControleCoolers_Leitura'
$a=New-ScheduledTaskAction -Execute "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Argument "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$PSScriptRoot\ler-limites.ps1`""
Register-ScheduledTask $t -Action $a -User 'SYSTEM' -RunLevel Highest -Force -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 3))|Out-Null
Start-ScheduledTask $t; Start-Sleep 85; Unregister-ScheduledTask $t -Confirm:$false
