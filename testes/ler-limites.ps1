# SOMENTE LEITURA (conta SYSTEM): limites de potencia e temperaturas da placa, por ~70 s.
$o="$PSScriptRoot\resultado-limites.txt"; [IO.File]::WriteAllText($o,'')
$f='Thermal_Read_CpuDptf_PowerLimit1','Thermal_Read_CpuDptf_PowerLimit2','Thermal_Read_Cpu_Temperature','Thermal_Read_UpCpu_Temperature','Thermal_Read_BoardTS0L_Temperature','Thermal_Read_BoardTS0R_Temperature','Thermal_Read_GpuTS1L_Temperature','Thermal_Read_ChargerChoke_Temperature','Thermal_Read_BatteryConnector_Temperature','Thermal_Read_GpuVrm_Temperature'
$d=($f|%{"[DllImport(`"AsusWinIO64.dll`")]public static extern int $_();"}) -join "`n"
Add-Type ("using System;using System.Runtime.InteropServices;public static class R{[DllImport(`"kernel32`",CharSet=CharSet.Unicode)]public static extern IntPtr LoadLibrary(string p);[DllImport(`"AsusWinIO64.dll`")]public static extern void InitializeWinIo();`n"+$d+"}")
$s=(Get-CimInstance Win32_Service -Filter "Name='ASUSSystemAnalysis'").PathName.Trim('"')
[void][R]::LoadLibrary((Join-Path (Split-Path $s) 'AsusWinIO64.dll')); [R]::InitializeWinIo()
[IO.File]::AppendAllText($o,"hora PL1 PL2 CPU UpCpu TS0L TS0R GpuTS1L Choke BatCon GpuVrm`r`n")
$t=Get-Date
while(((Get-Date)-$t).TotalSeconds -lt 72){ $v=$f|%{[R]::$_()}; [IO.File]::AppendAllText($o,"$(Get-Date -f HH:mm:ss) $($v -join ' ')`r`n"); Start-Sleep 3 }
