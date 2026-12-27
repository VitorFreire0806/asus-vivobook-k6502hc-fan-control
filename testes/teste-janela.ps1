# Abre pelo atalho, aciona a janela real e fotografa so ela.
param([string]$Saida)
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;
public static class U{
public delegate bool P(IntPtr h,IntPtr l);
[DllImport("user32")]public static extern bool SetProcessDPIAware();
[DllImport("user32")]public static extern bool EnumChildWindows(IntPtr h,P p,IntPtr l);
[DllImport("user32",CharSet=CharSet.Unicode)]public static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
[DllImport("user32")]public static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
[DllImport("user32")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,int f);
[DllImport("user32")]public static extern bool GetWindowRect(IntPtr h,out R r);
[DllImport("user32")]public static extern IntPtr GetParent(IntPtr h);
[DllImport("user32")]static extern short GetAsyncKeyState(int k);[DllImport("user32")]static extern bool GetCursorPos(out Pt p);[DllImport("user32")]static extern IntPtr WindowFromPoint(Pt p);[DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);public struct Pt{public int X,Y;}
public static string Mouse(uint alvo){Pt p;GetCursorPos(out p);uint q;GetWindowThreadProcessId(WindowFromPoint(p),out q);return (q==alvo?"SOBRE-O-APP":"fora")+((GetAsyncKeyState(1)&0x8000)!=0?" BOTAO":"");}
public struct R{public int L,T,Ri,B;}
public static List<IntPtr> Filhos(IntPtr h){var l=new List<IntPtr>();EnumChildWindows(h,(x,y)=>{l.Add(x);return true;},IntPtr.Zero);return l;}
public static string Tx(IntPtr h){var s=new StringBuilder(300);GetWindowText(h,s,300);return s.ToString();}
public static void Clique(IntPtr h,int x,int y){IntPtr l=(IntPtr)((y<<16)|x);SendMessage(h,0x201,(IntPtr)1,l);SendMessage(h,0x202,IntPtr.Zero,l);}
}
"@
[void][U]::SetProcessDPIAware()
$lnk="$([Environment]::GetFolderPath('Desktop'))\Controle dos Coolers.lnk"
Start-Process $lnk; Start-Sleep 4
$pr=Get-Process ControleCoolers; $h=$pr.MainWindowHandle
function Foto($n){ $r=New-Object U+R;[void][U]::GetWindowRect($h,[ref]$r);$b=New-Object Drawing.Bitmap ($r.Ri-$r.L),($r.B-$r.T);$g=[Drawing.Graphics]::FromImage($b);$d=$g.GetHdc();[void][U]::PrintWindow($h,$d,2);$g.ReleaseHdc($d);$b.Save("$Saida\$n.png") }
function Textos($t){ "[$t] " + (([U]::Filhos($h)|%{[U]::Tx($_)}|?{$_}) -join ' | ') }
function Esperar($seg){ $a="";1..($seg*5)|%{ Start-Sleep -m 200; $v=(([U]::Filhos($h)|%{[U]::Tx($_)}|?{$_ -match "^(\d+%|Auto)$"}) -join "/")+" mouse="+[U]::Mouse($pr.Id); if($v -ne $a){"   $v";$a=$v} } }
function Tam($x){$r=New-Object U+R;[void][U]::GetWindowRect($x,[ref]$r);@(($r.Ri-$r.L),($r.B-$r.T))}
$f=[U]::Filhos($h)
$bt=$f|?{[U]::Tx($_) -eq "Autom$([char]225)tico"}|select -First 1; $vi=$f|?{[U]::Tx($_) -eq 'Vincular os dois'}
$sl=$f|?{[U]::Tx($_) -eq '' -and (Tam $_)[1] -lt 60 -and (Tam $_)[1] -gt 20 -and [U]::GetParent($_) -ne $h}
"sliders: $($sl.Count)"
Textos 'aberto'; Foto '1-aberto'
$t=Tam $sl[0]; [U]::Clique($sl[0],[int]($t[0]*0.8),[int]($t[1]/2)); Esperar 6; Textos 'slider1 ~80% vinculado'; Foto '2-manual'
[U]::Clique($vi,10,10); [U]::Clique($sl[1],[int]($t[0]*0.2),[int]($t[1]/2)); Esperar 6; Textos 'desvinculado, slider2 ~20%'; Foto '3-separados'
[U]::Clique($bt,10,10); Esperar 5; Textos 'botao Automatico'
[U]::Clique($sl[0],[int]($t[0]*0.8),[int]($t[1]/2)); Start-Sleep 4; Stop-Process $pr -Force; Start-Sleep 1
$c=New-Object IO.Pipes.NamedPipeClientStream '.','ControleCoolers','InOut';$c.Connect(3000);$c.Write([Text.Encoding]::ASCII.GetBytes("GET`n"),0,4);"[app morto a forca] "+(New-Object IO.StreamReader $c).ReadLine();$c.Dispose()
