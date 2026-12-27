# Compara o teto de potencia da CPU nos perfis ASUS (0=equilibrado, 2=desempenho; IDs do G-Helper). Sempre restaura o inicial.
Add-Type @"
using System;using System.Runtime.InteropServices;public static class K{
[DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr CreateFile(string n,uint a,uint s,IntPtr p,uint c,uint f,IntPtr t);
[DllImport("kernel32")]static extern bool DeviceIoControl(IntPtr h,uint c,byte[] i,uint n,byte[] o,uint m,ref uint r,IntPtr v);
static IntPtr h=CreateFile(@"\\.\ATKACPI",0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
static uint X(uint m,uint id,uint v){byte[] b=new byte[16];BitConverter.GetBytes(m).CopyTo(b,0);BitConverter.GetBytes(8u).CopyTo(b,4);BitConverter.GetBytes(id).CopyTo(b,8);BitConverter.GetBytes(v).CopyTo(b,12);byte[] o=new byte[16];uint r=0;DeviceIoControl(h,0x22240C,b,16,o,16,ref r,IntPtr.Zero);return BitConverter.ToUInt32(o,0);}
public static uint Ler(){return X(0x53545344,0x00110019,0);} public static uint Por(uint v){return X(0x53564544,0x00110019,v);}}
"@
$c=New-Object IO.Pipes.NamedPipeClientStream '.','ControleCoolers','InOut';$c.Connect(3000);$r=New-Object IO.StreamReader $c
function Q($t){$b=[Text.Encoding]::ASCII.GetBytes("$t`n");$c.Write($b,0,$b.Length);$r.ReadLine()}
$ini=[K]::Ler(); "perfil inicial 0x{0:X8}" -f $ini; $orig=$ini -band 0xFF
if($orig -gt 2){'perfil inesperado; nada alterado';return}
[void](Q 'SET 100 100')
$j=1..8|%{Start-Process python -ArgumentList '-c',"`"import time;t=time.time()+60`nwhile time.time()<t: sum(i*i for i in range(20000))`"" -WindowStyle Hidden -PassThru}
try{ foreach($m in 2,0,2){ "perfil $m -> resposta $([K]::Por($m)), lido 0x{0:X8}" -f [K]::Ler(); $t=Get-Date
 while(((Get-Date)-$t).TotalSeconds -lt 17){Start-Sleep -m 900;$v=Q 'GET';$k=Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation -Filter "Name='_Total'";$e=Get-CimInstance Win32_PerfFormattedData_PowerMeterCounter_EnergyMeter|?{$_.Name -match 'PKG'}|select -First 1
 $tc=[int][regex]::Match($v,'cpu=(-?\d+)').Groups[1].Value;"   {0} {1:N2}GHz {2:N1}W {3}C" -f (Get-Date -f HH:mm:ss),($k.PercentProcessorPerformance*0.02496),($e.Power/1000),$tc;if($tc -ge 92){throw 'quente'}}}
}finally{[void][K]::Por($orig);$j|?{!$_.HasExited}|Stop-Process -Force -ea 0;"perfil final 0x{0:X8}" -f [K]::Ler();$c.Dispose()}
