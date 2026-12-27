# Teste real pelo servico instalado (sem administrador). ~1 min.
function Abrir{ $script:c=New-Object IO.Pipes.NamedPipeClientStream '.','ControleCoolers','InOut'; $c.Connect(3000); $script:r=New-Object IO.StreamReader $c }
function Cmd($t){ $b=[Text.Encoding]::ASCII.GetBytes("$t`n"); $c.Write($b,0,$b.Length); $r.ReadLine() }
function Ver($rot,$n,$cmd){ $x=Cmd $cmd; 1..$n|%{ Start-Sleep -m 1000; $x=Cmd 'GET' }; "{0,-34} {1}" -f $rot,$x }
Abrir
Ver 'automatico' 3 'GET'
Ver 'pedido 90/45' 7 'SET 90 45'
Ver 'pedido 45/90' 7 'SET 45 90'
Ver 'pedido 0/0 (deve subir ao piso)' 7 'SET 0 0'
Ver 'AUTO' 6 'AUTO'
Ver 'pedido 80/80' 3 'SET 80 80'
$c.Dispose(); Start-Sleep 1; Abrir; Ver 'apos queda da conexao' 1 'GET'
Ver 'pedido 80/80' 3 'SET 80 80'
Start-Sleep 9; Ver 'apos 9 s de janela congelada' 1 'GET'; $c.Dispose()
