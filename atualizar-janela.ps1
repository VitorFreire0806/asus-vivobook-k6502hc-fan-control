# Troca so a janela instalada (UAC), sem parar o servico, e devolve o valor dos coolers que estava em uso.
# Entre fechar e reabrir, os coolers ficam alguns segundos no automatico.
param([switch]$Copiar)
$dst="$env:ProgramFiles\ControleCoolers\ControleCoolers.exe"; $novo="$PSScriptRoot\bin\ControleCoolers.exe"
if($Copiar){
  $a=Get-Process ControleCoolers -ea 0
  if($a){ [void]$a.CloseMainWindow(); if(-not $a.WaitForExit(6000)){ exit 2 } }
  try{ Copy-Item $novo $dst -Force -ErrorAction Stop; exit 0 }catch{ exit 3 }
}
Add-Type 'using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;public class JN{public delegate bool E(IntPtr h,IntPtr l);[DllImport("user32")]static extern bool EnumChildWindows(IntPtr p,E e,IntPtr l);[DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);[DllImport("user32")]static extern bool GetClientRect(IntPtr h,out R r);[DllImport("user32")]public static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);public struct R{public int a,b,c,d;}
public static string Txt(IntPtr h){var s=new StringBuilder(300);GetWindowText(h,s,300);return s.ToString();}
public static List<IntPtr> Filhos(IntPtr p){var r=new List<IntPtr>();EnumChildWindows(p,(h,l)=>{r.Add(h);return true;},IntPtr.Zero);return r;}
public static bool Slider(IntPtr h){R r;GetClientRect(h,out r);return Txt(h)==""&&r.d>0&&Math.Abs((double)r.c/r.d-408.0/28)<0.5;}}'
function Ler($h){ @([JN]::Filhos($h)|%{[JN]::Txt($_)}) }
$a=Get-Process ControleCoolers -ea 0; $antes=@()
if($a){ $antes=@(Ler $a.MainWindowHandle | ?{$_ -match '^\d+%$'} | %{[int]$_.TrimEnd('%')}) }
"antes: $($antes -join '/')"
try{ $p=Start-Process powershell -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Copiar" -ErrorAction Stop; "copia: codigo $($p.ExitCode)" }catch{ "Nao trocado: $($_.Exception.Message)"; exit 1 }
if(-not (Get-Process ControleCoolers -ea 0)){ explorer.exe "$([Environment]::GetFolderPath('Desktop'))\Controle dos Coolers.lnk" }
$h=[IntPtr]::Zero
foreach($i in 1..40){ Start-Sleep -m 250; $a=Get-Process ControleCoolers -ea 0; if($a -and $a.MainWindowHandle -ne 0 -and ((Ler $a.MainWindowHandle) -match '^\d+ RPM$')){ $h=$a.MainWindowHandle; break } }
if($h -eq [IntPtr]::Zero){ 'A janela nova nao conectou ao servico.'; exit 1 }
if($antes.Count -eq 2){
  $s=@([JN]::Filhos($h)|?{[JN]::Slider($_)}); "sliders: $($s.Count)"
  if($antes[0] -ne $antes[1]){ $v=[JN]::Filhos($h)|?{[JN]::Txt($_) -eq 'Vincular os dois'}; [void][JN]::SendMessage($v,0xF5,0,0) }
  foreach($i in 0,1){ [void][JN]::SendMessage($s[$i],0x100,0x23,0); for($n=$antes[$i];$n -lt 100;$n++){ [void][JN]::SendMessage($s[$i],0x100,0x25,0) } }
}
Start-Sleep 8; (Ler $h | ?{$_ -match 'RPM|%|Turbo da|Manual|Autom|°C'}) -join ' | '
