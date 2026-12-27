# Sonda SOMENTE LEITURA: RPM dos coolers e temperaturas pela DLL da ASUS.
Add-Type @"
using System;using System.Runtime.InteropServices;
public static class W{
[DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]public static extern IntPtr LoadLibrary(string p);
[DllImport("AsusWinIO64.dll")]public static extern void InitializeWinIo();
[DllImport("AsusWinIO64.dll")]public static extern void ShutdownWinIo();
[DllImport("AsusWinIO64.dll")]public static extern int HealthyTable_FanCounts();
[DllImport("AsusWinIO64.dll")]public static extern void HealthyTable_SetFanIndex(byte i);
[DllImport("AsusWinIO64.dll")]public static extern int HealthyTable_FanRPM();
[DllImport("AsusWinIO64.dll")]public static extern ulong Thermal_Read_Cpu_Temperature();
}
"@
$svc=(Get-CimInstance Win32_Service -Filter "Name='ASUSSystemAnalysis'").PathName.Trim('"')
$dll=Join-Path (Split-Path $svc) 'AsusWinIO64.dll'
"DLL: $dll  handle=" + [W]::LoadLibrary($dll)
[W]::InitializeWinIo()
"Coolers: " + [W]::HealthyTable_FanCounts()
1..4 | % { $r=foreach($i in 0,1){[W]::HealthyTable_SetFanIndex($i);Start-Sleep -m 100;[W]::HealthyTable_FanRPM()}
 "RPM0=$($r[0]) RPM1=$($r[1]) CPU=$([W]::Thermal_Read_Cpu_Temperature())"; Start-Sleep -m 700}
[W]::ShutdownWinIo()
