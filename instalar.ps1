# Instala (UAC): copia para Program Files e registra o servico ControleCoolers (conta SYSTEM).
$log="$PSScriptRoot\instalacao.log"; $n='ControleCoolers'; $dst="$env:ProgramFiles\ControleCoolers"
try{
  $ErrorActionPreference='Stop'
  if(Get-Service $n -ea 0){ Stop-Service $n -Force; Start-Sleep 1 }
  New-Item -ItemType Directory -Force $dst | Out-Null
  Copy-Item "$PSScriptRoot\bin\ControleCoolers.exe","$PSScriptRoot\bin\ControleCoolersServico.exe" $dst -Force
  if(-not (Get-Service $n -ea 0)){
    New-Service $n -BinaryPathName "`"$dst\ControleCoolersServico.exe`"" -DisplayName 'Controle dos Coolers' -StartupType Automatic -Description 'Controla os coolers do notebook ASUS e devolve ao automatico por seguranca.' | Out-Null }
  # Se cair, reinicia em 1 s; toda partida devolve ao automatico.
  sc.exe failure $n reset= 3600 actions= restart/1000/restart/1000/restart/5000 | Out-Null
  sc.exe failureflag $n 1 | Out-Null
  Start-Service $n
  "OK: $((Get-Service $n).Status)" | Set-Content $log -Encoding utf8
}catch{ "ERRO: $_" | Set-Content $log -Encoding utf8 }
