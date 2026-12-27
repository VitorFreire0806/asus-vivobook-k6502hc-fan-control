# Execute como administrador. Parar o servico ja devolve os coolers ao automatico.
Stop-Service ControleCoolers -Force; sc.exe delete ControleCoolers
Remove-Item "$env:ProgramFiles\ControleCoolers\ControleCoolers.exe","$env:ProgramFiles\ControleCoolers\ControleCoolersServico.exe"
Remove-Item "$env:ProgramFiles\ControleCoolers"
Remove-Item "$([Environment]::GetFolderPath('Desktop'))\Controle dos Coolers.lnk" -ErrorAction SilentlyContinue
