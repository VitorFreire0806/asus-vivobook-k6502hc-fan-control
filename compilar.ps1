# Compila com o csc que ja vem no Windows e roda os testes das regras de seguranca.
$ErrorActionPreference='Stop'
$b="$PSScriptRoot\bin"; New-Item -ItemType Directory -Force $b | Out-Null
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if(-not (Test-Path "$b\icone.ico")){
  Add-Type -AssemblyName System.Drawing
  $bmp=New-Object Drawing.Bitmap 256,256; $g=[Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode='AntiAlias'
  $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(24,26,31))),4,4,248,248)
  $cor=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(56,178,172))
  foreach($a in 0..4){ $g.ResetTransform(); $g.TranslateTransform(128,128); $g.RotateTransform($a*72); $g.FillPie($cor,-20,-104,92,104,200,115) }
  $g.ResetTransform(); $g.FillEllipse([Drawing.Brushes]::White,104,104,48,48)
  $m=New-Object IO.MemoryStream; $bmp.Save($m,[Drawing.Imaging.ImageFormat]::Png); $png=$m.ToArray()
  $w=New-Object IO.BinaryWriter ([IO.File]::Create("$b\icone.ico"))
  $w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]1);$w.Write([byte[]](0,0,0,0));$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$png.Length);$w.Write([uint32]22);$w.Write($png);$w.Close()
}
$o='/nologo','/platform:x64','/optimize+','/codepage:65001','/warn:4'
& $csc $o "/out:$b\TestesRegras.exe" "$PSScriptRoot\src\Controlador.cs" "$PSScriptRoot\src\TestesRegras.cs"; if($LASTEXITCODE){throw 'testes'}
& $csc $o "/out:$b\ControleCoolersServico.exe" /r:System.ServiceProcess.dll "$PSScriptRoot\src\Controlador.cs" "$PSScriptRoot\src\Servico.cs"; if($LASTEXITCODE){throw 'servico'}
& $csc $o /target:winexe "/win32icon:$b\icone.ico" "/out:$b\ControleCoolers.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\src\Energia.cs" "$PSScriptRoot\src\Turbo.cs" "$PSScriptRoot\src\Janela.cs"; if($LASTEXITCODE){throw 'janela'}
& "$b\TestesRegras.exe"; if($LASTEXITCODE){throw 'regras'}
& $csc $o "/out:$b\TestesEnergia.exe" "$PSScriptRoot\src\Energia.cs" "$PSScriptRoot\src\TestesEnergia.cs"; if($LASTEXITCODE){throw 'testes energia'}
& "$b\TestesEnergia.exe"; if($LASTEXITCODE){throw 'energia'}
