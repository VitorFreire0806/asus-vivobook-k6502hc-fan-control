# ASUS Vivobook K6502HC: controle dos coolers e do consumo

Aplicativo para Windows que controla os **dois coolers** do ASUS Vivobook Pro 15 K6502HC e mostra temperaturas e consumo de energia em tempo real. Foi feito porque o MyASUS não permite escolher a velocidade dos coolers.

*English: Windows app to manually control both fans of the ASUS Vivobook Pro 15 K6502HC, with temperature and power monitoring. Interface in Brazilian Portuguese.*

## O que faz

- **Coolers:** um slider para cada um, de 0 a 100%, juntos ou separados, com a rotação (RPM) ao vivo.
- **Temperatura:** CPU e GPU.
- **Consumo:** potência em watts da CPU, da memória e da GPU NVIDIA, e estimativa do notebook inteiro.
- **Bateria:** carga, descarga e tempo restante.
- **Modo automático:** devolve o controle ao firmware da ASUS com um clique.

O programa **mostra** a potência, mas não altera os limites de TDP (PL1/PL2) do processador.

## Proteções

- A partir de 88 °C, os dois coolers vão a 100% até baixar de 80 °C.
- Há uma velocidade mínima conforme a temperatura: 30% a partir de 50 °C, 40% a partir de 70 °C e 60% a partir de 80 °C.
- Se a janela fechar ou travar, se a temperatura não puder ser lida ou se um cooler não girar, o controle volta ao firmware.
- O controle também volta ao firmware quando a tela desliga ou o PC suspende.

## Compatibilidade

Testado **somente** no ASUS Vivobook Pro 15 **K6502HC** (Intel Core i9-11900H, RTX 3050, BIOS 303) com Windows 11. Outros modelos podem se comportar de outra forma.

É preciso ter o **MyASUS / ASUS System Control Interface** instalado. O programa usa a `AsusWinIO64.dll` que vem com ele; esse arquivo é da ASUS e não está neste repositório.

## Instalação

1. Abra o PowerShell na pasta do projeto e compile. O compilador já vem com o Windows, e os testes das regras de segurança rodam junto:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\compilar.ps1
   ```

2. Abra o PowerShell **como administrador** e instale:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\instalar.ps1
   ```

3. Abra `C:\Program Files\ControleCoolers\ControleCoolers.exe`.

Para remover, rode `desinstalar.ps1` como administrador.

## Como funciona

- `src/Servico.cs`: serviço do Windows, na conta SYSTEM, que fala com o driver da ASUS.
- `src/Controlador.cs`: regras de segurança.
- `src/Janela.cs`: interface, sem precisar de administrador.
- `src/Energia.cs`: leitura de consumo e bateria.

O modo manual do firmware vale para os dois coolers ao mesmo tempo. Por isso o programa sempre escreve nos dois; se escrevesse em um só, o outro pararia.

## Aviso

Projeto independente, sem vínculo com a ASUS. Controlar os coolers à mão pode causar superaquecimento. Use por sua conta e risco.

## Licença

[MIT](LICENSE)
