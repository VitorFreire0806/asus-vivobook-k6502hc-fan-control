param([switch]$SoReset)
# TESTE MINIMO DE CONTROLE (conta SYSTEM). Usa so a DLL oficial da ASUS ja instalada.
# Duty entre 50% e 100%, aborta em 88 C, sempre devolve ao automatico no finally.
$log="$PSScriptRoot\resultado-controle.txt"
function Out-Log($t){ $l="$(Get-Date -f HH:mm:ss.f)  $t"; $l; [IO.File]::AppendAllText($log,"$l`r`n") }
if(-not $SoReset){[IO.File]::WriteAllText($log,"")}; Out-Log "Conta: $([Security.Principal.WindowsIdentity]::GetCurrent().Name)  reset=$SoReset"
Add-Type @"
using System;using System.Runtime.InteropServices;
public static class W{
[DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]public static extern IntPtr LoadLibrary(string p);
[DllImport("AsusWinIO64.dll")]public static extern void InitializeWinIo();
[DllImport("AsusWinIO64.dll")]public static extern void ShutdownWinIo();
[DllImport("AsusWinIO64.dll")]public static extern int HealthyTable_FanCounts();
[DllImport("AsusWinIO64.dll")]public static extern void HealthyTable_SetFanIndex(byte i);
[DllImport("AsusWinIO64.dll")]public static extern int HealthyTable_FanRPM();
[DllImport("AsusWinIO64.dll")]public static extern void HealthyTable_SetFanTestMode(byte m);
[DllImport("AsusWinIO64.dll")]public static extern void HealthyTable_SetFanPwmDuty(short d);
[DllImport("AsusWinIO64.dll")]public static extern ulong Thermal_Read_Cpu_Temperature();
[DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateFile(string n,uint a,uint s,IntPtr p,uint c,uint f,IntPtr t);
[DllImport("kernel32",SetLastError=true)]static extern bool DeviceIoControl(IntPtr h,uint c,byte[] i,uint n,byte[] o,uint m,ref uint r,IntPtr v);
static IntPtr atk=CreateFile(@"\\.\ATKACPI",0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
public static int AtkRpm(){byte[] b=new byte[16];BitConverter.GetBytes(0x53545344u).CopyTo(b,0);BitConverter.GetBytes(8u).CopyTo(b,4);BitConverter.GetBytes(0x00110013u).CopyTo(b,8);byte[] o=new byte[16];uint r=0;
return DeviceIoControl(atk,0x22240C,b,16,o,16,ref r,IntPtr.Zero)?(BitConverter.ToInt32(o,0)&0xFFFF)*100:-1;}
}
"@
$svc=(Get-CimInstance Win32_Service -Filter "Name='ASUSSystemAnalysis'").PathName.Trim('"')
$dll=Join-Path (Split-Path $svc) 'AsusWinIO64.dll'
if((Get-AuthenticodeSignature $dll).Status -ne 'Valid'){Out-Log 'DLL sem assinatura valida; abortado';exit 1}
[void][W]::LoadLibrary($dll); [W]::InitializeWinIo()
$n=0; $script:abort=$false
function Read-All($tag){
  $r=for($i=0;$i -lt $n;$i++){[W]::HealthyTable_SetFanIndex($i);Start-Sleep -m 60;[W]::HealthyTable_FanRPM()}
  $t=[int][W]::Thermal_Read_Cpu_Temperature()
  Out-Log ("{0,-16} RPM(DLL)={1}  RPM(ATKACPI)={2}  CPU={3}C" -f $tag,($r -join ' / '),[W]::AtkRpm(),$t)
  if($t -ge 88 -or $t -le 0){$script:abort=$true;Out-Log 'Temperatura fora do limite: abortando'}
}
function Set-Fan($i,$pct){[W]::HealthyTable_SetFanIndex($i);Start-Sleep -m 20
  if($pct -eq 0){[W]::HealthyTable_SetFanTestMode(0);[W]::HealthyTable_SetFanPwmDuty(0)}
  else{[W]::HealthyTable_SetFanTestMode(1);[W]::HealthyTable_SetFanPwmDuty([int]($pct*255/100))}}
try{
  $n=[W]::HealthyTable_FanCounts(); Out-Log "Coolers segundo o firmware: $n"
  if($n -lt 1 -or $n -gt 4){Out-Log 'Contagem invalida; nada foi escrito';return}
  if($SoReset){return}
  1..3|%{Read-All 'automatico';Start-Sleep -m 800}
  for($f=0;$f -lt $n -and -not $script:abort;$f++){
    foreach($pct in 100,50){ if($script:abort){break}
      Set-Fan $f $pct; Out-Log "--> cooler $f em $pct%"
      1..6|%{ if(-not $script:abort){Start-Sleep -m 1100;Read-All "f$f=$pct%"} } }
    Set-Fan $f 0; Out-Log "--> cooler $f no automatico"
    1..4|%{Start-Sleep -m 1000;Read-All 'automatico'}
  }
}finally{ if($n -ge 1 -and $n -le 4){for($f=0;$f -lt $n;$f++){Set-Fan $f 0}}; [W]::ShutdownWinIo(); Out-Log 'FIM (automatico restaurado)' }
