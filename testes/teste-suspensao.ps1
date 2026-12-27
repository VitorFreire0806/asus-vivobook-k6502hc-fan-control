# Poe o app em manual ~70%, apaga a tela (espera S0) por 30 s, acorda e registra o RPM pela ATKACPI (so leitura).
Add-Type @"
using System;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class Z{
public delegate bool P(IntPtr h,IntPtr l);
[DllImport("user32")]static extern bool EnumChildWindows(IntPtr h,P p,IntPtr l);
[DllImport("user32")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
[DllImport("user32")]public static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
[DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowTextLength(IntPtr h);
[DllImport("user32")]static extern IntPtr GetParent(IntPtr h);
[DllImport("user32")]public static extern void mouse_event(int f,int x,int y,int d,IntPtr e);
[DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr CreateWaitableTimer(IntPtr a,bool m,string n);
[DllImport("kernel32",SetLastError=true)]static extern bool SetWaitableTimer(IntPtr h,ref long d,int p,IntPtr c,IntPtr a,bool acordar);
[DllImport("kernel32")]public static extern uint WaitForSingleObject(IntPtr h,uint ms);
[DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr CreateFile(string n,uint a,uint s,IntPtr p,uint c,uint f,IntPtr t);
[DllImport("kernel32")]static extern bool DeviceIoControl(IntPtr h,uint c,byte[] i,uint n,byte[] o,uint m,ref uint r,IntPtr v);
public static void Tecla(IntPtr j,int k,int n){EnumChildWindows(j,(x,l)=>{if(GetWindowTextLength(x)==0&&GetParent(x)!=j){for(int i=0;i<n;i++)SendMessage(x,0x100,(IntPtr)k,IntPtr.Zero);return false;}return true;},IntPtr.Zero);}
public static IntPtr Alarme(int s){IntPtr h=CreateWaitableTimer(IntPtr.Zero,true,null);long d=-10000000L*s;return SetWaitableTimer(h,ref d,0,IntPtr.Zero,IntPtr.Zero,true)?h:IntPtr.Zero;}
static IntPtr atk=CreateFile(@"\\.\ATKACPI",0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
public static int Rpm(){byte[] b=new byte[16];BitConverter.GetBytes(0x53545344u).CopyTo(b,0);BitConverter.GetBytes(8u).CopyTo(b,4);BitConverter.GetBytes(0x00110013u).CopyTo(b,8);byte[] o=new byte[16];uint r=0;return DeviceIoControl(atk,0x22240C,b,16,o,16,ref r,IntPtr.Zero)?(BitConverter.ToInt32(o,0)&0xFFFF)*100:-1;}
}
"@
function L($t){ "$(Get-Date -f HH:mm:ss.fff) $t" }
function Ver{ $c=New-Object IO.Pipes.NamedPipeClientStream '.','ControleCoolers','InOut';$c.Connect(3000);$c.Write([Text.Encoding]::ASCII.GetBytes("GET`n"),0,4);$x=(New-Object IO.StreamReader $c).ReadLine();$c.Dispose();$x }
$a=Get-Process ControleCoolers -ea 0
if(-not $a){ Start-Process "$([Environment]::GetFolderPath('Desktop'))\Controle dos Coolers.lnk"; Start-Sleep 3; $a=Get-Process ControleCoolers }
[Z]::Tecla($a.MainWindowHandle,0x24,1); [Z]::Tecla($a.MainWindowHandle,0x22,0); [Z]::Tecla($a.MainWindowHandle,0x21,7)
Start-Sleep 6; L "antes: $(Ver)"
$t=[Z]::Alarme(30); L "alarme criado: $($t -ne [IntPtr]::Zero); apagando a tela"
[void][Z]::PostMessage($a.MainWindowHandle,0x112,[IntPtr]0xF170,[IntPtr]2)
do{ $w=[Z]::WaitForSingleObject($t,3000); L "tela apagada: cooler 1 = $([Z]::Rpm()) RPM" }while($w -eq 258)
[Z]::mouse_event(1,1,1,0,[IntPtr]::Zero); [Z]::mouse_event(1,-1,-1,0,[IntPtr]::Zero); L 'acordando'
1..4|%{ Start-Sleep 2; L "depois: $(Ver)" }
[void]$a.CloseMainWindow(); [void]$a.WaitForExit(5000); L "app fechado: $(Ver)"
