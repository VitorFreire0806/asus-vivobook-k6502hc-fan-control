using System;
using System.Collections.Generic;

// Acesso ao hardware, separado para permitir testes sem mexer nos coolers.
public interface IHardware
{
    int LerRpm(int cooler);
    int LerTempCpu();             // <= 0 = leitura invalida
    int LerTempGpu();             // <= 0 = indisponivel
    void AplicarManual(int[] pct); // sempre os dois juntos: o modo manual do firmware e global
    void AplicarAutomatico();
}

public class Estado
{
    public bool Manual, Pausado, Emergencia;
    public int[] Alvo = { 50, 50 };
    public int[] Efetivo = { -1, -1 };  // -1 = firmware no comando
    public int[] Rpm = { -1, -1 };
    public int Cpu = -1, Gpu = -1;
    public string Msg = "";
}

// Regras de seguranca. O tempo entra em ms (cresce tambem durante a suspensao).
public class Controlador
{
    public const int TempMax = 88, TempVolta = 80;
    public const long PrazoContato = 6000;   // sem noticias da janela por 6 s => automatico
    const long JanelaTemp = 10000;           // o piso usa a maior temperatura dos ultimos 10 s
    const int Reaplicar = 5;                 // regrava a cada 5 ciclos, caso outro programa mexa

    readonly IHardware hw;
    readonly object trava = new object();    // estado + escrita no hardware
    readonly Estado e = new Estado();
    readonly Queue<KeyValuePair<long, int>> hist = new Queue<KeyValuePair<long, int>>();
    long contato = long.MinValue / 2;
    bool telaDesligada, suspenso;
    int falhasTemp, ciclos;
    int[] parado = { 0, 0 };

    public Controlador(IHardware h) { hw = h; }

    public static int Piso(int t)
    {
        if (t >= 80) return 60;
        if (t >= 70) return 40;
        if (t >= 50) return 30;
        return 0;
    }

    static int Limitar(int v) { return Math.Max(0, Math.Min(100, v)); }

    public void Contato(long agora) { lock (trava) contato = agora; }

    public void PedirManual(int a, int b, long agora)
    {
        lock (trava)
        {
            contato = agora;
            e.Alvo[0] = Limitar(a); e.Alvo[1] = Limitar(b);
            if (!e.Manual) { e.Manual = true; e.Msg = ""; falhasTemp = 0; hist.Clear(); parado[0] = parado[1] = 0; }
        }
    }

    public void PedirAutomatico(string motivo) { lock (trava) IrParaAutomatico(motivo); }

    void IrParaAutomatico(string motivo)
    {
        bool precisa = e.Manual || e.Efetivo[0] >= 0;
        e.Manual = false; e.Emergencia = false;
        if (precisa) { e.Msg = motivo; SoltarHardware(); }
    }

    void SoltarHardware()
    {
        hw.AplicarAutomatico();
        e.Efetivo[0] = e.Efetivo[1] = -1;
    }

    public void Tela(bool desligada) { lock (trava) { telaDesligada = desligada; AplicarPausa(); } }
    public void Suspender(bool s) { lock (trava) { suspenso = s; AplicarPausa(); } }

    void AplicarPausa()
    {
        e.Pausado = telaDesligada || suspenso;
        // Escreve na hora, sem esperar o proximo ciclo: o PC pode congelar em seguida.
        if (e.Pausado && e.Efetivo[0] >= 0) SoltarHardware();
        hist.Clear();
    }

    public bool Ativo(long agora) { lock (trava) return e.Manual || agora - contato <= PrazoContato; }

    public void Ciclo(long agora)
    {
        lock (trava)
        {
            if (e.Manual && agora - contato > PrazoContato)
                IrParaAutomatico("A janela parou de responder; voltei ao automático.");
            if (!e.Manual && agora - contato > PrazoContato) return;
            if (e.Pausado) return;

            e.Cpu = hw.LerTempCpu();
            e.Gpu = hw.LerTempGpu();
            for (int i = 0; i < 2; i++) e.Rpm[i] = hw.LerRpm(i);
            if (!e.Manual) return;

            if (e.Cpu <= 0 || e.Cpu > 125)
            {
                if (++falhasTemp >= 3) IrParaAutomatico("Não consegui ler a temperatura; voltei ao automático.");
                // Sem leitura confiavel nunca aplica um valor novo.
                return;
            }
            falhasTemp = 0;

            int t = Math.Max(e.Cpu, e.Gpu);
            hist.Enqueue(new KeyValuePair<long, int>(agora, t));
            while (hist.Count > 0 && agora - hist.Peek().Key > JanelaTemp) hist.Dequeue();
            int pico = t;
            foreach (var k in hist) pico = Math.Max(pico, k.Value);

            if (t >= TempMax) e.Emergencia = true;
            else if (t < TempVolta) e.Emergencia = false;

            for (int i = 0; i < 2; i++)
            {
                parado[i] = (e.Efetivo[i] >= 40 && e.Rpm[i] <= 0) ? parado[i] + 1 : 0;
                if (parado[i] >= 5)
                {
                    IrParaAutomatico("O cooler " + (i + 1) + " não girou no modo manual; voltei ao automático.");
                    return;
                }
            }

            int piso = Piso(pico);
            int a = e.Emergencia ? 100 : Math.Max(e.Alvo[0], piso);
            int b = e.Emergencia ? 100 : Math.Max(e.Alvo[1], piso);
            bool mudou = a != e.Efetivo[0] || b != e.Efetivo[1];
            if (mudou || ++ciclos >= Reaplicar)
            {
                ciclos = 0;
                e.Efetivo[0] = a; e.Efetivo[1] = b;  // antes da escrita: se ela falhar, o automatico sera aplicado
                hw.AplicarManual(new[] { a, b });
            }
        }
    }

    public string Descrever()
    {
        lock (trava)
            return string.Format("manual={0};pausa={1};emerg={2};a0={3};a1={4};e0={5};e1={6};r0={7};r1={8};cpu={9};gpu={10};msg={11}",
                e.Manual ? 1 : 0, e.Pausado ? 1 : 0, e.Emergencia ? 1 : 0, e.Alvo[0], e.Alvo[1],
                e.Efetivo[0], e.Efetivo[1], e.Rpm[0], e.Rpm[1], e.Cpu, e.Gpu, e.Msg);
    }
}
