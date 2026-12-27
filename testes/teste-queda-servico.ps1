# Elevado: atualiza o servico e o derruba a forca com os coolers em 100%.
$raiz = Split-Path $PSScriptRoot
& "$raiz\instalar.ps1"
$saida = "$PSScriptRoot\resultado-queda-servico.txt"
function Abrir { $script:c = New-Object IO.Pipes.NamedPipeClientStream '.','ControleCoolers','InOut'; $c.Connect(15000); $script:r = New-Object IO.StreamReader $c }
function Cmd($t) { $b = [Text.Encoding]::ASCII.GetBytes("$t`n"); $c.Write($b, 0, $b.Length); $r.ReadLine() }
function SvcPid { (Get-CimInstance Win32_Service -Filter "Name='ControleCoolers'").ProcessId }
$(try {
  Start-Sleep 1; Abrir; [void](Cmd 'SET 100 100')
  1..7 | % { Start-Sleep 1; $x = Cmd 'GET' }
  "antes da queda (pid $(SvcPid)): $x"
  $t = Get-Date; Stop-Process -Id (SvcPid) -Force; "servico derrubado a forca"; $c.Dispose()
  Abrir; "servico de volta em $([int]((Get-Date)-$t).TotalMilliseconds) ms (pid $(SvcPid))"
  1..8 | % { Start-Sleep 1; $x = Cmd 'GET' }
  "8 s depois: $x"; $c.Dispose()
} catch { "ERRO $_" }) | Set-Content $saida -Encoding utf8
