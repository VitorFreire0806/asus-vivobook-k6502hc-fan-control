# SOMENTE LEITURA: DSTS via \\.\ATKACPI + verificacao de acesso ao driver.
Add-Type @"
using System;using System.Runtime.InteropServices;
public static class A{
[DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]public static extern IntPtr CreateFile(string n,uint a,uint s,IntPtr p,uint c,uint f,IntPtr t);
[DllImport("kernel32",SetLastError=true)]public static extern bool DeviceIoControl(IntPtr h,uint c,byte[] i,uint n,byte[] o,uint m,ref uint r,IntPtr v);
public static string Open(string n){IntPtr h=CreateFile(n,0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);int e=Marshal.GetLastWin32Error();return n+" -> "+(h==new IntPtr(-1)?"erro "+e:"abriu");}
public static string Dsts(uint id){IntPtr h=CreateFile(@"\\.\ATKACPI",0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
byte[] b=new byte[16];BitConverter.GetBytes(0x53545344u).CopyTo(b,0);BitConverter.GetBytes(8u).CopyTo(b,4);BitConverter.GetBytes(id).CopyTo(b,8);byte[] o=new byte[16];uint r=0;
bool ok=DeviceIoControl(h,0x22240C,b,16,o,16,ref r,IntPtr.Zero);return "0x"+id.ToString("X8")+" ok="+ok+" -> 0x"+BitConverter.ToUInt32(o,0).ToString("X8");}
}
"@
$sys='AsusSAIO.sys'; [A]::Open('\\.\ATKACPI')
$f=Join-Path (Split-Path (Get-CimInstance Win32_Service -Filter "Name='ASUSSystemAnalysis'").PathName.Trim('"')) $sys
[regex]::Matches([Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($f)),'\\(Device|DosDevices|\?\?)\\\w+') | % Value | select -Unique
'AsusSAIO','WinIo' | % {[A]::Open("\\.\$_")}
0x00110013,0x00110014,0x00110031,0x00120094,0x00120097,0x00110019,0x00120075,0x00110018,0x00110022,0x00110023 | % {[A]::Dsts($_)}
